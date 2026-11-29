using Microsoft.AspNetCore.SignalR;
using ModernBetaPositioningSystem.ResponseModels;
using ModernBetaPositioningSystem.Services;

namespace ModernBetaPositioningSystem.Hubs;

public class RouteHub : Hub
{
    private readonly PositionService _positionService;
    private readonly RouteService _routeService;

    public RouteHub(PositionService positionService, RouteService routeService)
    {
        _positionService = positionService;
        _routeService = routeService;
    }

    public List<RouteResponseModel> GetNetworkRoutes() =>
        _routeService.GetRoutes()
            .Select(route => new RouteResponseModel(route))
            .ToList();

    public HelloResponseModel Hello(string? username)
    {
        return new HelloResponseModel
        {
            IsTracked = _positionService.IsTracked(username)
        };
    }

    public Task TrackUser(string username)
    {
        return SetGroupAsync(username, addToGroup: true);
    }

    public Task UntrackUser(string username)
    {
        return SetGroupAsync(username, addToGroup: false);
    }

    private async Task SetGroupAsync(string username, bool addToGroup)
    {
        var normalizedUsername = NormalizeUsername(username);
        if (string.IsNullOrEmpty(normalizedUsername))
            return;

        if (addToGroup)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, normalizedUsername);
            return;
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, normalizedUsername);
    }

    private static string? NormalizeUsername(string? username) =>
        PositionService.NormalizeUsername(username);
}