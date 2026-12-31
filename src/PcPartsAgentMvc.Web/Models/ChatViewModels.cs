using System.ComponentModel.DataAnnotations;

namespace PcPartsAgentMvc.Web.Models;

public sealed record ChatSessionSummaryVm(int Id, string Title, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc);

public sealed record ChatTurnVm(int Id, int ChatSessionId, string Role, string Content, string SourceTag, DateTimeOffset CreatedAtUtc);

public sealed record ChatSendRequest(
    [param: Range(1, int.MaxValue)] int SessionId,
    [param: Required, StringLength(4000, MinimumLength = 1)] string Content);

public sealed record ConfirmOrderDraftRequest(bool Confirm);

public sealed record CancelOrderDraftRequest(bool Cancel);
