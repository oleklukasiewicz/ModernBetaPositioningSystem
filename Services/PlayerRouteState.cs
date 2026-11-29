using System.Collections.Concurrent;
using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public class PlayerRouteState
{
    private readonly ConcurrentDictionary<(string Username, Guid RouteId), PlayerRoute> _playerRoutes = new();

    public PlayerRoute? Add(PlayerRoute playerRoute)
    {
        var key = GetKey(playerRoute.Username, playerRoute.Route.Id);
        return _playerRoutes.TryAdd(key, playerRoute) ? playerRoute : null;
    }

    public bool Remove(PlayerRoute playerRoute) =>
        _playerRoutes.TryRemove(GetKey(playerRoute.Username, playerRoute.Route.Id), out _);

    public (PlayerRoute PlayerRoute, bool WasCreated) GetOrCreate(PlayerPosition position, Route route)
    {
        var key = GetKey(position.Username, route.Id);
        var wasCreated = false;

        var playerRoute = _playerRoutes.GetOrAdd(key, _ =>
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

    public IReadOnlyCollection<PlayerRoute> GetForPlayer(string username) =>
        _playerRoutes.Values
            .Where(playerRoute => string.Equals(playerRoute.Username, username, StringComparison.OrdinalIgnoreCase))
            .ToList();

    private static (string Username, Guid RouteId) GetKey(string username, Guid routeId) =>
        (PositionService.NormalizeUsername(username) ?? string.Empty, routeId);
}
