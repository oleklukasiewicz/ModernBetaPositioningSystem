using System.Collections.Concurrent;
using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public class RouteRegistry
{
    private readonly ConcurrentDictionary<Guid, Route> _routes = new();
    private readonly ConcurrentDictionary<Guid, Feature> _features = new();
    private readonly ConcurrentDictionary<Guid, List<Route>> _routesByFeature = new();

    public void Add(Route route)
    {
        _routes[route.Id] = route;

        foreach (var checkpoint in route.Checkpoints)
        {
            _features[checkpoint.Id] = checkpoint;

            var routes = _routesByFeature.GetOrAdd(checkpoint.Id, _ => new List<Route>());
            lock (routes)
            {
                if (!routes.Exists(existing => existing.Id == route.Id))
                    routes.Add(route);
            }
        }
    }

    public Route? Find(Guid routeId) =>
        _routes.TryGetValue(routeId, out var route) ? route : null;

    public Feature? GetClosest(Position position)
    {
        Feature? closest = null;
        var closestDistance = double.MaxValue;

        foreach (var feature in _features.Values)
        {
            var distance = feature.DistanceFrom(position);
            if (distance >= closestDistance)
                continue;

            closest = feature;
            closestDistance = distance;
        }

        return closest;
    }

    public IEnumerable<Route> FindForFeature(PlayerPosition position, Feature feature)
    {
        if (!_routesByFeature.TryGetValue(feature.Id, out var routes))
            return [];

        Route[] result;
        lock (routes)
            result = routes
                .Where(route => !route.IsRailway || position.IsInMinecart)
                .ToArray();

        return result;
    }
}
