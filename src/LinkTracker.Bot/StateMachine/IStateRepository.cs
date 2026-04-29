namespace LinkTracker.Bot.StateMachine;

public interface IStateRepository
{
    Task<UserStateEntry?> GetAsync(long chatId, CancellationToken ct = default);

    Task SetAsync(long chatId, UserStateEntry entry, CancellationToken ct = default);

    Task RemoveAsync(long chatId, CancellationToken ct = default);
}
