using ModernBetaPositioningSystem.Integration;
using ModernBetaPositioningSystem.Services;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);
ConfigureServices(builder);

var url = builder.Configuration.GetValue<string>("ApiUrl") ?? string.Empty;
var apiKey = builder.Configuration.GetValue<string>("ApiKey") ?? string.Empty;
var routes = builder.Configuration.GetSection("Routes").Get<List<Route>>() ?? new();

var fetchHelper = new PlayerPositionsFetch(new HttpClient(), url, apiKey);
var positionService = new PositionService(fetchHelper.FetchPlayerPositionsAsync, 1001);

var routeService = new RouteService();
routeService.LinkToPositionService(positionService);

builder.Services.AddSingleton(positionService);
builder.Services.AddSingleton(routeService);

RouteEventRegistrations.AddEvents(positionService, routeService);

var app = builder.Build();
ConfigureApplication(app);

_ = positionService.Track(app.Lifetime.ApplicationStopping);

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
}

static class RouteEventRegistrations
{
    public static void AddEvents(PositionService positionService, RouteService routeService)
    {
        positionService.OnPositionUpdated += async (_, eventArgs) =>
        {
            Debug.WriteLine($"Position updated: {eventArgs.PlayerPosition}");
        };
        positionService.OnPositionDisposed += async (_, eventArgs) =>
        {
            Debug.WriteLine($"Position disposed: {eventArgs.PlayerPosition}");
        };
        positionService.OnPositionAdded += async (_, eventArgs) =>
        {
            Debug.WriteLine($"Position added: {eventArgs.PlayerPosition}");
        };
    }
}