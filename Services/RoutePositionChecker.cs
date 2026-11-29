using ModernBetaPositioningSystem.Models;

namespace ModernBetaPositioningSystem.Services;

public static class RoutePositionChecker
{
    public static CheckState Get(PlayerRoute playerRoute, Feature feature, PlayerPosition position)
    {
        var isInside = feature.IsLocationInFeature(position.ActualPosition);
        var direction = feature.GetDirection(position);
        var isApproaching = direction < 0;
        var isLeaving = direction > 0;
        var wasInside = playerRoute.FeatureInsideState.TryGetValue(feature.Id, out var previousInside) && previousInside;
        var wasCurrent = playerRoute.CurrentFeature?.Id == feature.Id;

        playerRoute.FeatureInsideState[feature.Id] = isInside;
        return new CheckState(isInside, isApproaching, !isInside && isLeaving && (wasCurrent || wasInside));
    }
}
