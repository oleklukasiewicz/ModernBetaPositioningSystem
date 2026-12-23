using ModernBetaPositioningSystem.Models.Helpers;

namespace ModernBetaPositioningSystem.Models.Routes
{
    public class RouteHeader
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public List<Tag> Tags { get; set; } = new List<Tag>();
        public bool IsRailway { get; set; }
    }
}
