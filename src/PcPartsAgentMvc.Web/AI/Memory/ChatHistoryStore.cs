using Microsoft.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.AI.Memory;

public sealed class ChatHistoryStore(AppDbContext dbContext)
{
    private const int MaximumTitleLength = 120;
    private readonly AppDbContext _dbContext = dbContext;

    public async Task<ChatSession> CreateSessionAsync(CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var session = new ChatSession
        {
            SessionKey = Guid.NewGuid(),
            Title = "New Chat",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            StateJson = "{}"
        };

        _dbContext.ChatSessions.Add(session);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task<IReadOnlyList<ChatSession>> ListSessionsAsync(CancellationToken cancellationToken) =>
        await _dbContext.ChatSessions
            .AsNoTracking()
            .OrderByDescending(session => session.UpdatedAtUtc)
            .ThenByDescending(session => session.Id)
            .ToListAsync(cancellationToken);

    public Task<ChatSession?> GetSessionAsync(int id, CancellationToken cancellationToken) =>
        _dbContext.ChatSessions.AsNoTracking().SingleOrDefaultAsync(session => session.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ChatTurn>> GetTurnsAsync(int sessionId, CancellationToken cancellationToken) =>
        await _dbContext.ChatTurns
            .AsNoTracking()
            .Where(turn => turn.ChatSessionId == sessionId)
            .OrderBy(turn => turn.CreatedAtUtc)
            .ThenBy(turn => turn.Id)
            .ToListAsync(cancellationToken);

    public async Task<ChatTurn> AppendTurnAsync(
        int sessionId,
        string role,
        string content,
        string sourceTag,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceTag);

        var session = await _dbContext.ChatSessions
            .SingleOrDefaultAsync(candidate => candidate.Id == sessionId, cancellationToken)
            ?? throw new KeyNotFoundException($"Chat session {sessionId} was not found.");

        var createdAtUtc = DateTimeOffset.UtcNow;
        if (string.Equals(role, "user", StringComparison.OrdinalIgnoreCase) &&
            !await _dbContext.ChatTurns.AnyAsync(
                turn => turn.ChatSessionId == sessionId && turn.Role == "user",
                cancellationToken))
        {
            session.Title = CreateTitle(content);
        }

        session.UpdatedAtUtc = createdAtUtc;
        var turn = new ChatTurn
        {
            ChatSessionId = sessionId,
            Role = role,
            Content = content,
            SourceTag = sourceTag,
            CreatedAtUtc = createdAtUtc
        };

        _dbContext.ChatTurns.Add(turn);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return turn;
    }

    public static string CreateTitle(string prompt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        var title = string.Join(' ', prompt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return title.Length <= MaximumTitleLength ? title : string.Concat(title.AsSpan(0, MaximumTitleLength - 3), "...");
    }
}
