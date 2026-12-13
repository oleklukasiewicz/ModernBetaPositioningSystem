using ModernBetaPositioningSystem.Events;
using ModernBetaPositioningSystem.Models;
using System.Collections.Concurrent;
using System.Text.Json;

namespace ModernBetaPositioningSystem.Services;

public class PositionService
{
    private readonly string _endpointUrl;
    private readonly HttpClient _httpClient;
    private readonly ConcurrentDictionary<string, PlayerPosition> _trackedPlayers = new(StringComparer.Ordinal);
    private readonly Func<string, WorldPositions> _converter;
    private readonly SemaphoreSlim _trackingGate = new(1, 1);
    private readonly int _maxFetchRetryCount;
    private readonly int _fetchRetryDelayMs;
    private volatile bool _stopTrackingRequested;

    public event EventHandler<PlayerPositionsFetchedEventArgs>? OnPositionsFetched;
    public event EventHandler<PlayerPositionUpdatedEventArgs>? OnPlayerPositionUpdated;
    public event EventHandler<PlayerPositionAddedEventArgs>? OnPlayerPositionAdded;
    public event EventHandler<PlayerPositionDisposedEventArgs>? OnPlayerPositionDisposed;

    public PositionService(string endpointUrl, string apiKey, int maxFetchRetryCount = 0, int fetchRetryDelayMs = 1000, HttpClient? httpClient = null, Func<string, WorldPositions>? converter = null)
    {
        _endpointUrl = endpointUrl;
        _httpClient = httpClient ?? new HttpClient();
        if (!_httpClient.DefaultRequestHeaders.Contains("X-API-Key"))
            _httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);

        _converter = converter ?? DeserializeWorldPositions;
        _maxFetchRetryCount = maxFetchRetryCount < 0 ? 0 : maxFetchRetryCount;
        _fetchRetryDelayMs = fetchRetryDelayMs < 0 ? 0 : fetchRetryDelayMs;
    }

    private static WorldPositions DeserializeWorldPositions(string payload)
    {
        var result = JsonSerializer.Deserialize<WorldPositions>(payload, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return result ?? throw new InvalidOperationException("Failed to deserialize WorldPositions from payload.");
    }

    public async Task<List<PlayerPosition>> Track()
    {
        await _trackingGate.WaitAsync();
        try
        {
            var worldPositions = await FetchPositionsAsync();
            if (worldPositions?.Players == null)
                return new List<PlayerPosition>(_trackedPlayers.Values);

            var activeUsernames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var position in worldPositions.Players)
            {
                var username = NormalizeUsername(position.Username);
                if (username == null || !activeUsernames.Add(username))
                    continue;

                if (_trackedPlayers.TryGetValue(username, out var previous))
                {
                    var updated = previous.WithPosition(position);
                    _trackedPlayers[username] = updated;
                    OnPlayerPositionUpdated?.Invoke(this, new PlayerPositionUpdatedEventArgs(updated, previous));
                    continue;
                }

                var added = new PlayerPosition(username, position);
                _trackedPlayers[username] = added;
                OnPlayerPositionAdded?.Invoke(this, new PlayerPositionAddedEventArgs(added));
                OnPlayerPositionUpdated?.Invoke(this, new PlayerPositionUpdatedEventArgs(added, null));
            }

            foreach (var tracked in _trackedPlayers)
            {
                if (!activeUsernames.Contains(tracked.Key) && _trackedPlayers.TryRemove(tracked.Key, out var removed))
                    OnPlayerPositionDisposed?.Invoke(this, new PlayerPositionDisposedEventArgs(removed));
            }

            var result = new List<PlayerPosition>(_trackedPlayers.Values);
            OnPositionsFetched?.Invoke(this, new PlayerPositionsFetchedEventArgs(result));
            return result;
        }
        finally
        {
            _trackingGate.Release();
        }
    }

    public bool IsTracked(string? username)
    {
        var normalizedUsername = NormalizeUsername(username);
        return normalizedUsername != null && _trackedPlayers.ContainsKey(normalizedUsername);
    }

    public static string? NormalizeUsername(string? username) =>
        string.IsNullOrWhiteSpace(username) ? null : username.Trim().ToUpperInvariant();

    private async Task<WorldPositions?> FetchPositionsAsync()
    {
        for (var attempt = 0; attempt <= _maxFetchRetryCount; attempt++)
        {
            try
            {
                var response = await _httpClient.GetStringAsync(_endpointUrl);
                return _converter(response);
            }
            catch (HttpRequestException ex) when (IsNonRetriableClientError(ex))
            {
                Console.Error.WriteLine($"Error fetching positions (non-retriable client error): {(int)ex.StatusCode!.Value} {ex.StatusCode}. Tracking loop will stop.");
                _stopTrackingRequested = true;
                return null;
            }
            catch (Exception ex)
            {
                var attemptNumber = attempt + 1;
                var totalAttempts = _maxFetchRetryCount + 1;
                Console.Error.WriteLine($"Error fetching positions (attempt {attemptNumber}/{totalAttempts}): {ex.Message}");

                if (attempt == _maxFetchRetryCount)
                    return null;

                await DelayIfConfiguredAsync(CancellationToken.None);
            }
        }

        return null;
    }

    public async Task StartTrackingLoop(CancellationToken ct, int milliseconds = 1010)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(milliseconds));
        try
        {
            while (!_stopTrackingRequested && await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    await Track();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Error in tracking loop: {ex.Message}");
                    await DelayIfConfiguredAsync(ct);
                }
            }

            if (_stopTrackingRequested)
                Console.Error.WriteLine("Stopping tracking loop due to a non-retriable fetch error.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private static bool IsNonRetriableClientError(HttpRequestException ex) =>
        ex.StatusCode.HasValue && (int)ex.StatusCode.Value == 401;

    private async Task DelayIfConfiguredAsync(CancellationToken ct)
    {
        if (_fetchRetryDelayMs <= 0)
            return;

        await Task.Delay(_fetchRetryDelayMs, ct);
    }
}
