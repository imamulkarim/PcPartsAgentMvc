using PcPartsAgentMvc.Web.AI.Workflows;

namespace PcPartsAgentMvc.Web.AI.Middleware;

public sealed class AgentLoggingMiddleware(ILogger<AgentLoggingMiddleware> logger)
{
    private readonly ILogger<AgentLoggingMiddleware> _logger = logger;

    public void LogCompleted(OrderSupportIntent intent, string toolName, TimeSpan duration, int tokenCount)
    {
        _logger.LogInformation(
            "Chat workflow completed. Branch={WorkflowBranch} Tool={ToolName} DurationMs={DurationMs} TokenCount={TokenCount}",
            intent.ToString(),
            toolName,
            (long)duration.TotalMilliseconds,
            tokenCount);
    }
}
