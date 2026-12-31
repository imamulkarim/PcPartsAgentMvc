using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Web.AI.Memory;

public sealed class ChatSessionContext
{
    private int? _sessionId;
    private Guid? _sessionKey;

    public void SetCurrentSession(ChatSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        SetCurrentSession(session.Id, session.SessionKey);
    }

    public void SetCurrentSession(int sessionId, Guid sessionKey)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sessionId);
        if (sessionKey == Guid.Empty)
        {
            throw new ArgumentException("A valid chat session key is required.", nameof(sessionKey));
        }

        if (_sessionId is not null && (_sessionId != sessionId || _sessionKey != sessionKey))
        {
            throw new InvalidOperationException("A request cannot switch between chat sessions.");
        }

        _sessionId = sessionId;
        _sessionKey = sessionKey;
    }

    public int RequireSessionId() =>
        _sessionId ?? throw new InvalidOperationException("A chat session must be selected for this request.");

    public Guid RequireSessionKey() =>
        _sessionKey ?? throw new InvalidOperationException("A chat session must be selected for this request.");
}
