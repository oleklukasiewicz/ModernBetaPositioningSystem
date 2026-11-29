using ModernBetaPositioningSystem.Models;

namespace ModernBetaPositioningSystem.Services;

public static class RoutePositionChecker
{
    public static CheckState Get(PlayerRoute pr, Feature feature, PlayerPosition pos)
    {
        bool isInside = feature.IsLocationInFeature(pos.ActualPosition);
        bool isApproaching = feature.IsApproaching(pos);
        bool isLeaving = feature.IsLeaving(pos);

        pr.FeatureInsideState.TryGetValue(feature.Id, out bool wasInsidePreviously);
        bool wasCurrent = pr.CurrentFeature?.Id == feature.Id;
        bool didLeave = !isInside && isLeaving && (wasCurrent || wasInsidePreviously);

        pr.FeatureInsideState[feature.Id] = isInside;

        return new CheckState(isInside, isApproaching, didLeave);
    }
}
