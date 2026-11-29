using System.Collections.Concurrent;
using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public sealed class PlayerRouteIndex
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, PlayerRoute>> _routesByPlayer = new(StringComparer.OrdinalIgnoreCase);

    public PlayerRoute? Add(PlayerRoute playerRoute)
    {
        var routes = GetRoutes(playerRoute.Username);
        return routes.TryAdd(playerRoute.Route.Id, playerRoute) ? playerRoute : null;
    }

    public bool Remove(PlayerRoute playerRoute)
    {
        var key = PositionService.NormalizeUsername(playerRoute.Username);
        if (key == null || !_routesByPlayer.TryGetValue(key, out var routes))
            return false;

        var removed = routes.TryRemove(playerRoute.Route.Id, out _);
        if (routes.IsEmpty)
            _routesByPlayer.TryRemove(key, out _);

        return removed;
    }

    public (PlayerRoute PlayerRoute, bool WasCreated) GetOrCreate(PlayerPosition position, Route route)
    {
        var routes = GetRoutes(position.Username);
        var wasCreated = false;

        var playerRoute = routes.GetOrAdd(route.Id, _ =>
        {
            wasCreated = true;
            return new PlayerRoute
            {
                Username = position.Username,
                Route = route,
                IsJustAdded = true
            };
        });

        return (playerRoute, wasCreated);
    }

    public IEnumerable<PlayerRoute> GetForPlayer(string username)
    {
        var key = PositionService.NormalizeUsername(username);
        if (key == null || !_routesByPlayer.TryGetValue(key, out var routes))
            return [];

        return routes.Values;
    }

    private ConcurrentDictionary<Guid, PlayerRoute> GetRoutes(string username)
    {
        var key = PositionService.NormalizeUsername(username) ?? string.Empty;
        return _routesByPlayer.GetOrAdd(key, _ => new ConcurrentDictionary<Guid, PlayerRoute>());
    }
}
