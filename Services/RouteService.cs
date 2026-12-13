using ModernBetaPositioningSystem.Events;
using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public class RouteService
{
    private readonly double _maxDistanceFromRoute;
    private readonly int _gracePeriodSeconds;
    private readonly Position _rangeThreshold;
    private readonly RouteRegistry _routeRegistry = new();
    private readonly PlayerRouteIndex _playerRoutes = new();

    public event EventHandler<PlayerRouteFeatureApproachingEventArgs>? OnApproach;
    public event EventHandler<PlayerRouteFeatureLeavingEventArgs>? OnLeave;
    public event EventHandler<PlayerRouteFeatureChangedEventArgs>? OnFeatureChanged;
    public event EventHandler<PlayerRouteHeadingChangedEventargs>? OnHeadingChanged;
    public event EventHandler<PlayerRouteAddedEventArgs>? OnPlayerRouteAdded;
    public event EventHandler<PlayerRouteDisposedEventArgs>? OnPlayerRouteDisposed;
    public event EventHandler<PlayerRouteUpdateEventArgs>? OnPlayerRouteUpdate;

    public RouteService(Position? rangeThreshold = null, int gracePeriodSeconds = 4, double maxAllowedDistanceFromRoute = 32.0)
    {
        _rangeThreshold = rangeThreshold ?? new Position(24, 0, 24);
        _gracePeriodSeconds = gracePeriodSeconds;
        _maxDistanceFromRoute = maxAllowedDistanceFromRoute;
    }

    public void AddRoute(Route route)
    {
        _routeRegistry.Add(route);
        InitializeTransfers();
    }

    public void AddRoute(List<Route> routes)
    {
        _routeRegistry.AddRange(routes);
        InitializeTransfers();
    }

    public List<Route> GetRoutes() => _routeRegistry.GetAll();

    public Feature? GetClosestFeature(Position position) => _routeRegistry.GetClosest(position);

    public PlayerRoute? AddPlayerRoute(PlayerRoute playerRoute)
    {
        var added = _playerRoutes.Add(playerRoute);
        if (added != null)
            OnPlayerRouteAdded?.Invoke(this, new PlayerRouteAddedEventArgs(added));

        return added;
    }

    public void RemovePlayerRoute(PlayerRoute playerRoute)
    {
        if (_playerRoutes.Remove(playerRoute))
            OnPlayerRouteDisposed?.Invoke(this, new PlayerRouteDisposedEventArgs(playerRoute));
    }

    public Route? FindRouteById(Guid routeId) => _routeRegistry.Find(routeId);

    private void InitializeTransfers()
    {
        foreach (var route in _routeRegistry.GetAll())
        {
            foreach (var feature in route.Checkpoints)
                AddRoutesFromTransfers(feature);
        }
    }

    public Feature AddRoutesFromTransfers(Feature feature)
    {
        feature.Transfers ??= new List<Route>();
        if (feature.TransfersId == null)
            return feature;

        foreach (var transferId in feature.TransfersId)
        {
            if (feature.Transfers.Any(transfer => transfer.Id == transferId))
                continue;

            var route = FindRouteById(transferId);
            if (route == null)
            {
                Console.Error.WriteLine($"[CONFIG] Missing transfer route ID {transferId} for station '{feature.Name}' ({feature.Id}).");
                continue;
            }

            feature.Transfers.Add(new Route
            {
                Id = route.Id,
                Name = route.Name,
                IsRailway = route.IsRailway,
                Tags = route.Tags
            });
        }

        return feature;
    }

    public void DetectCheckpoint(PlayerPosition position, Feature? closestFeature, PlayerRoute playerRoute)
    {
        var checkpointIndex = GetCheckpointIndex(playerRoute, position, closestFeature);
        if (checkpointIndex < 0)
            return;

        var previousFeature = playerRoute.CurrentFeature;
        var previousHeading = playerRoute.HeadingTo;
        var checkpointState = RoutePositionChecker.Get(playerRoute, closestFeature!, position);
        OnPlayerRouteUpdate?.Invoke(this, new PlayerRouteUpdateEventArgs(playerRoute, checkpointState.IsApproaching, checkpointState.DidLeave, checkpointState.IsInside));

        UpdateCheckpointState(playerRoute, closestFeature!, checkpointState);
        UpdateHeading(playerRoute, checkpointIndex, position);

        if (playerRoute.IsJustAdded)
        {
            playerRoute.IsJustAdded = false;
            NotifyHeadingChange(playerRoute, previousHeading);
            return;
        }

        NotifyApproach(playerRoute, closestFeature!, previousFeature, checkpointState);
        NotifyLeave(playerRoute, closestFeature!, checkpointState);
        NotifyFeatureChange(playerRoute, previousFeature);
        NotifyHeadingChange(playerRoute, previousHeading);
    }

    private int GetCheckpointIndex(PlayerRoute playerRoute, PlayerPosition position, Feature? closestFeature)
    {
        if (!CanProcessCheckpoint(position, closestFeature) || (playerRoute.Route.IsRailway && !position.IsInMinecart))
            return -1;

        return _routeRegistry.GetCheckpointIndex(playerRoute.Route.Id, closestFeature!.Id)
            ?? playerRoute.Route.Checkpoints.FindIndex(feature => feature.Id == closestFeature.Id);
    }

    private bool CanProcessCheckpoint(PlayerPosition position, Feature? feature) =>
        feature != null &&
        feature.IsInvisible != true &&
        feature.IsInRange(position.ActualPosition, _rangeThreshold);

    private void UpdateCheckpointState(PlayerRoute playerRoute, Feature feature, CheckState checkpointState)
    {
        if (playerRoute.IsJustAdded)
            return;

        if (checkpointState.IsInside)
        {
            playerRoute.CurrentFeature = feature;
            playerRoute.LastLeftFeatureId = null;
            return;
        }

        if (checkpointState.DidLeave && playerRoute.CurrentFeature?.Id == feature.Id)
            playerRoute.CurrentFeature = null;
    }

    private void UpdateHeading(PlayerRoute playerRoute, int checkpointIndex, PlayerPosition position)
    {
        var checkpoints = playerRoute.Route.Checkpoints;
        if (checkpointIndex > 0 && checkpoints[checkpointIndex - 1].IsHeadingTo(position))
        {
            playerRoute.HeadingTo = checkpoints[checkpointIndex - 1];
            return;
        }

        if (checkpointIndex + 1 < checkpoints.Count && checkpoints[checkpointIndex + 1].IsHeadingTo(position))
            playerRoute.HeadingTo = checkpoints[checkpointIndex + 1];
    }

    private void NotifyApproach(PlayerRoute playerRoute, Feature feature, Feature? previousFeature, CheckState checkpointState)
    {
        if (!checkpointState.IsApproaching || previousFeature?.Id == playerRoute.CurrentFeature?.Id)
            return;

        AddRoutesFromTransfers(feature);
        OnApproach?.Invoke(this, new PlayerRouteFeatureApproachingEventArgs(playerRoute, feature, checkpointState.IsInside));
    }

    private void NotifyLeave(PlayerRoute playerRoute, Feature feature, CheckState checkpointState)
    {
        if (!checkpointState.DidLeave || playerRoute.CurrentFeature != null || playerRoute.LastLeftFeatureId == feature.Id)
            return;

        playerRoute.LastLeftFeatureId = feature.Id;
        AddRoutesFromTransfers(feature);
        if (playerRoute.HeadingTo != null)
            AddRoutesFromTransfers(playerRoute.HeadingTo);

        OnLeave?.Invoke(this, new PlayerRouteFeatureLeavingEventArgs(playerRoute, feature));
    }

    private void NotifyFeatureChange(PlayerRoute playerRoute, Feature? previousFeature)
    {
        if (previousFeature?.Id != playerRoute.CurrentFeature?.Id)
            OnFeatureChanged?.Invoke(this, new PlayerRouteFeatureChangedEventArgs(playerRoute, previousFeature));
    }

    private void NotifyHeadingChange(PlayerRoute playerRoute, Feature? previousHeading)
    {
        if (previousHeading?.Id != playerRoute.HeadingTo?.Id)
            OnHeadingChanged?.Invoke(this, new PlayerRouteHeadingChangedEventargs(playerRoute, previousHeading));
    }

    public void DetectActiveRoutes(PlayerPosition position, Feature? closestFeature)
    {
        UpdateOffRoutePlayers(position);
        if (closestFeature == null || closestFeature.DistanceFrom(position.ActualPosition) > _maxDistanceFromRoute)
            return;

        foreach (var route in _routeRegistry.FindForFeature(position, closestFeature))
        {
            var playerRoute = GetOrCreatePlayerRoute(position, route);
            playerRoute.Position = position;
            DetectCheckpoint(position, closestFeature, playerRoute);
        }
    }

    private PlayerRoute GetOrCreatePlayerRoute(PlayerPosition position, Route route)
    {
        var (playerRoute, wasCreated) = _playerRoutes.GetOrCreate(position, route);
        if (wasCreated)
            OnPlayerRouteAdded?.Invoke(this, new PlayerRouteAddedEventArgs(playerRoute));

        return playerRoute;
    }

    private void UpdateOffRoutePlayers(PlayerPosition position)
    {
        var currentTime = DateTime.UtcNow;
        var playerRoutes = _playerRoutes.GetForPlayer(position.Username);
        if (playerRoutes == null)
            return;

        foreach (var playerRoute in playerRoutes.Values)
        {
            if (IsOnRoute(position, playerRoute))
            {
                playerRoute.OffRouteSince = null;
                continue;
            }

            playerRoute.OffRouteSince ??= currentTime;
            if (HasExceededGracePeriod(position, playerRoute, currentTime))
                RemovePlayerRoute(playerRoute);
        }
    }

    private bool IsOnRoute(PlayerPosition position, PlayerRoute playerRoute)
    {
        if (playerRoute.Route.IsRailway && !position.IsInMinecart && playerRoute.CurrentFeature == null)
            return false;

        return RouteGeometry.DistanceToRoute(position, playerRoute.Route) <= _maxDistanceFromRoute;
    }

    private bool HasExceededGracePeriod(PlayerPosition position, PlayerRoute playerRoute, DateTime currentTime)
    {
        var gracePeriod = playerRoute.Route.IsRailway && position.IsInMinecart
            ? _gracePeriodSeconds * 4
            : _gracePeriodSeconds;
        return (currentTime - playerRoute.OffRouteSince!.Value).TotalSeconds >= gracePeriod;
    }
}
