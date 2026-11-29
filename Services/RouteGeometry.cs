using ModernBetaPositioningSystem.Models;
using Route = ModernBetaPositioningSystem.Models.Route;

namespace ModernBetaPositioningSystem.Services;

public static class RouteGeometry
{
    public static double DistanceToRoute(PlayerPosition position, Route route)
    {
        var checkpoints = route.Checkpoints;
        if (checkpoints.Count == 0)
            return double.MaxValue;

        if (checkpoints.Count == 1)
            return checkpoints[0].DistanceFrom(position.ActualPosition);

        return checkpoints
            .Zip(checkpoints.Skip(1), (start, end) => DistanceToSegment(position.ActualPosition, start, end))
            .Min();
    }

    public static double DistanceToSegment(Position point, Feature start, Feature end)
    {
        var startX = start.CenterX;
        var startY = start.CenterY;
        var startZ = start.CenterZ;

        var abX = end.CenterX - startX;
        var abY = end.CenterY - startY;
        var abZ = end.CenterZ - startZ;
        var abLengthSquared = abX * abX + abY * abY + abZ * abZ;

        if (abLengthSquared == 0)
            return start.DistanceFrom(point);

        var apX = point.X - startX;
        var apY = point.Y - startY;
        var apZ = point.Z - startZ;
        var t = Math.Clamp(
            (apX * abX + apY * abY + apZ * abZ) / abLengthSquared,
            0,
            1);

        var projected = new Position(
            (long)(startX + t * abX),
            (long)(startY + t * abY),
            (long)(startZ + t * abZ));

        var dx = point.X - projected.X;
        var dy = point.Y - projected.Y;
        var dz = point.Z - projected.Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
