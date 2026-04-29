using System.Collections.Concurrent;

namespace LinkTracker.Bot.StateMachine;

public class InMemoryStateRepository : IStateRepository
{
    private readonly ConcurrentDictionary<long, UserStateEntry> _states = new();

    public Task<UserStateEntry?> GetAsync(long chatId, CancellationToken ct = default)
    {
        _states.TryGetValue(chatId, out var entry);
        return Task.FromResult(entry);
    }

    public Task SetAsync(long chatId, UserStateEntry entry, CancellationToken ct = default)
    {
        _states[chatId] = entry;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(long chatId, CancellationToken ct = default)
    {
        _states.TryRemove(chatId, out _);
        return Task.CompletedTask;
    }
}
