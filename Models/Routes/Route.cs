namespace ModernBetaPositioningSystem.Models.Routes
{
    public class Route
    {
        public Guid Id { get; private set; }
        public RouteHeader Header { get; private set; }
        public List<Feature> Features { get; set; } = new List<Feature>();

        public Route(RouteHeader header, List<Feature> features)
        {
            Id = Header.Id;
            Header = header;
            Features = features;
        }
    }
}
