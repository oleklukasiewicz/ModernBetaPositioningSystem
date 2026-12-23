using ModernBetaPositioningSystem.Integration.Models;
using ModernBetaPositioningSystem.Models.Positions;
using System.Text.Json;

namespace ModernBetaPositioningSystem.Integration
{
    public class PlayerPositionsFetch
    {
        private readonly HttpClient httpClient;
        private readonly string endpoint;
        private readonly string apiKey;

        public PlayerPositionsFetch(HttpClient httpClient, string endpoint, string apiKey)
        {
            this.httpClient = httpClient;
            this.endpoint = endpoint;
            this.apiKey = apiKey;
        }
        public async Task<IEnumerable<PlayerPosition>> FetchPlayerPositionsAsync()
        {
            if (!httpClient.DefaultRequestHeaders.Contains("X-API-Key"))
                httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);

            var response = await httpClient.GetAsync(endpoint);

            var content = await response.Content.ReadAsStringAsync();
            var worldPositions = DeserializeWorldPositions(content);

            return worldPositions.Players.Select(p => new PlayerPosition(p.Username.ToUpper(), new Position(p.X, p.Y, p.Z), null)).ToList();

        }
        private WorldPositions DeserializeWorldPositions(string payload)
        {
            var result = JsonSerializer.Deserialize<WorldPositions>(payload, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result ?? throw new InvalidOperationException("Failed to deserialize WorldPositions from payload.");
        }
    }
}
