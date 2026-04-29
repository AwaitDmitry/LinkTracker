//надо перестать работать с nullable, заменить на Result и подумать над dictionary, если заменять хранение inmemory на БД, либо в постгре хранить jsonb.

namespace LinkTracker.Bot.StateMachine;

public class FsmContext : IFsmContext
{
    private readonly long _chatId;
    private readonly IStateRepository _repository;

    public FsmContext(long chatId, IStateRepository repository)
    {
        _chatId = chatId;
        _repository = repository;
    }

    public async Task<State?> GetStateAsync(CancellationToken ct = default)
    {
        var entry = await _repository.GetAsync(_chatId, ct);
        return entry?.CurrentState;
    }

    public async Task SetStateAsync(State state, CancellationToken ct = default)
    {
        var entry = await _repository.GetAsync(_chatId, ct);
        var data = entry?.Data ?? new Dictionary<string, string>();
        await _repository.SetAsync(_chatId, new UserStateEntry(state, data), ct);
    }

    public async Task ClearAsync(CancellationToken ct = default)
    {
        await _repository.RemoveAsync(_chatId, ct);
    }

    public async Task SetDataAsync(string key, string value, CancellationToken ct = default)
    {
        var entry = await _repository.GetAsync(_chatId, ct);
        var data = entry?.Data ?? new Dictionary<string, string>();
        data[key] = value;

        var state = entry?.CurrentState;
        if (state is not null)
        {
            await _repository.SetAsync(_chatId, new UserStateEntry(state, data), ct);
        }
    }

    public async Task<string?> GetDataAsync(string key, CancellationToken ct = default)
    {
        var entry = await _repository.GetAsync(_chatId, ct);
        return entry?.Data.GetValueOrDefault(key);
    }

    public async Task<Dictionary<string, string>> GetAllDataAsync(CancellationToken ct = default)
    {
        var entry = await _repository.GetAsync(_chatId, ct);
        return entry?.Data ?? new Dictionary<string, string>();
    }
}
