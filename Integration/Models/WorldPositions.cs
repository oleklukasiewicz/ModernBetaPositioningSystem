using ModernBetaPositioningSystem.Models.Positions;

namespace ModernBetaPositioningSystem.Integration.Models;

public class WorldPositions
{
    public string World { get; set; } = string.Empty;
    public List<WorldPlayerPosition> Players { get; set; } = new();
}
