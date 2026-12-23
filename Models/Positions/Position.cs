namespace ModernBetaPositioningSystem.Models.Positions;

public class Position
{
    public long X { get; set; }
    public long Y { get; set; }
    public long Z { get; set; }
    public DateTime? Time { get; set; } = DateTime.Now;

    public Position()
    {
    }

    public Position(long x, long y, long z)
    {
        X = x;
        Y = y;
        Z = z;
    }
    public float DistanceFrom(Position other)
    {
        var vector = MovementVectorFrom(other);
        return (float)Math.Sqrt(vector.X * vector.X + vector.Y * vector.Y + vector.Z * vector.Z);
    }
    public float SpeedFrom(Position other)
    {
        if (other == null)
            throw new ArgumentNullException(nameof(other));
        if (!Time.HasValue || !other.Time.HasValue)
            throw new InvalidOperationException("Both positions must have a valid Time value to calculate speed.");
        var distance = DistanceFrom(other);
        var timeDifference = (Time.Value - other.Time.Value).TotalSeconds;
        if (timeDifference <= 0)
            throw new InvalidOperationException("Time difference must be greater than zero to calculate speed.");
        return (float)(distance / timeDifference);
    }
    public Position MovementVectorFrom(Position other)
    {
        if (other == null)
            throw new ArgumentNullException(nameof(other));
        return new Position(X - other.X, Y - other.Y, Z - other.Z);
    }
}