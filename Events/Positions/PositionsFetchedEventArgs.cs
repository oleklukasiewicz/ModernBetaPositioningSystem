using ModernBetaPositioningSystem.Models.Positions;

namespace ModernBetaPositioningSystem.Events.Positions
{
    public record PositionsFetchedEventArgs(List<PlayerPosition> PlayerPositions);
}
