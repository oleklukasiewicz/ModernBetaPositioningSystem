namespace ModernBetaPositioningSystem.Models;

public class PlayerRoute
{
    public string Username { get; set; } = string.Empty;
    public Route Route { get; set; } = null!;
    public PlayerPosition Position { get; set; } = null!;
    public Feature? CurrentFeature { get; set; }
    public Feature? HeadingTo { get; set; }

    public DateTime? OffRouteSince { get; set; }
    public bool IsJustAdded { get; set; }
    public Guid? LastLeftFeatureId { get; set; }
    public Dictionary<Guid, bool> FeatureInsideState { get; set; } = new();
}
