using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Domain.Models;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using LinkTracker.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;

public class EfLinkRepository : ILinkRepository
{
    private readonly AppDbContext _context;

    public EfLinkRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Result<TrackedLink, Failure>> AddAsync(
        long chatId,
        Uri link,
        IReadOnlyList<long> tagIds,
        CancellationToken ct = default)
    {
        var urlString = link.ToString();
        var linkEntity = await _context.Links
            .FirstOrDefaultAsync(l => l.Url == urlString, ct);

        if (linkEntity is null)
        {
            linkEntity = new LinkEntity
            {
                Url = urlString,
                LastCheckedAt = DateTime.UtcNow,
            };
            _context.Links.Add(linkEntity);
            await _context.SaveChangesAsync(ct);
        }

        var alreadyTracked = await _context.ChatLinks
            .AnyAsync(cl => cl.ChatId == chatId && cl.LinkId == linkEntity.Id, ct);

        if (alreadyTracked)
        {
            return Result.Failure<TrackedLink, Failure>(
                Error.Conflict(null, "Ссылка уже отслеживается"));
        }

        _context.ChatLinks.Add(new ChatLinkEntity
        {
            ChatId = chatId,
            LinkId = linkEntity.Id,
        });

        foreach (var tagId in tagIds)
        {
            var linkTagExists = await _context.LinkTags
                .AnyAsync(lt => lt.LinkId == linkEntity.Id && lt.TagId == tagId && lt.ChatId == chatId, ct);

            if (!linkTagExists)
            {
                _context.LinkTags.Add(new LinkTagEntity
                {
                    LinkId = linkEntity.Id,
                    TagId = tagId,
                    ChatId = chatId
                });
            }
        }

        await _context.SaveChangesAsync(ct);

        var tagNames = await _context.LinkTags
            .Where(lt => lt.LinkId == linkEntity.Id && lt.ChatId == chatId)
            .Select(lt => lt.Tag.Name)
            .ToListAsync(ct);

        return Result.Success<TrackedLink, Failure>(new TrackedLink
        {
            Id = linkEntity.Id,
            Url = link,
            Tags = tagNames,
            LastCheckedAt = linkEntity.LastCheckedAt,
            LastUpdatedAt = linkEntity.LastUpdatedAt,
        });
    }

    public async Task<Result<TrackedLink, Failure>> RemoveAsync(
        long chatId,
        Uri link,
        CancellationToken ct = default)
    {
        var urlString = link.ToString();

        var chatLink = await _context.ChatLinks
            .Include(cl => cl.Link)
            .Include(cl => cl.Link.LinkTags
                .Where(lt => lt.ChatId == chatId))
                .ThenInclude(lt => lt.Tag)
            .FirstOrDefaultAsync(cl => cl.ChatId == chatId && cl.Link.Url == urlString, ct);

        if (chatLink is null)
        {
            return Result.Failure<TrackedLink, Failure>(
                Error.NotFound(null, "Ссылка не найдена"));
        }

        var linkEntity = chatLink.Link;

        var tagNames = linkEntity.LinkTags
            .Select(lt => lt.Tag.Name)
            .ToList();

        var tagIdsToCheck = linkEntity.LinkTags
            .Select(lt => lt.TagId)
            .Distinct()
            .ToList();

        _context.ChatLinks.Remove(chatLink);
        _context.LinkTags.RemoveRange(linkEntity.LinkTags);

        if (tagIdsToCheck.Any())
        {
            var nowUsedTagIds = await _context.LinkTags
                .Where(lt => tagIdsToCheck.Contains(lt.TagId)
                             && !(lt.ChatId == chatId && lt.LinkId == linkEntity.Id))
                .Select(lt => lt.TagId)
                .Distinct()
                .ToListAsync(ct);

            var unusedTagIds = tagIdsToCheck
                .Except(nowUsedTagIds)
                .ToList();

            if (unusedTagIds.Any())
            {
                var tagsToDelete = await _context.Tags
                    .Where(t => unusedTagIds.Contains(t.Id))
                    .ToListAsync(ct);

                _context.Tags.RemoveRange(tagsToDelete);
            }
        }

        var hasOtherChats = await _context.ChatLinks
            .AnyAsync(cl => cl.LinkId == linkEntity.Id && cl.ChatId != chatId, ct);

        if (!hasOtherChats)
        {
            _context.Links.Remove(linkEntity);
        }

        await _context.SaveChangesAsync(ct);

        return Result.Success<TrackedLink, Failure>(new TrackedLink
        {
            Id = linkEntity.Id,
            Url = link,
            Tags = tagNames,
            LastCheckedAt = linkEntity.LastCheckedAt,
            LastUpdatedAt = linkEntity.LastUpdatedAt,
        });
    }

    public async Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(
        long chatId,
        CancellationToken ct = default)
    {
        var trackedLinks = await _context.ChatLinks
            .Where(cl => cl.ChatId == chatId)
            .Include(cl => cl.Link)
            .Include(cl => cl.Link.LinkTags
                .Where(lt => lt.ChatId == chatId))
            .ThenInclude(lt => lt.Tag)
            .Select(cl => new TrackedLink
            {
                Id = cl.Link.Id,
                Url = new Uri(cl.Link.Url),
                Tags = cl.Link.LinkTags
                    .Where(lt => lt.ChatId == chatId)
                    .Select(lt => lt.Tag.Name)
                    .ToList(),
                LastCheckedAt = cl.Link.LastCheckedAt,
                LastUpdatedAt = cl.Link.LastUpdatedAt,
            })
            .ToListAsync(ct);

        return Result.Success<IReadOnlyList<TrackedLink>, Failure>(trackedLinks);
    }

    public async Task<Result<IReadOnlyList<TrackedLink>, Failure>> GetAllAsync(
        long chatId,
        int offset,
        int limit,
        CancellationToken ct = default)
    {
        var linkEntities = await _context.ChatLinks
            .Where(cl => cl.ChatId == chatId)
            .OrderBy(cl => cl.LinkId)
            .Skip(offset)
            .Take(limit)
            .Select(cl => cl.Link)
            .ToListAsync(ct);

        var result = new List<TrackedLink>();

        foreach (var entity in linkEntities)
        {
            var tagNames = await _context.LinkTags
                .Where(lt => lt.LinkId == entity.Id && lt.ChatId == chatId)
                .Select(lt => lt.Tag.Name)
                .ToListAsync(ct);

            result.Add(new TrackedLink
            {
                Id = entity.Id,
                Url = new Uri(entity.Url),
                Tags = tagNames,
                LastCheckedAt = entity.LastCheckedAt,
                LastUpdatedAt = entity.LastUpdatedAt,
            });
        }

        return Result.Success<IReadOnlyList<TrackedLink>, Failure>(result.AsReadOnly());
    }

    public async Task<IReadOnlyList<(TrackedLink Link, IReadOnlyList<long> ChatIds)>> GetLinksToCheckAsync(
        int batchSize, CancellationToken ct = default)
    {
        var linksWithChats = await _context.Links
            .Where(l => l.ChatLinks.Any())
            .OrderBy(l => l.LastCheckedAt)
            .Take(batchSize)
            .Select(l => new
            {
                Link = l,
                ChatIds = l.ChatLinks.Select(cl => cl.ChatId).ToList(),
            })
            .ToListAsync(ct);

        var result = new List<(TrackedLink Link, IReadOnlyList<long> ChatIds)>();

        foreach (var item in linksWithChats)
        {
            var trackedLink = new TrackedLink
            {
                Id = item.Link.Id,
                Url = new Uri(item.Link.Url),
                Tags = [],
                LastCheckedAt = item.Link.LastCheckedAt,
                LastUpdatedAt = item.Link.LastUpdatedAt,
            };

            result.Add((trackedLink, item.ChatIds.AsReadOnly()));
        }

        return result.AsReadOnly();
    }

    public async Task UpdateLastCheckedAsync(long linkId, DateTime lastUpdatedAt, CancellationToken ct = default)
    {
        var linkEntity = await _context.Links.FindAsync([linkId], ct);

        if (linkEntity is not null)
        {
            linkEntity.LastCheckedAt = DateTime.UtcNow;
            linkEntity.LastUpdatedAt = lastUpdatedAt;
            await _context.SaveChangesAsync(ct);
        }
    }

    public async Task RemoveAllByChatAsync(long chatId, CancellationToken ct = default)
    {
        var chatLinks = await _context.ChatLinks
            .Where(cl => cl.ChatId == chatId)
            .ToListAsync(ct);

        var linkIds = chatLinks.Select(cl => cl.LinkId).ToList();

        var linkTags = await _context.LinkTags
            .Where(lt => lt.ChatId == chatId)
            .ToListAsync(ct);

        var tagIdsToCheck = linkTags
            .Select(lt => lt.TagId)
            .Distinct()
            .ToList();

        _context.LinkTags.RemoveRange(linkTags);
        _context.ChatLinks.RemoveRange(chatLinks);
        await _context.SaveChangesAsync(ct);

        foreach (var linkId in linkIds)
        {
            var remaining = await _context.ChatLinks
                .AnyAsync(cl => cl.LinkId == linkId, ct);

            if (!remaining)
            {
                var linkEntity = await _context.Links.FindAsync([linkId], ct);
                if (linkEntity is not null)
                {
                    _context.Links.Remove(linkEntity);
                }
            }
        }

        if (tagIdsToCheck.Count > 0)
        {
            var unusedTagIds = new List<long>();

            foreach (var tagId in tagIdsToCheck)
            {
                var tagStillUsed = await _context.LinkTags
                    .AnyAsync(lt => lt.TagId == tagId, ct);

                if (!tagStillUsed)
                {
                    unusedTagIds.Add(tagId);
                }
            }

            if (unusedTagIds.Count > 0)
            {
                var tagsToDelete = await _context.Tags
                    .Where(t => unusedTagIds.Contains(t.Id))
                    .ToListAsync(ct);

                _context.Tags.RemoveRange(tagsToDelete);
            }
        }

        await _context.SaveChangesAsync(ct);
    }
}
