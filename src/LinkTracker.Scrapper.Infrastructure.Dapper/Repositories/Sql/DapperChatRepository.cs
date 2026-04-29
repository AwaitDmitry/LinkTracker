using CSharpFunctionalExtensions;
using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Shared.Errors;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;

public class DapperChatRepository : IChatRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public DapperChatRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<bool> ExistsAsync(long chatId, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                "SELECT EXISTS(SELECT 1 FROM chats WHERE chat_id = @ChatId)",
                new { ChatId = chatId },
                cancellationToken: ct));
    }

    public async Task<UnitResult<Failure>> RegisterAsync(long chatId, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO chats (chat_id) VALUES (@ChatId) ON CONFLICT DO NOTHING",
                new { ChatId = chatId },
                cancellationToken: ct));

        return rows == 0
            ? UnitResult.Failure(Error.Conflict(null, $"Чат {chatId} уже зарегистрирован"))
            : UnitResult.Success<Failure>();
    }

    public async Task<UnitResult<Failure>> DeleteAsync(long chatId, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM chats WHERE chat_id = @ChatId",
                new { ChatId = chatId },
                cancellationToken: ct));

        return rows == 0
            ? UnitResult.Failure(Error.NotFound(null, $"Чат {chatId} не найден"))
            : UnitResult.Success<Failure>();
    }

    public async Task<IReadOnlyList<long>> GetAllChatIdsAsync(CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        var result = await connection.QueryAsync<long>(
            new CommandDefinition(
                "SELECT chat_id FROM chats",
                cancellationToken: ct));

        return result.ToList().AsReadOnly();
    }
}
