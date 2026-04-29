using CSharpFunctionalExtensions;
using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Scrapper.Infrastructure.EF.Data;
using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using LinkTracker.Shared.Errors;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Infrastructure.EF.Repositories.Orm;

public class EfChatRepository : IChatRepository
{
    private readonly AppDbContext _context;

    public EfChatRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<bool> ExistsAsync(long chatId, CancellationToken ct = default)
    {
        return await _context.Chats.AnyAsync(c => c.ChatId == chatId, ct);
    }

    public async Task<UnitResult<Failure>> RegisterAsync(long chatId, CancellationToken ct = default)
    {
        if (await _context.Chats.AnyAsync(c => c.ChatId == chatId, ct))
        {
            return UnitResult.Failure(Error.Conflict(null, $"Чат {chatId} уже зарегистрирован"));
        }

        _context.Chats.Add(new ChatEntity { ChatId = chatId });
        await _context.SaveChangesAsync(ct);

        return UnitResult.Success<Failure>();
    }

    public async Task<UnitResult<Failure>> DeleteAsync(long chatId, CancellationToken ct = default)
    {
        var chat = await _context.Chats.FindAsync([chatId], ct);

        if (chat is null)
        {
            return UnitResult.Failure(Error.NotFound(null, $"Чат {chatId} не найден"));
        }

        _context.Chats.Remove(chat);
        await _context.SaveChangesAsync(ct);

        return UnitResult.Success<Failure>();
    }

    public async Task<IReadOnlyList<long>> GetAllChatIdsAsync(CancellationToken ct = default)
    {
        return await _context.Chats
            .Select(c => c.ChatId)
            .ToListAsync(ct);
    }
}
