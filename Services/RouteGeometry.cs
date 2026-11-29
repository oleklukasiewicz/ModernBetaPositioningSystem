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

        var point = position.ActualPosition;
        if (checkpoints.Count == 1)
            return checkpoints[0].DistanceFrom(point);

        var closestDistance = double.PositiveInfinity;
        for (var index = 1; index < checkpoints.Count; index++)
        {
            var distance = DistanceToSegment(point, checkpoints[index - 1], checkpoints[index]);
            if (distance < closestDistance)
                closestDistance = distance;
        }

        return closestDistance;
    }

    public static double DistanceToSegment(Position point, Feature start, Feature end)
    {
        var startX = start.CenterX;
        var startY = start.CenterY;
        var startZ = start.CenterZ;
        var abX = end.CenterX - startX;
        var abY = end.CenterY - startY;
        var abZ = end.CenterZ - startZ;
        var lengthSquared = abX * abX + abY * abY + abZ * abZ;

        if (lengthSquared == 0)
            return start.DistanceFrom(point);

        var apX = point.X - startX;
        var apY = point.Y - startY;
        var apZ = point.Z - startZ;
        var amount = Math.Clamp((apX * abX + apY * abY + apZ * abZ) / lengthSquared, 0, 1);
        var dx = point.X - (startX + amount * abX);
        var dy = point.Y - (startY + amount * abY);
        var dz = point.Z - (startZ + amount * abZ);
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
