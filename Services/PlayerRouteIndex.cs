using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public sealed class PlayerRouteIndex
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Dictionary<Guid, PlayerRoute>> _routesByPlayer = new(StringComparer.Ordinal);

    public PlayerRoute? Add(PlayerRoute playerRoute)
    {
        var username = PositionService.NormalizeUsername(playerRoute.Username);
        if (username == null)
            return null;

        lock (_gate)
        {
            if (!_routesByPlayer.TryGetValue(username, out var routes))
                _routesByPlayer.Add(username, routes = new Dictionary<Guid, PlayerRoute>());

            if (routes.ContainsKey(playerRoute.Route.Id))
                return null;

            playerRoute.Username = username;
            routes.Add(playerRoute.Route.Id, playerRoute);
            return playerRoute;
        }
    }

    public bool Remove(PlayerRoute playerRoute)
    {
        var username = PositionService.NormalizeUsername(playerRoute.Username);
        if (username == null)
            return false;

        lock (_gate)
        {
            if (!_routesByPlayer.TryGetValue(username, out var routes) || !routes.Remove(playerRoute.Route.Id))
                return false;

            if (routes.Count == 0)
                _routesByPlayer.Remove(username);

            return true;
        }
    }

    public (PlayerRoute PlayerRoute, bool WasCreated) GetOrCreate(PlayerPosition position, Route route)
    {
        var username = PositionService.NormalizeUsername(position.Username) ?? string.Empty;
        lock (_gate)
        {
            if (!_routesByPlayer.TryGetValue(username, out var routes))
                _routesByPlayer.Add(username, routes = new Dictionary<Guid, PlayerRoute>());

            if (routes.TryGetValue(route.Id, out var existing))
                return (existing, false);

            var created = new PlayerRoute
            {
                Username = username,
                Route = route,
                IsJustAdded = true
            };
            routes.Add(route.Id, created);
            return (created, true);
        }
    }

    public IEnumerable<PlayerRoute> GetForPlayer(string username)
    {
        var key = PositionService.NormalizeUsername(username);
        if (key == null)
            return Array.Empty<PlayerRoute>();

        lock (_gate)
            return _routesByPlayer.TryGetValue(key, out var routes)
                ? routes.Values.ToArray()
                : Array.Empty<PlayerRoute>();
    }
}
