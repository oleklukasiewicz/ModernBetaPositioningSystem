using ModernBetaPositioningSystem.Events.Positions;
using ModernBetaPositioningSystem.Integration.Models;
using ModernBetaPositioningSystem.Models.Positions;
using System.Collections.Concurrent;
using System.Text.Json;

namespace ModernBetaPositioningSystem.Services;

public class PositionService
{
    private Dictionary<string, PlayerPosition> _playerPositions { get; set; } = new();
    private int _fetchInterval = 1000;
    private Func<Task<IEnumerable<PlayerPosition>>>? _fetchPositions;

    public event EventHandler<PositionsFetchedEventArgs>? OnPositionsFetched;
    public event EventHandler<PositionUpdatedEventArgs>? OnPositionUpdated;
    public event EventHandler<PositionAddedEventArgs>? OnPositionAdded;
    public event EventHandler<PositionDisposedEventArgs>? OnPositionDisposed;

    public PositionService(Func<Task<IEnumerable<PlayerPosition>>>? fetchPositions, int fetchInterval = 1000)
    {
        _fetchPositions = fetchPositions;
        _fetchInterval = fetchInterval;
    }
    public async Task Track(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(_fetchInterval));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (_fetchPositions == null)
                    continue;
                var fetchedPositions = await _fetchPositions.Invoke();
                OnPositionsFetched?.Invoke(this, new PositionsFetchedEventArgs(fetchedPositions.ToList()));
                foreach (var fetchedPosition in fetchedPositions)
                {
                    if (_playerPositions.TryGetValue(fetchedPosition.Username, out var existingPosition))
                    {
                        existingPosition.UpdatePosition(fetchedPosition.Actual);
                        OnPositionUpdated?.Invoke(this, new PositionUpdatedEventArgs(existingPosition));
                    }
                    else
                    {
                        _playerPositions[fetchedPosition.Username] = fetchedPosition;
                        OnPositionAdded?.Invoke(this, new PositionAddedEventArgs(fetchedPosition));
                    }
                }
                var noLongerTrackingUsernames = _playerPositions.Keys.Except(fetchedPositions.Select(p => p.Username)).ToList();
                foreach (var username in noLongerTrackingUsernames)
                {
                    var playerPosition = _playerPositions[username];
                    if (playerPosition.IsTracked == false)
                    {
                        _playerPositions.Remove(username);
                        OnPositionDisposed?.Invoke(this, new PositionDisposedEventArgs(playerPosition));
                    }
                }
            }

        }
        catch (OperationCanceledException)
        {
            
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error in Track method: {ex.Message}");
        }
    }
    public bool IsTracked(string username)
    {
        return _playerPositions.ContainsKey(username);
    }
}
