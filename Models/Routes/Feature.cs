using ModernBetaPositioningSystem.Models.Helpers;
using ModernBetaPositioningSystem.Models.Positions;

namespace ModernBetaPositioningSystem.Models.Routes
{
    public class Feature
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public Position Start { get; set; }
        public Position End { get; set; }
        public List<Tag> Tags { get; set; } = new List<Tag>();
        public List<RouteHeader> Transfers { get; set; } = new List<RouteHeader>();
        public FeatureType Type { get; set; }

        public bool IsInside(Position position)
        {
            if (position == null)
                throw new ArgumentNullException(nameof(position));
            return position.X >= Start.X && position.X <= End.X &&
                   position.Y >= Start.Y && position.Y <= End.Y &&
                   position.Z >= Start.Z && position.Z <= End.Z;
        }
        public float DistanceFrom(Position position)
        {
            var closestX = Math.Clamp(position.X, Math.Min(Start.X, End.X), Math.Max(Start.X, End.X));
            var closestY = Math.Clamp(position.Y, Math.Min(Start.Y, End.Y), Math.Max(Start.Y, End.Y));
            var closestZ = Math.Clamp(position.Z, Math.Min(Start.Z, End.Z), Math.Max(Start.Z, End.Z));

            var closestPoint = new Position(closestX, closestY, closestZ);

            return closestPoint.DistanceFrom(position);
        }
        public bool IsAproaching(PlayerPosition playerPosition, float threshold) =>
            IsMovementPathIntersecting(playerPosition, threshold, reverseDirection: false) == true;

        public bool IsLeaving(PlayerPosition playerPosition, float threshold) =>
            IsMovementPathIntersecting(playerPosition, threshold, reverseDirection: true) == true;

        private bool? IsMovementPathIntersecting(PlayerPosition playerPosition, float threshold, bool reverseDirection)
        {
            ArgumentNullException.ThrowIfNull(playerPosition);

            var actual = playerPosition.Actual;
            var previous = playerPosition.Previous;
            if (previous == null || DistanceFrom(actual) > threshold)
                return null;

            var direction = reverseDirection ? -1d : 1d;
            var directionX = ((double)actual.X - previous.X) * direction;
            var directionY = ((double)actual.Y - previous.Y) * direction;
            var directionZ = ((double)actual.Z - previous.Z) * direction;
            if (directionX == 0 && directionY == 0 && directionZ == 0)
                return null;

            var minimumT = 0d;
            var maximumT = double.PositiveInfinity;

            bool IntersectsAxis(double origin, double direction, double minimum, double maximum)
            {
                if (direction == 0)
                    return origin >= minimum && origin <= maximum;

                var firstIntersection = (minimum - origin) / direction;
                var secondIntersection = (maximum - origin) / direction;
                if (firstIntersection > secondIntersection)
                    (firstIntersection, secondIntersection) = (secondIntersection, firstIntersection);

                minimumT = Math.Max(minimumT, firstIntersection);
                maximumT = Math.Min(maximumT, secondIntersection);
                return minimumT <= maximumT;
            }

            return IntersectsAxis(actual.X, directionX, Math.Min(Start.X, End.X), Math.Max(Start.X, End.X)) &&
                   IntersectsAxis(actual.Y, directionY, Math.Min(Start.Y, End.Y), Math.Max(Start.Y, End.Y)) &&
                   IntersectsAxis(actual.Z, directionZ, Math.Min(Start.Z, End.Z), Math.Max(Start.Z, End.Z));
        }
    }
    public enum FeatureType
    {
        LOCATION,
        CHECKPOINT,
    }
}
