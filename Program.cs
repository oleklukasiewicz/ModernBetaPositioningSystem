using Microsoft.AspNetCore.SignalR;
using ModernBetaPositioningSystem.Hubs;
using ModernBetaPositioningSystem.ResponseModels;
using ModernBetaPositioningSystem.Services;
using System.Diagnostics;
using Route = ModernBetaPositioningSystem.Models.Route;

var builder = WebApplication.CreateBuilder(args);
ConfigureServices(builder);

var url = builder.Configuration.GetValue<string>("ApiUrl") ?? string.Empty;
var apiKey = builder.Configuration.GetValue<string>("ApiKey") ?? string.Empty;
var maxFetchRetryCount = builder.Configuration.GetValue<int?>("PositionFetchMaxRetryCount") ?? 3;
var fetchRetryDelayMs = builder.Configuration.GetValue<int?>("PositionFetchRetryDelayMs") ?? 1000;
var positionService = new PositionService(url, apiKey, maxFetchRetryCount, fetchRetryDelayMs);
builder.Services.AddSingleton(positionService);
builder.Services.AddSingleton<RouteService>();

var app = builder.Build();
ConfigureApplication(app);

var routes = app.Configuration.GetSection("Routes").Get<List<Route>>() ?? new();
var routeService = app.Services.GetRequiredService<RouteService>();
var hubContext = app.Services.GetRequiredService<IHubContext<RouteHub>>();

RouteEventRegistrations.Register(positionService, routeService, hubContext);
routeService.AddRoute(routes);

_ = positionService.StartTrackingLoop(app.Lifetime.ApplicationStopping);

app.Run();

static void ConfigureServices(WebApplicationBuilder builder)
{
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services.AddOpenApi();
    builder.Services.AddSignalR();
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowSvelte", policy =>
        {
            policy.WithOrigins("http://localhost:5173", "http://localhost:4173")
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
    });
}

static void ConfigureApplication(WebApplication app)
{
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseCors("AllowSvelte");
    app.UseAuthorization();
    app.MapControllers();
    app.MapHub<RouteHub>("/routeHub");
}

static class RouteEventRegistrations
{
    public static void Register(PositionService positionService, RouteService routeService, IHubContext<RouteHub> hubContext)
    {
        positionService.OnPlayerPositionUpdated += async (_, eventArgs) =>
        {
            var closestFeature = routeService.GetClosestFeature(eventArgs.PlayerPosition.ActualPosition);
            routeService.DetectActiveRoutes(eventArgs.PlayerPosition, closestFeature);
            var groupName = PositionService.NormalizeUsername(eventArgs.PlayerPosition.Username) ?? string.Empty;
            await hubContext.Clients.Group(groupName).SendAsync("OnPositionUpdate", eventArgs);
        };

        routeService.OnApproach += async (_, eventArgs) =>
        {
            if (!eventArgs.IsInsideApproachingFeature)
                return;

            var groupName = PositionService.NormalizeUsername(eventArgs.PlayerRoute.Username) ?? string.Empty;
            var response = new
            {
                PlayerRoute = new PlayerRouteResponseModel(eventArgs.PlayerRoute),
                ApproachingFeature = new FeatureResponseModel(eventArgs.ApproachingFeature,eventArgs.PlayerRoute.Route),
                IsInsideApproachingFeature = eventArgs.IsInsideApproachingFeature
            };
            await hubContext.Clients.Group(groupName).SendAsync("OnStation", response);

            Debug.WriteLine($"{eventArgs.PlayerRoute.Username}> [THIS IS] {response.ApproachingFeature.Name} {(response.ApproachingFeature?.Transfers?.Count > 0 ? "[]->" + String.Join(",", response.ApproachingFeature.Transfers.Select(t => t.Name)) : "")}");
        };

        routeService.OnLeave += async (_, eventArgs) =>
        {
            if (eventArgs.PlayerRoute.HeadingTo == null)
                return;

            var groupName = PositionService.NormalizeUsername(eventArgs.PlayerRoute.Username) ?? string.Empty;
            var response = new
            {
                PlayerRoute = new PlayerRouteResponseModel(eventArgs.PlayerRoute),
                NextStation = new FeatureResponseModel(eventArgs.PlayerRoute.HeadingTo, eventArgs.PlayerRoute.Route)
            };
            await hubContext.Clients.Group(groupName).SendAsync("OnNextStation", response);

            Debug.WriteLine($"{eventArgs.PlayerRoute.Username}> [NEXT STATION IS] {response.NextStation.Name} {(response.NextStation?.Transfers?.Count > 0 ? "[]->" + String.Join(",", response.NextStation.Transfers.Select(t => t.Name)) : "")}");
        };

        routeService.OnPlayerRouteAdded += async (_, eventArgs) =>
        {
            Debug.WriteLine($"[PLAYER ROUTE ADDED] {eventArgs.PlayerRoute.Username} added to route: {eventArgs.PlayerRoute.Route.Name}");
            var groupName = PositionService.NormalizeUsername(eventArgs.PlayerRoute.Username) ?? string.Empty;
            var response = new PlayerRouteResponseModel(eventArgs.PlayerRoute);
            await hubContext.Clients.Group(groupName).SendAsync("OnRouteJoin", response);
        };

        routeService.OnPlayerRouteDisposed += async (_, eventArgs) =>
        {
            Debug.WriteLine($"[PLAYER ROUTE DISPOSED] {eventArgs.PlayerRoute.Username} removed from route: {eventArgs.PlayerRoute.Route.Name}");
            var groupName = PositionService.NormalizeUsername(eventArgs.PlayerRoute.Username) ?? string.Empty;
            var response = new PlayerRouteResponseModel(eventArgs.PlayerRoute);
            await hubContext.Clients.Group(groupName).SendAsync("OnRouteLeave", response);
        };
    }
}