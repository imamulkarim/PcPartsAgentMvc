using System.Text;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using PcPartsAgentMvc.Web.AI.Memory;
using PcPartsAgentMvc.Web.AI.Tools;
using PcPartsAgentMvc.Web.Domain;
using PcPartsAgentMvc.Web.Models;

namespace PcPartsAgentMvc.Web.Controllers;

[ApiController]
[Route("chat")]
public sealed class ChatController(
    ChatHistoryStore historyStore,
    AIAgent agent,
    ChatSessionContext sessionContext,
    OrderDraftTools draftTools,
    ILogger<ChatController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ChatHistoryStore _historyStore = historyStore;
    private readonly AIAgent _agent = agent;
    private readonly ChatSessionContext _sessionContext = sessionContext;
    private readonly OrderDraftTools _draftTools = draftTools;
    private readonly ILogger<ChatController> _logger = logger;

    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<ChatSessionSummaryVm>>> GetSessions(CancellationToken cancellationToken)
    {
        var sessions = await _historyStore.ListSessionsAsync(cancellationToken);
        return Ok(sessions.Select(ToSummary).ToArray());
    }

    [HttpGet("sessions/{id:int}/turns")]
    public async Task<ActionResult<IReadOnlyList<ChatTurnVm>>> GetTurns(int id, CancellationToken cancellationToken)
    {
        if (await _historyStore.GetSessionAsync(id, cancellationToken) is null)
        {
            return NotFound();
        }

        var turns = await _historyStore.GetTurnsAsync(id, cancellationToken);
        return Ok(turns.Select(ToViewModel).ToArray());
    }

    [HttpGet("sessions/{id:int}/draft")]
    public async Task<IActionResult> GetPendingDraft(int id, CancellationToken cancellationToken)
    {
        var session = await _historyStore.GetSessionAsync(id, cancellationToken);
        if (session is null)
        {
            return NotFound();
        }

        var draft = await _draftTools.GetPendingOrderDraftAsync(session.SessionKey, cancellationToken);
        return draft is null ? NoContent() : Ok(draft);
    }

    [HttpPost("sessions")]
    public async Task<ActionResult<ChatSessionSummaryVm>> CreateSession(CancellationToken cancellationToken)
    {
        var session = await _historyStore.CreateSessionAsync(cancellationToken);
        var viewModel = ToSummary(session);
        return CreatedAtAction(nameof(GetTurns), new { id = session.Id }, viewModel);
    }

    [HttpPost("sessions/{id:int}/draft/confirm")]
    public async Task<ActionResult<OrderDraftToolResult>> ConfirmDraft(
        int id,
        [FromBody] ConfirmOrderDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.Confirm)
        {
            return BadRequest("Explicit confirmation is required to create an order.");
        }

        var session = await GetSessionAndSetContextAsync(id, cancellationToken);
        if (session is null)
        {
            return NotFound();
        }

        var result = await _draftTools.ConfirmCreateOrderAsync(
            session.SessionKey.ToString("D"),
            confirm: true,
            cancellationToken);
        await _historyStore.AppendTurnAsync(id, "assistant", result.Message, "Internal", cancellationToken);
        return Ok(result);
    }

    [HttpPost("sessions/{id:int}/draft/cancel")]
    public async Task<ActionResult<OrderDraftToolResult>> CancelDraft(
        int id,
        [FromBody] CancelOrderDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.Cancel)
        {
            return BadRequest("Set cancel to true to discard the pending order draft.");
        }

        var session = await GetSessionAndSetContextAsync(id, cancellationToken);
        if (session is null)
        {
            return NotFound();
        }

        var result = await _draftTools.ConfirmCreateOrderAsync(
            session.SessionKey.ToString("D"),
            confirm: false,
            cancellationToken);
        await _historyStore.AppendTurnAsync(id, "assistant", result.Message, "Internal", cancellationToken);
        return Ok(result);
    }

    [HttpPost("stream")]
    [Produces("text/event-stream")]
    public async Task Stream([FromBody] ChatSendRequest request, CancellationToken cancellationToken)
    {
        var session = await GetSessionAndSetContextAsync(request.SessionId, cancellationToken);
        if (session is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _historyStore.AppendTurnAsync(request.SessionId, "user", request.Content, "User", cancellationToken);
        var turns = await _historyStore.GetTurnsAsync(request.SessionId, cancellationToken);
        var messages = turns.Select(turn => new ChatMessage(
            string.Equals(turn.Role, "user", StringComparison.OrdinalIgnoreCase) ? ChatRole.User : ChatRole.Assistant,
            turn.Content)).ToArray();

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Append("X-Accel-Buffering", "no");

        var responseText = new StringBuilder();
        try
        {
            await foreach (var update in _agent.RunStreamingAsync(messages, cancellationToken: cancellationToken))
            {
                if (string.IsNullOrEmpty(update.Text))
                {
                    continue;
                }

                responseText.Append(update.Text);
                await WriteEventAsync("message", new { delta = update.Text }, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The MAF agent failed while answering chat session {ChatSessionId}.", session.Id);
            await WriteEventAsync("error", new { message = "The support agent is temporarily unavailable. Please try again." }, cancellationToken);
            return;
        }

        if (responseText.Length == 0)
        {
            await WriteEventAsync("error", new { message = "The support agent did not return a response. Please try again." }, cancellationToken);
            return;
        }

        try
        {
            var sourceTag = responseText.ToString().Contains("[External]", StringComparison.OrdinalIgnoreCase)
                ? "External"
                : "Internal";
            var assistantTurn = await _historyStore.AppendTurnAsync(
                request.SessionId,
                "assistant",
                responseText.ToString(),
                sourceTag,
                cancellationToken);
            var pendingDraft = await _draftTools.GetPendingOrderDraftAsync(session.SessionKey, cancellationToken);
            await WriteEventAsync("draft", pendingDraft, cancellationToken);
            await WriteEventAsync("complete", new { done = true, turnId = assistantTurn.Id }, cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Could not persist the MAF response for chat session {ChatSessionId}.", session.Id);
            await WriteEventAsync("error", new { message = "The response could not be saved. Reload the chat before continuing." }, cancellationToken);
        }
    }

    private async Task<ChatSession?> GetSessionAndSetContextAsync(int id, CancellationToken cancellationToken)
    {
        var session = await _historyStore.GetSessionAsync(id, cancellationToken);
        if (session is not null)
        {
            _sessionContext.SetCurrentSession(session);
        }

        return session;
    }

    private async Task WriteEventAsync<T>(string eventName, T payload, CancellationToken cancellationToken)
    {
        var data = JsonSerializer.Serialize(payload, JsonOptions);
        await Response.WriteAsync($"event: {eventName}\ndata: {data}\n\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);
    }

    private static ChatSessionSummaryVm ToSummary(ChatSession session) =>
        new(session.Id, session.Title, session.CreatedAtUtc, session.UpdatedAtUtc);

    private static ChatTurnVm ToViewModel(ChatTurn turn) =>
        new(turn.Id, turn.ChatSessionId, turn.Role, turn.Content, turn.SourceTag, turn.CreatedAtUtc);
}
