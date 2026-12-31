using Prometheus;
using PcPartsAgentMvc.Web.AI.Workflows;

namespace PcPartsAgentMvc.Web.AI.Middleware;

public static class PrometheusAiMetrics
{
    private static readonly Counter WorkflowBranches = Metrics.CreateCounter(
        "pcparts_ai_workflow_branches_total",
        "Completed PcPartsAgentMvc workflow requests by bounded intent branch.",
        "intent");
    private static readonly Counter ToolCalls = Metrics.CreateCounter(
        "pcparts_ai_tool_calls_total",
        "Completed workflow tool dispatches by bounded tool name.",
        "tool");
    private static readonly Counter TokenBudgetRejections = Metrics.CreateCounter(
        "pcparts_ai_token_budget_rejections_total",
        "Requests rejected by a prompt, output, or session token budget.");
    private static readonly Histogram WorkflowDuration = Metrics.CreateHistogram(
        "pcparts_ai_workflow_duration_seconds",
        "Duration of completed PcPartsAgentMvc workflow requests by intent.",
        "intent");

    public static void Initialize()
    {
        TokenBudgetRejections.Inc(0);
        foreach (var intent in Enum.GetValues<OrderSupportIntent>())
        {
            var intentLabel = intent.ToString();
            WorkflowBranches.WithLabels(intentLabel).Inc(0);
            WorkflowDuration.WithLabels(intentLabel);
        }

        foreach (var toolName in new[] { "GetOrderStatus", "CheckOrderCancellationEligibility", "MAF order-draft tools", "SearchPolicy" })
        {
            ToolCalls.WithLabels(toolName).Inc(0);
        }
    }

    public static void RecordWorkflow(OrderSupportIntent intent, string toolName, TimeSpan duration)
    {
        var intentLabel = intent.ToString();
        WorkflowBranches.WithLabels(intentLabel).Inc();
        WorkflowDuration.WithLabels(intentLabel).Observe(duration.TotalSeconds);
        if (!string.Equals(toolName, "none", StringComparison.Ordinal))
        {
            ToolCalls.WithLabels(toolName).Inc();
        }
    }

    public static void RecordTokenBudgetRejection() => TokenBudgetRejections.Inc();
}
