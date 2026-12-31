using System.ComponentModel;
using PcPartsAgentMvc.Web.AI.Memory;

namespace PcPartsAgentMvc.Web.AI.Tools;

public sealed class OrderDraftFunctionBinding(OrderDraftTools draftTools, ChatSessionContext sessionContext)
{
    private readonly OrderDraftTools _draftTools = draftTools;
    private readonly ChatSessionContext _sessionContext = sessionContext;

    [Description("Act on the pending order draft for the current chat only. Use true only after the user explicitly confirms the displayed server-computed total; use false when the user declines or cancels.")]
    public Task<OrderDraftToolResult> ConfirmCreateOrderAsync(
        [Description("True only after explicit user approval; false cancels without creating an order.")] bool confirm,
        CancellationToken cancellationToken) =>
        _draftTools.ConfirmCreateOrderAsync(
            _sessionContext.RequireSessionKey().ToString("D"),
            confirm,
            cancellationToken);
}
