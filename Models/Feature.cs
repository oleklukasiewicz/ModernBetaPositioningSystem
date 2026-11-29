namespace ModernBetaPositioningSystem.Models;

public class Feature
{
    private const int BoundsPadding = 2;

    private Position _start = null!;
    private Position _end = null!;

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public long MinX { get; private set; }
    public long MaxX { get; private set; }
    public long MinY { get; private set; }
    public long MaxY { get; private set; }
    public long MinZ { get; private set; }
    public long MaxZ { get; private set; }
    public double CenterX { get; private set; }
    public double CenterY { get; private set; }
    public double CenterZ { get; private set; }

    public Position StartPosition { get => _start; set { _start = value; Recalc(); } }
    public Position EndPosition { get => _end; set { _end = value; Recalc(); } }

    public List<Tag>? Tags { get; set; } = new();
    public List<Guid>? TransfersId { get; set; } = new();
    public List<Route>? Transfers { get; set; } = new();
    public bool? IsInvisible { get; set; }

    private void Recalc()
    {
        if (_start == null || _end == null)
            return;

        (MinX, MaxX) = (Math.Min(_start.X, _end.X), Math.Max(_start.X, _end.X));
        (MinY, MaxY) = (Math.Min(_start.Y, _end.Y), Math.Max(_start.Y, _end.Y));
        (MinZ, MaxZ) = (Math.Min(_start.Z, _end.Z), Math.Max(_start.Z, _end.Z));
        (CenterX, CenterY, CenterZ) = (Midpoint(MinX, MaxX), Midpoint(MinY, MaxY), Midpoint(MinZ, MaxZ));
    }

    private static double Midpoint(long min, long max) => min / 2.0 + max / 2.0;

    public double DistanceFrom(Position p) =>
        Math.Sqrt(
            DistanceSquaredAxis(MinX, MaxX, p.X) +
            DistanceSquaredAxis(MinY, MaxY, p.Y) +
            DistanceSquaredAxis(MinZ, MaxZ, p.Z));

    private static double DistanceSquaredAxis(long min, long max, long value)
    {
        var distance = value < min ? (double)min - value : value > max ? (double)value - max : 0;
        return distance * distance;
    }

    public double DistanceSquaredToCenterFrom(Position p)
    {
        var x = p.X - CenterX;
        var y = p.Y - CenterY;
        var z = p.Z - CenterZ;
        return x * x + y * y + z * z;
    }

    public int GetDirection(PlayerPosition pos)
    {
        var current = pos.ActualPosition;
        var previous = pos.PreviousPosition;
        var movement = pos.MovementVector;
        if (movement.X == 0 && movement.Y == 0 && movement.Z == 0)
            return 0;

        if (IsLocationInFeature(current))
            return DistanceSquaredToCenterFrom(current).CompareTo(DistanceSquaredToCenterFrom(previous));

        if (TryGetRayIntersection(current, movement, out var tMin, out var tMax))
            return tMax >= 0 && tMin > 0 ? -1 : tMax < 0 ? 1 : 0;

        return 0;
    }

    public bool IsLocationInFeature(Position p) =>
        IsInsideAxis(p.X, MinX - (double)BoundsPadding, MaxX + (double)BoundsPadding) &&
        IsInsideAxis(p.Y, MinY - (double)BoundsPadding, MaxY + (double)BoundsPadding) &&
        IsInsideAxis(p.Z, MinZ - (double)BoundsPadding, MaxZ + (double)BoundsPadding);

    private static bool IsInsideAxis(long value, double min, double max) => value >= min && value <= max;

    private bool TryGetRayIntersection(Position origin, Position dir, out double tMin, out double tMax)
    {
        var minX = MinX - (double)BoundsPadding;
        var maxX = MaxX + (double)BoundsPadding;
        var minY = MinY - (double)BoundsPadding;
        var maxY = MaxY + (double)BoundsPadding;
        var minZ = MinZ - (double)BoundsPadding;
        var maxZ = MaxZ + (double)BoundsPadding;

        (tMin, tMax) = (double.NegativeInfinity, double.PositiveInfinity);

        if (dir.X != 0)
        {
            double t1 = (minX - origin.X) / (double)dir.X;
            double t2 = (maxX - origin.X) / (double)dir.X;
            tMin = Math.Max(tMin, Math.Min(t1, t2));
            tMax = Math.Min(tMax, Math.Max(t1, t2));
        }
        else if (origin.X < minX || origin.X > maxX)
        {
            return false;
        }

        if (dir.Y != 0)
        {
            double t1 = (minY - origin.Y) / (double)dir.Y;
            double t2 = (maxY - origin.Y) / (double)dir.Y;
            tMin = Math.Max(tMin, Math.Min(t1, t2));
            tMax = Math.Min(tMax, Math.Max(t1, t2));
        }
        else if (origin.Y < minY || origin.Y > maxY)
        {
            return false;
        }

        if (dir.Z != 0)
        {
            double t1 = (minZ - origin.Z) / (double)dir.Z;
            double t2 = (maxZ - origin.Z) / (double)dir.Z;
            tMin = Math.Max(tMin, Math.Min(t1, t2));
            tMax = Math.Min(tMax, Math.Max(t1, t2));
        }
        else if (origin.Z < minZ || origin.Z > maxZ)
        {
            return false;
        }

        return tMax >= tMin;
    }

    public bool IsLeaving(PlayerPosition pos) => GetDirection(pos) > 0;

    public bool IsApproaching(PlayerPosition pos) => GetDirection(pos) < 0;

    public bool IsHeadingTo(PlayerPosition pos)
    {
        var movement = pos.MovementVector;
        return ((CenterX - pos.ActualPosition.X) * movement.X +
                (CenterY - pos.ActualPosition.Y) * movement.Y +
                (CenterZ - pos.ActualPosition.Z) * movement.Z) > 0;
    }

    public bool IsInRange(Position p, Position r) =>
        p.X >= MinX - (double)r.X && p.X <= MaxX + (double)r.X &&
        p.Y >= MinY - (double)r.Y && p.Y <= MaxY + (double)r.Y &&
        p.Z >= MinZ - (double)r.Z && p.Z <= MaxZ + (double)r.Z;
}