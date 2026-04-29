using CSharpFunctionalExtensions;
using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Shared.Errors;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;

public class DapperTagRepository : ITagRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public DapperTagRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<IReadOnlyList<string>> GetAllAsync(CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        var result = await connection.QueryAsync<string>(
            new CommandDefinition(
                "SELECT name FROM tags ORDER BY name",
                cancellationToken: ct));

        return result.ToList().AsReadOnly();
    }

    public async Task<IReadOnlyList<string>> GetByLinkIdAsync(long linkId, long chatId, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        var result = await connection.QueryAsync<string>(
            new CommandDefinition(
                @"SELECT t.name FROM tags t
                  JOIN link_tag lt ON lt.tag_id = t.id
                  WHERE lt.link_id = @LinkId AND lt.chat_id = @ChatId
                  ORDER BY t.name",
                new { LinkId = linkId, ChatId = chatId },
                cancellationToken: ct));

        return result.ToList().AsReadOnly();
    }

    public async Task<UnitResult<Failure>> AddAsync(long linkId, long chatId, string tagName, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var tagId = await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(
                @"INSERT INTO tags (name) VALUES (@Name)
                  ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
                  RETURNING id",
                new { Name = tagName },
                cancellationToken: ct));

        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO link_tag (link_id, tag_id, chat_id) VALUES (@LinkId, @TagId, @ChatId) ON CONFLICT DO NOTHING",
                new { LinkId = linkId, TagId = tagId, ChatId = chatId },
                cancellationToken: ct));

        return rows == 0
            ? UnitResult.Failure(Error.Conflict(null, "Тег уже привязан к ссылке"))
            : UnitResult.Success<Failure>();
    }

    public async Task<IReadOnlyList<long>> ResolveTagIdsAsync(IReadOnlyList<string> tagNames, CancellationToken ct = default)
    {
        if (tagNames.Count == 0)
        {
            return Array.Empty<long>();
        }

        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var ids = new List<long>();

        foreach (var name in tagNames)
        {
            var tagId = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    @"INSERT INTO tags (name) VALUES (@Name)
                      ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
                      RETURNING id",
                    new { Name = name },
                    cancellationToken: ct));

            ids.Add(tagId);
        }

        return ids.AsReadOnly();
    }

    public async Task<UnitResult<Failure>> RemoveAsync(long linkId, long chatId, string tagName, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var tagId = await connection.ExecuteScalarAsync<long?>(
            new CommandDefinition(
                "SELECT id FROM tags WHERE name = @TagName",
                new { TagName = tagName },
                cancellationToken: ct));

        if (tagId is null)
        {
            return UnitResult.Failure(Error.NotFound(null, "Тег не найден для данной ссылки"));
        }

        await connection.ExecuteAsync(
            new CommandDefinition(
                @"DELETE FROM link_tag
                  WHERE link_id = @LinkId AND tag_id = @TagId AND chat_id = @ChatId",
                new { LinkId = linkId, TagId = tagId.Value, ChatId = chatId },
                cancellationToken: ct));

        var tagStillUsed = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                "SELECT EXISTS(SELECT 1 FROM link_tag WHERE tag_id = @TagId)",
                new { TagId = tagId.Value },
                cancellationToken: ct));

        if (!tagStillUsed)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    "DELETE FROM tags WHERE id = @TagId",
                    new { TagId = tagId.Value },
                    cancellationToken: ct));
        }

        return UnitResult.Success<Failure>();
    }
}
