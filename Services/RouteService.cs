using ModernBetaPositioningSystem.Events;
using ModernBetaPositioningSystem.Models;
using System.Collections.Concurrent;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public class RouteService
{
    private readonly double _maxDist;
    private readonly int _graceSec;
    private readonly Position _rangeThreshold;

    private readonly RouteRegistry _routeRegistry = new();
    private readonly PlayerRouteIndex _playerRouteState = new();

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
        _graceSec = gracePeriodSeconds;
        _maxDist = maxAllowedDistanceFromRoute;
    }

    public void AddRoute(Route route)
    {
        _routeRegistry.Add(route);
    }
    public void AddRoute(List<Route> routes)
    {
        foreach (var route in routes)
            AddRoute(route);
    }

    public Feature? GetClosestFeature(Position position) =>
        _routeRegistry.GetClosest(position);

    public PlayerRoute? AddPlayerRoute(PlayerRoute pr)
    {
        var added = _playerRouteState.Add(pr);
        if (added != null)
            OnPlayerRouteAdded?.Invoke(this, new PlayerRouteAddedEventArgs(added));

        return added;
    }

    public void RemovePlayerRoute(PlayerRoute pr)
    {
        if (_playerRouteState.Remove(pr))
            OnPlayerRouteDisposed?.Invoke(this, new PlayerRouteDisposedEventArgs(pr));
    }

    public Route FindRouteById(Guid routeId) => _routeRegistry.Find(routeId) ?? null!;
    public Feature AddRoutesFromTransfers(Feature feature)
    {
        feature.Transfers ??= new List<Route>();

        if (feature.TransfersId == null || feature.TransfersId.Count == 0)
            return feature;

        foreach (var transferId in feature.TransfersId)
            AddRouteTransfer(feature, transferId);

        return feature;
    }

    private void AddRouteTransfer(Feature feature, Guid transferId)
    {
        var route = FindRouteById(transferId);
        if (route == null)
            return;

        if (feature.Transfers?.Any(transfer => transfer.Id == transferId) == true)
            return;

        feature.Transfers ??= new List<Route>();
        feature.Transfers.Add(new Route
        {
            Id = route.Id,
            Name = route.Name,
            IsRailway = route.IsRailway,
            Tags = route.Tags
        });
    }
    public void DetectCheckpoint(PlayerPosition pos, Feature? closest, PlayerRoute pr)
    {
        var checkpointIndex = GetCheckpointIndex(pr, pos, closest);
        if (checkpointIndex < 0)
            return;

        var previousCurrent = pr.CurrentFeature;
        var previousHeading = pr.HeadingTo;
        var check = RoutePositionChecker.Get(pr, closest!, pos);

        AddRoutesFromTransfers(closest!);
        OnPlayerRouteUpdate?.Invoke(this, new PlayerRouteUpdateEventArgs(pr, check.IsApproaching, check.DidLeave, check.IsInside));

        UpdateCurrentFeature(pr, closest!, check.IsInside, check.DidLeave);
        UpdateHeading(pr, checkpointIndex, pos);

        if (pr.IsJustAdded)
        {
            pr.IsJustAdded = false;
            NotifyHeadingChange(pr, previousHeading);
            return;
        }

        NotifyApproach(pr, closest!, previousCurrent, check);
        NotifyLeave(pr, closest!, check);
        NotifyFeatureChanged(pr, previousCurrent);
        NotifyHeadingChange(pr, previousHeading);
    }

    private int GetCheckpointIndex(PlayerRoute pr, PlayerPosition pos, Feature? closest)
    {
        if (!CanProcessCheckpoint(pos, closest) || (pr.Route.IsRailway && !pos.IsInMinecart))
            return -1;

        return pr.Route.Checkpoints.FindIndex(feature => feature.Id == closest!.Id);
    }

    private void NotifyApproach(PlayerRoute pr, Feature closest, Feature? previousCurrent, CheckState check)
    {
        if (check.IsApproaching && previousCurrent?.Id != pr.CurrentFeature?.Id)
        {
            AddRoutesFromTransfers(closest);
            OnApproach?.Invoke(this, new PlayerRouteFeatureApproachingEventArgs(pr, closest, check.IsInside));
        }
    }

    private void NotifyLeave(PlayerRoute pr, Feature closest, CheckState check)
    {
        if (!check.DidLeave || pr.CurrentFeature != null || pr.LastLeftFeatureId == closest.Id)
            return;

        pr.LastLeftFeatureId = closest.Id;

        if (pr.HeadingTo != null)
            AddRoutesFromTransfers(pr.HeadingTo);

        OnLeave?.Invoke(this, new PlayerRouteFeatureLeavingEventArgs(pr, closest));
    }

    private void NotifyFeatureChanged(PlayerRoute pr, Feature? previousCurrent)
    {
        if (previousCurrent?.Id != pr.CurrentFeature?.Id)
            OnFeatureChanged?.Invoke(this, new PlayerRouteFeatureChangedEventArgs(pr, previousCurrent));
    }

    private bool CanProcessCheckpoint(PlayerPosition pos, Feature? closest) =>
        closest != null &&
        closest.IsInvisible != true &&
        closest.IsInRange(pos.ActualPosition, _rangeThreshold);

    private void UpdateCurrentFeature(PlayerRoute pr, Feature closest, bool isInside, bool isLeaving)
    {
        if (pr.IsJustAdded)
            return;

        if (isInside)
        {
            pr.CurrentFeature = closest;
            pr.LastLeftFeatureId = null;
            return;
        }

        if (isLeaving && pr.CurrentFeature?.Id == closest.Id)
            pr.CurrentFeature = null;
    }

    private void UpdateHeading(PlayerRoute pr, int index, PlayerPosition pos)
    {
        var checkpoints = pr.Route.Checkpoints;

        if (index - 1 >= 0)
        {
            var previous = checkpoints[index - 1];
            if (previous.IsHeadingTo(pos))
            {
                pr.HeadingTo = previous;
                return;
            }
        }

        if (index + 1 < checkpoints.Count)
        {
            var next = checkpoints[index + 1];
            if (next.IsHeadingTo(pos))
                pr.HeadingTo = next;
        }
    }

    private void NotifyHeadingChange(PlayerRoute pr, Feature? previousHeading)
    {
        if (previousHeading?.Id != pr.HeadingTo?.Id)
            OnHeadingChanged?.Invoke(this, new PlayerRouteHeadingChangedEventargs(pr, previousHeading));
    }

    public void DetectActiveRoutes(PlayerPosition pos, Feature? closest)
    {
        RemoveOffRoutePlayers(pos);

        if (IsNearNoRoute(pos, closest))
            return;

        foreach (var route in FindRoutesForFeature(pos, closest!))
        {
            var playerRoute = GetOrCreatePlayerRoute(pos, route);
            playerRoute.Position = pos;
            DetectCheckpoint(pos, closest, playerRoute);
        }
    }

    private bool IsNearNoRoute(PlayerPosition pos, Feature? closest) =>
        closest == null || closest.DistanceFrom(pos.ActualPosition) > _maxDist;

    private IEnumerable<Route> FindRoutesForFeature(PlayerPosition pos, Feature closest) =>
        _routeRegistry.FindForFeature(pos, closest);

    private PlayerRoute GetOrCreatePlayerRoute(PlayerPosition pos, Route route)
    {
        var (playerRoute, wasCreated) = _playerRouteState.GetOrCreate(pos, route);

        if (wasCreated)
            OnPlayerRouteAdded?.Invoke(this, new PlayerRouteAddedEventArgs(playerRoute));

        return playerRoute;
    }

    private void RemoveOffRoutePlayers(PlayerPosition pos)
    {
        var now = DateTime.Now;

        foreach (var playerRoute in _playerRouteState.GetForPlayer(pos.Username))
            UpdateOffRouteState(pos, playerRoute, now);
    }

    private void UpdateOffRouteState(PlayerPosition pos, PlayerRoute playerRoute, DateTime now)
    {
        if (IsOnRoute(pos, playerRoute))
        {
            playerRoute.OffRouteSince = null;
            return;
        }

        playerRoute.OffRouteSince ??= now;

        if (HasExceededGracePeriod(pos, playerRoute, now))
            RemovePlayerRoute(playerRoute);
    }

    private bool IsOnRoute(PlayerPosition pos, PlayerRoute playerRoute)
    {
        var routeDistance = GetDistanceToRoute(pos, playerRoute.Route);
        return routeDistance <= _maxDist && !(playerRoute.Route.IsRailway && !pos.IsInMinecart && playerRoute.CurrentFeature == null);
    }

    private bool HasExceededGracePeriod(PlayerPosition pos, PlayerRoute playerRoute, DateTime now)
    {
        var effectiveGrace = playerRoute.Route.IsRailway && pos.IsInMinecart ? _graceSec * 4 : _graceSec;
        var elapsed = (now - playerRoute.OffRouteSince!.Value).TotalSeconds;
        return elapsed >= effectiveGrace;
    }

    private double GetDistanceToRoute(PlayerPosition pos, Route route) =>
        RouteGeometry.DistanceToRoute(pos, route);
}