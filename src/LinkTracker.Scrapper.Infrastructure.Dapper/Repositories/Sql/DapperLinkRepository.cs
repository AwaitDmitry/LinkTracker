using CSharpFunctionalExtensions;
using Dapper;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Shared.Errors;
using Npgsql;

namespace LinkTracker.Scrapper.Infrastructure.Dapper.Repositories.Sql;

public class DapperLinkRepository : ILinkRepository
{
    private readonly NpgsqlDataSource _dataSource;

    public DapperLinkRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<Result<TrackedLink, Failure>> AddAsync(
        long chatId,
        Uri link,
        IReadOnlyList<long> tagIds,
        CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var linkId = await connection.ExecuteScalarAsync<long>(
            new CommandDefinition(
                @"INSERT INTO links (url) VALUES (@Url)
                  ON CONFLICT (url) DO UPDATE SET url = EXCLUDED.url
                  RETURNING id",
                new { Url = link.ToString() },
                cancellationToken: ct));

        var exists = await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                "SELECT EXISTS(SELECT 1 FROM chat_link WHERE chat_id = @ChatId AND link_id = @LinkId)",
                new { ChatId = chatId, LinkId = linkId },
                cancellationToken: ct));

        if (exists)
        {
            return Result.Failure<TrackedLink, Failure>(
                Error.Conflict(null, "Ссылка уже отслеживается"));
        }

        await connection.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO chat_link (chat_id, link_id) VALUES (@ChatId, @LinkId)",
                new { ChatId = chatId, LinkId = linkId },
                cancellationToken: ct));

        foreach (var tagId in tagIds)
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO link_tag (link_id, tag_id, chat_id) VALUES (@LinkId, @TagId, @ChatId) ON CONFLICT DO NOTHING",
                    new { LinkId = linkId, TagId = tagId, ChatId = chatId },
                    cancellationToken: ct));
        }

        var linkRow = await connection.QuerySingleAsync<LinkRow>(
            new CommandDefinition(
                "SELECT id, url, last_checked_at, last_updated_at FROM links WHERE id = @Id",
                new { Id = linkId },
                cancellationToken: ct));

        var tagNames = (await connection.QueryAsync<string>(
            new CommandDefinition(
                @"SELECT t.name FROM tags t
                  JOIN link_tag lt ON lt.tag_id = t.id
                  WHERE lt.link_id = @LinkId AND lt.chat_id = @ChatId",
                new { LinkId = linkId, ChatId = chatId },
                cancellationToken: ct))).ToList();

        return Result.Success<TrackedLink, Failure>(new TrackedLink
        {
            Id = linkRow.Id,
            Url = new Uri(linkRow.Url),
            Tags = tagNames,
            LastCheckedAt = linkRow.LastCheckedAt,
            LastUpdatedAt = linkRow.LastUpdatedAt,
        });
    }

    public async Task<Result<TrackedLink, Failure>> RemoveAsync(
        long chatId,
        Uri link,
        CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var linkRow = await connection.QuerySingleOrDefaultAsync<LinkRow>(
            new CommandDefinition(
                "SELECT id, url, last_checked_at, last_updated_at FROM links WHERE url = @Url",
                new { Url = link.ToString() },
                cancellationToken: ct));

        if (linkRow is null)
        {
            return Result.Failure<TrackedLink, Failure>(
                Error.NotFound(null, "Ссылка не найдена"));
        }

        await connection.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM chat_link WHERE chat_id = @ChatId AND link_id = @LinkId",
                new { ChatId = chatId, LinkId = linkRow.Id },
                cancellationToken: ct));

        var tagNames = (await connection.QueryAsync<string>(
            new CommandDefinition(
                @"SELECT t.name FROM tags t
                  JOIN link_tag lt ON lt.tag_id = t.id
                  WHERE lt.link_id = @LinkId AND lt.chat_id = @ChatId",
                new { LinkId = linkRow.Id, ChatId = chatId },
                cancellationToken: ct))).ToList();

        await connection.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM link_tag WHERE link_id = @LinkId AND chat_id = @ChatId",
                new { LinkId = linkRow.Id, ChatId = chatId },
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                @"DELETE FROM tags WHERE NOT EXISTS (
                      SELECT 1 FROM link_tag lt WHERE lt.tag_id = tags.id
                  )",
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                @"DELETE FROM links WHERE id = @Id
                  AND NOT EXISTS (SELECT 1 FROM chat_link WHERE link_id = @Id)",
                new { Id = linkRow.Id },
                cancellationToken: ct));

        return Result.Success<TrackedLink, Failure>(new TrackedLink
        {
            Id = linkRow.Id,
            Url = new Uri(linkRow.Url),
            Tags = tagNames,
            LastCheckedAt = linkRow.LastCheckedAt,
            LastUpdatedAt = linkRow.LastUpdatedAt,
        });
    }

    public async Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(
        long chatId,
        CancellationToken ct = default)
    {
        return await GetAllAsync(chatId, 0, int.MaxValue, ct);
    }

    public async Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(
        long chatId,
        int offset,
        int limit,
        CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var linkRows = (await connection.QueryAsync<LinkRow>(
            new CommandDefinition(
                @"SELECT l.id, l.url, l.last_checked_at, l.last_updated_at
                  FROM links l
                  JOIN chat_link cl ON cl.link_id = l.id
                  WHERE cl.chat_id = @ChatId
                  ORDER BY l.id
                  OFFSET @Offset LIMIT @Limit",
                new { ChatId = chatId, Offset = offset, Limit = limit },
                cancellationToken: ct))).ToList();

        var result = new List<TrackedLink>();

        foreach (var row in linkRows)
        {
            var tagNames = (await connection.QueryAsync<string>(
                new CommandDefinition(
                    @"SELECT t.name FROM tags t
                      JOIN link_tag lt ON lt.tag_id = t.id
                      WHERE lt.link_id = @LinkId AND lt.chat_id = @ChatId",
                    new { LinkId = row.Id, ChatId = chatId },
                    cancellationToken: ct))).ToList();

            result.Add(new TrackedLink
            {
                Id = row.Id,
                Url = new Uri(row.Url),
                Tags = tagNames,
                LastCheckedAt = row.LastCheckedAt,
                LastUpdatedAt = row.LastUpdatedAt,
            });
        }

        return Result.Success<IReadOnlyList<TrackedLink>, Failure>(result.AsReadOnly());
    }

    public async Task<IReadOnlyList<(TrackedLink Link, IReadOnlyList<long> ChatIds)>> GetLinksToCheckAsync(
        int batchSize, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        var linkRows = (await connection.QueryAsync<LinkRow>(
            new CommandDefinition(
                @"SELECT DISTINCT l.id, l.url, l.last_checked_at, l.last_updated_at
                  FROM links l
                  JOIN chat_link cl ON cl.link_id = l.id
                  ORDER BY l.last_checked_at ASC NULLS FIRST
                  LIMIT @BatchSize",
                new { BatchSize = batchSize },
                cancellationToken: ct))).ToList();

        var result = new List<(TrackedLink Link, IReadOnlyList<long> ChatIds)>();

        foreach (var row in linkRows)
        {
            var chatIds = (await connection.QueryAsync<long>(
                new CommandDefinition(
                    "SELECT chat_id FROM chat_link WHERE link_id = @LinkId",
                    new { LinkId = row.Id },
                    cancellationToken: ct))).ToList();

            var trackedLink = new TrackedLink
            {
                Id = row.Id,
                Url = new Uri(row.Url),
                Tags = [],
                LastCheckedAt = row.LastCheckedAt,
                LastUpdatedAt = row.LastUpdatedAt,
            };

            result.Add((trackedLink, chatIds.AsReadOnly()));
        }

        return result.AsReadOnly();
    }

    public async Task UpdateLastCheckedAsync(long linkId, DateTime lastUpdatedAt, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);
        await connection.ExecuteAsync(
            new CommandDefinition(
                @"UPDATE links SET last_checked_at = @Now, last_updated_at = @LastUpdatedAt
                  WHERE id = @Id",
                new { Id = linkId, Now = DateTime.UtcNow, LastUpdatedAt = lastUpdatedAt },
                cancellationToken: ct));
    }

    public async Task RemoveAllByChatAsync(long chatId, CancellationToken ct = default)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(ct);

        await connection.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM link_tag WHERE chat_id = @ChatId",
                new { ChatId = chatId },
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                "DELETE FROM chat_link WHERE chat_id = @ChatId",
                new { ChatId = chatId },
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                @"DELETE FROM links WHERE id NOT IN (
                      SELECT DISTINCT link_id FROM chat_link
                  )",
                cancellationToken: ct));

        await connection.ExecuteAsync(
            new CommandDefinition(
                @"DELETE FROM tags WHERE NOT EXISTS (
                      SELECT 1 FROM link_tag lt WHERE lt.tag_id = tags.id
                  )",
                cancellationToken: ct));
    }

    private class LinkRow
    {
        public long Id { get; set; }
        public string Url { get; set; } = null!;
        public DateTime LastCheckedAt { get; set; }
        public DateTime? LastUpdatedAt { get; set; }
    }
}
