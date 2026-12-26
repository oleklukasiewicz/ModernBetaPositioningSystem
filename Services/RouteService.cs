using ModernBetaPositioningSystem.Models.Positions;
using Route = ModernBetaPositioningSystem.Models.Routes.Route;

namespace ModernBetaPositioningSystem.Services
{
    public class RouteService
    {
        private Dictionary<Guid, Route> _routes { get; set; } = new();
        private Dictionary<string, PlayerPosition> _playerPositions { get; set; } = new();
        private Dictionary<Guid, List<string>> _playerRouteLinks { get; set; } = new();

        public RouteService(List<Route> routes = null)
        {
            if (routes != null)
                _routes = routes.ToDictionary(r => r.Id, r => r);

        }
        public void AddOrUpdateRoute(Route route)
        {
            _routes[route.Id] = route;
        }
        public void RemoveRoute(Guid routeId)
        {
            _routes.Remove(routeId);
            _playerRouteLinks.Remove(routeId);
        }
        public List<PlayerPosition> GetPlayersForRoute(Guid routeId)
        {
            if (_playerRouteLinks.TryGetValue(routeId, out var usernames))
            {
                return usernames.Select(username => _playerPositions[username]).ToList();
            }
            return new List<PlayerPosition>();
        }

        public void LinkToPositionService(PositionService positionService)
        {
            positionService.OnPositionAdded += (_, eventArgs) =>
            {
                _playerPositions[eventArgs.PlayerPosition.Username] = eventArgs.PlayerPosition;

            };
            positionService.OnPositionUpdated += (_, eventArgs) =>
            {
                _playerPositions[eventArgs.PlayerPosition.Username] = eventArgs.PlayerPosition;
            };
            positionService.OnPositionDisposed += (_, eventArgs) =>
            {
                _playerPositions.Remove(eventArgs.PlayerPosition.Username);
                _playerRouteLinks = _playerRouteLinks.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Where(username => username != eventArgs.PlayerPosition.Username).ToList());
            };
        }
    }
}
