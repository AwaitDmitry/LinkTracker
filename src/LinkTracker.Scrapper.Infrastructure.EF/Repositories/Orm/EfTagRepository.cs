using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using LinkTracker.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;

public class EfTagRepository : ITagRepository
{
    private readonly AppDbContext _context;

    public EfTagRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<string>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Tags
            .OrderBy(t => t.Name)
            .Select(t => t.Name)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetByLinkIdAsync(long linkId, long chatId, CancellationToken ct = default)
    {
        return await _context.LinkTags
            .Where(lt => lt.LinkId == linkId && lt.ChatId == chatId)
            .OrderBy(lt => lt.Tag.Name)
            .Select(lt => lt.Tag.Name)
            .ToListAsync(ct);
    }

    public async Task<UnitResult<Failure>> AddAsync(long linkId, long chatId, string tagName, CancellationToken ct = default)
    {
        var tagEntity = await _context.Tags
            .FirstOrDefaultAsync(t => t.Name == tagName, ct);

        if (tagEntity is null)
        {
            tagEntity = new TagEntity { Name = tagName };
            _context.Tags.Add(tagEntity);
            await _context.SaveChangesAsync(ct);
        }

        var exists = await _context.LinkTags
            .AnyAsync(lt => lt.LinkId == linkId && lt.TagId == tagEntity.Id && lt.ChatId == chatId, ct);

        if (exists)
        {
            return UnitResult.Failure(Error.Conflict(null, "Тег уже привязан к ссылке"));
        }

        _context.LinkTags.Add(new LinkTagEntity
        {
            LinkId = linkId,
            TagId = tagEntity.Id,
            ChatId = chatId,
        });

        await _context.SaveChangesAsync(ct);

        return UnitResult.Success<Failure>();
    }

    public async Task<IReadOnlyList<long>> ResolveTagIdsAsync(IReadOnlyList<string> tagNames, CancellationToken ct = default)
    {
        var ids = new List<long>();

        foreach (var name in tagNames)
        {
            var tagEntity = await _context.Tags
                .FirstOrDefaultAsync(t => t.Name == name, ct);

            if (tagEntity is null)
            {
                tagEntity = new TagEntity { Name = name };
                _context.Tags.Add(tagEntity);
                await _context.SaveChangesAsync(ct);
            }

            ids.Add(tagEntity.Id);
        }

        return ids.AsReadOnly();
    }

    public async Task<UnitResult<Failure>> RemoveAsync(long linkId, long chatId, string tagName, CancellationToken ct = default)
    {
        var tagEntity = await _context.Tags
            .FirstOrDefaultAsync(t => t.Name == tagName, ct);

        if (tagEntity is null)
        {
            return UnitResult.Failure(Error.NotFound(null, "Тег не найден для данной ссылки"));
        }

        var linkTag = await _context.LinkTags
            .FirstOrDefaultAsync(lt => lt.LinkId == linkId && lt.TagId == tagEntity.Id && lt.ChatId == chatId, ct);

        if (linkTag is null)
        {
            return UnitResult.Failure(Error.NotFound(null, "Тег не найден для данной ссылки"));
        }

        _context.LinkTags.Remove(linkTag);
        await _context.SaveChangesAsync(ct);

        var tagStillUsed = await _context.LinkTags
            .AnyAsync(lt => lt.TagId == tagEntity.Id, ct);

        if (!tagStillUsed)
        {
            _context.Tags.Remove(tagEntity);
            await _context.SaveChangesAsync(ct);
        }

        return UnitResult.Success<Failure>();
    }
}
