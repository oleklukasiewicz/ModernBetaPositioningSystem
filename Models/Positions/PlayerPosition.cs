namespace ModernBetaPositioningSystem.Models.Positions;

public class PlayerPosition
{
    public string Username { get; private set; } = string.Empty;
    public Position Actual { get; private set; }
    public Position Previous { get; private set; }

    public float Distance => Actual != null && Previous != null ? Actual.DistanceFrom(Previous) : 0f;
    public float Speed => Actual != null && Previous != null ? Actual.SpeedFrom(Previous) : 0f;
    public Position MovementVector => Actual != null && Previous != null ? Actual.MovementVectorFrom(Previous) : new Position(0, 0, 0);

    public bool IsInMinecart => Speed > 6;
    public bool IsTracked => Actual != null && Actual.Time.HasValue && Actual.Time.Value.AddSeconds(10) > DateTime.Now;
    public override string ToString()
    {
        return @$"Username: {Username} ({Actual.X}, {Actual.Y}, {Actual.Z}), 
                      Distance: {Distance}, Speed: {Speed}, InMinecart: {IsInMinecart},
                      Vector: ({MovementVector.X}, {MovementVector.Y}, {MovementVector.Z})";
    }
    public PlayerPosition(string username, Position actual, Position? previous)
    {
        Username = username;
        Actual = actual;
        Previous = previous;
    }
    public PlayerPosition UpdatePosition(Position newActual)
    {
        Previous = Actual;
        Actual = newActual;
        return this;
    }
}
