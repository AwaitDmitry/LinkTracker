namespace LinkTracker.Bot.StateMachine;

public interface IFsmContext
{
    Task<State?> GetStateAsync(CancellationToken ct = default);

    Task SetStateAsync(State state, CancellationToken ct = default);

    Task ClearAsync(CancellationToken ct = default);

    Task SetDataAsync(string key, string value, CancellationToken ct = default);

    Task<string?> GetDataAsync(string key, CancellationToken ct = default);

    Task<Dictionary<string, string>> GetAllDataAsync(CancellationToken ct = default);
}
