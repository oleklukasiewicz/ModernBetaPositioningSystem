using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public class RouteRegistry
{
    private const int FeaturesPerLeaf = 8;
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Route> _routes = new();
    private readonly Dictionary<Guid, Feature> _features = new();
    private readonly Dictionary<Guid, List<Route>> _routesByFeature = new();
    private readonly Dictionary<Guid, Dictionary<Guid, int>> _checkpointIndexes = new();
    private FeatureNode? _featureIndex;

    public void Add(Route route) => AddRange(new[] { route });

    internal void AddRange(IEnumerable<Route> routesToAdd)
    {
        lock (_gate)
        {
            var changed = false;
            foreach (var route in routesToAdd)
            {
                if (_routes.TryGetValue(route.Id, out var previous))
                    RemoveRouteIndexes(previous);

                _routes[route.Id] = route;
                var checkpointIndexes = new Dictionary<Guid, int>();
                var checkpoints = route.Checkpoints ?? new List<Feature>();

                for (var index = 0; index < checkpoints.Count; index++)
                {
                    var feature = checkpoints[index];
                    checkpointIndexes.TryAdd(feature.Id, index);
                    _features[feature.Id] = feature;

                    if (!_routesByFeature.TryGetValue(feature.Id, out var routes))
                        _routesByFeature.Add(feature.Id, routes = new List<Route>());

                    if (routes.All(existing => existing.Id != route.Id))
                        routes.Add(route);
                }

                _checkpointIndexes[route.Id] = checkpointIndexes;
                changed = true;
            }

            if (changed)
            {
                var features = new Feature[_features.Count];
                _features.Values.CopyTo(features, 0);
                Volatile.Write(ref _featureIndex, BuildFeatureIndex(features));
            }
        }
    }

    public Route? Find(Guid routeId)
    {
        lock (_gate)
            return _routes.TryGetValue(routeId, out var route) ? route : null;
    }

    public List<Route> GetAll()
    {
        lock (_gate)
            return _routes.Values.ToList();
    }

    internal int? GetCheckpointIndex(Guid routeId, Guid featureId)
    {
        lock (_gate)
        {
            return _checkpointIndexes.TryGetValue(routeId, out var indexes) && indexes.TryGetValue(featureId, out var index)
                ? index
                : null;
        }
    }

    public Feature? GetClosest(Position position)
    {
        var root = Volatile.Read(ref _featureIndex);
        if (root == null)
            return null;

        Feature? closest = null;
        var closestDistanceSquared = double.PositiveInfinity;
        FindClosest(root, position, ref closest, ref closestDistanceSquared);
        return closest;
    }

    public List<Route> FindForFeature(PlayerPosition position, Feature feature)
    {
        lock (_gate)
        {
            if (!_routesByFeature.TryGetValue(feature.Id, out var routes))
                return EmptyRoutes;

            if (position.IsInMinecart)
                return routes;

            if (routes.All(route => !route.IsRailway))
                return routes;

            var regularRoutes = new List<Route>(routes.Count);
            foreach (var route in routes)
            {
                if (!route.IsRailway)
                    regularRoutes.Add(route);
            }

            return regularRoutes;
        }
    }

    private static readonly List<Route> EmptyRoutes = new();

    private void RemoveRouteIndexes(Route route)
    {
        foreach (var featureId in (route.Checkpoints ?? new List<Feature>()).Select(feature => feature.Id).Distinct())
        {
            if (!_routesByFeature.TryGetValue(featureId, out var routes))
                continue;

            routes.RemoveAll(existing => existing.Id == route.Id);
            if (routes.Count == 0)
            {
                _routesByFeature.Remove(featureId);
                _features.Remove(featureId);
                continue;
            }

            var replacement = routes
                .SelectMany(existing => existing.Checkpoints ?? new List<Feature>())
                .FirstOrDefault(feature => feature.Id == featureId);
            if (replacement != null)
                _features[featureId] = replacement;
        }

        _checkpointIndexes.Remove(route.Id);
    }

    private static FeatureNode? BuildFeatureIndex(Feature[] features)
    {
        if (features.Length == 0)
            return null;

        var bounds = GetBounds(features);
        if (features.Length <= FeaturesPerLeaf)
            return new FeatureNode(bounds, features, null, null);

        var axis = GetLongestAxis(bounds);
        Array.Sort(features, (left, right) => GetCenter(left, axis).CompareTo(GetCenter(right, axis)));
        var middle = features.Length / 2;
        var leftFeatures = new Feature[middle];
        var rightFeatures = new Feature[features.Length - middle];
        Array.Copy(features, 0, leftFeatures, 0, leftFeatures.Length);
        Array.Copy(features, middle, rightFeatures, 0, rightFeatures.Length);

        return new FeatureNode(bounds, null, BuildFeatureIndex(leftFeatures), BuildFeatureIndex(rightFeatures));
    }

    private static FeatureBounds GetBounds(IEnumerable<Feature> features)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var minZ = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var maxZ = double.NegativeInfinity;

        foreach (var feature in features)
        {
            minX = Math.Min(minX, feature.MinX);
            minY = Math.Min(minY, feature.MinY);
            minZ = Math.Min(minZ, feature.MinZ);
            maxX = Math.Max(maxX, feature.MaxX);
            maxY = Math.Max(maxY, feature.MaxY);
            maxZ = Math.Max(maxZ, feature.MaxZ);
        }

        return new FeatureBounds(minX, minY, minZ, maxX, maxY, maxZ);
    }

    private static int GetLongestAxis(FeatureBounds bounds)
    {
        var x = bounds.MaxX - bounds.MinX;
        var y = bounds.MaxY - bounds.MinY;
        var z = bounds.MaxZ - bounds.MinZ;
        return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
    }

    private static double GetCenter(Feature feature, int axis) => axis switch
    {
        0 => feature.CenterX,
        1 => feature.CenterY,
        _ => feature.CenterZ
    };

    private static void FindClosest(FeatureNode node, Position position, ref Feature? closest, ref double closestDistanceSquared)
    {
        if (DistanceSquared(node.Bounds, position) > closestDistanceSquared)
            return;

        if (node.Features is not null)
        {
            foreach (var feature in node.Features)
            {
                var distanceSquared = DistanceSquared(feature, position);
                if (distanceSquared >= closestDistanceSquared)
                    continue;

                closest = feature;
                closestDistanceSquared = distanceSquared;
            }

            return;
        }

        var left = node.Left;
        var right = node.Right;
        if (left == null)
        {
            if (right != null)
                FindClosest(right, position, ref closest, ref closestDistanceSquared);
            return;
        }

        if (right == null)
        {
            FindClosest(left, position, ref closest, ref closestDistanceSquared);
            return;
        }

        if (DistanceSquared(left.Bounds, position) <= DistanceSquared(right.Bounds, position))
        {
            FindClosest(left, position, ref closest, ref closestDistanceSquared);
            FindClosest(right, position, ref closest, ref closestDistanceSquared);
        }
        else
        {
            FindClosest(right, position, ref closest, ref closestDistanceSquared);
            FindClosest(left, position, ref closest, ref closestDistanceSquared);
        }
    }

    private static double DistanceSquared(Feature feature, Position position) =>
        AxisDistanceSquared(feature.MinX, feature.MaxX, position.X) +
        AxisDistanceSquared(feature.MinY, feature.MaxY, position.Y) +
        AxisDistanceSquared(feature.MinZ, feature.MaxZ, position.Z);

    private static double DistanceSquared(FeatureBounds bounds, Position position) =>
        AxisDistanceSquared(bounds.MinX, bounds.MaxX, position.X) +
        AxisDistanceSquared(bounds.MinY, bounds.MaxY, position.Y) +
        AxisDistanceSquared(bounds.MinZ, bounds.MaxZ, position.Z);

    private static double AxisDistanceSquared(double min, double max, long value)
    {
        var distance = value < min ? min - value : value > max ? value - max : 0;
        return distance * distance;
    }

    private readonly record struct FeatureBounds(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ);

    private sealed record FeatureNode(FeatureBounds Bounds, Feature[]? Features, FeatureNode? Left, FeatureNode? Right);
}
