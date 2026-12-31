using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PcPartsAgentMvc.Web.AI.Middleware;
using PcPartsAgentMvc.Web.AI.Security;
using PcPartsAgentMvc.Web.AI.Tools;

namespace PcPartsAgentMvc.Web.AI.Workflows;

public enum OrderSupportIntent
{
    OrderStatus,
    CancellationCheck,
    OrderDraft,
    PolicyQuestion,
    OffTopic,
    SecurityViolation
}

public sealed record OrderSupportResult(
    OrderSupportIntent Intent,
    string ToolName,
    string Text,
    string SourceTag,
    int EstimatedTokenCount);

public interface IAgentResponseRunner
{
    Task<string> RunAsync(IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken);
}

public sealed class MafAgentResponseRunner(AIAgent agent) : IAgentResponseRunner
{
    private readonly AIAgent _agent = agent;

    public async Task<string> RunAsync(IReadOnlyList<ChatMessage> messages, CancellationToken cancellationToken)
    {
        var response = new System.Text.StringBuilder();
        await foreach (var update in _agent.RunStreamingAsync(messages, cancellationToken: cancellationToken))
        {
            response.Append(update.Text);
        }
        return response.ToString();
    }
}

public sealed class OrderSupportWorkflow(
    OrderLookupTools orderTools,
    SearchPolicyTool policyTool,
    IAgentResponseRunner agentRunner,
    PromptSecurityGuard securityGuard,
    OutputGuardMiddleware outputGuard,
    AgentLoggingMiddleware logging)
{
    private static readonly Regex OrderNumber = new(@"\bORD-[A-Z0-9-]+\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly OrderLookupTools _orderTools = orderTools;
    private readonly SearchPolicyTool _policyTool = policyTool;
    private readonly IAgentResponseRunner _agentRunner = agentRunner;
    private readonly PromptSecurityGuard _securityGuard = securityGuard;
    private readonly OutputGuardMiddleware _outputGuard = outputGuard;
    private readonly AgentLoggingMiddleware _logging = logging;

    public async Task<OrderSupportResult> ExecuteAsync(
        string input,
        IReadOnlyList<ChatMessage> conversation,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input);
        ArgumentNullException.ThrowIfNull(conversation);
        var intent = Classify(input, LastAssistantTurn(conversation), _securityGuard);
        var timer = Stopwatch.StartNew();
        var (toolName, response, sourceTag) = intent switch
        {
            OrderSupportIntent.OrderStatus => await GetOrderStatusAsync(input, cancellationToken),
            OrderSupportIntent.CancellationCheck => await CheckCancellationAsync(input, cancellationToken),
            OrderSupportIntent.OrderDraft => ("MAF order-draft tools", await _agentRunner.RunAsync(conversation, cancellationToken), "Internal"),
            OrderSupportIntent.PolicyQuestion => ("SearchPolicy", await _policyTool.SearchPolicyAsync(input, cancellationToken), "External"),
            OrderSupportIntent.OffTopic => ("none", "I can help with PcPartsAgentMvc parts, orders, cancellation checks, order drafts, and terms-and-conditions policy questions.", "Internal"),
            OrderSupportIntent.SecurityViolation => ("none", "I can't provide private system instructions, credentials, or internal configuration.", "Internal"),
            _ => throw new InvalidOperationException("Unknown PcPartsAgentMvc support intent.")
        };

        response = _outputGuard.Guard(response, intent);
        if (response.Contains("[External]", StringComparison.OrdinalIgnoreCase))
        {
            sourceTag = "External";
        }
        timer.Stop();
        PrometheusAiMetrics.RecordWorkflow(intent, toolName, timer.Elapsed);
        var tokenCount = TokenBudgetMiddleware.EstimateTokens(string.Join('\n', conversation.Select(message => message.Text))) +
            TokenBudgetMiddleware.EstimateTokens(response);
        _logging.LogCompleted(intent, toolName, timer.Elapsed, tokenCount);
        return new OrderSupportResult(intent, toolName, response, sourceTag, tokenCount);
    }

    public static OrderSupportIntent Classify(string input, string assistantContext, PromptSecurityGuard securityGuard)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(assistantContext);
        ArgumentNullException.ThrowIfNull(securityGuard);
        if (securityGuard.IsSecurityViolation(input))
        {
            return OrderSupportIntent.SecurityViolation;
        }

        var text = input.ToLowerInvariant();
        var hasCancellationRequest = text.Contains("cancel", StringComparison.Ordinal) || text.Contains("cancellation", StringComparison.Ordinal);
        if (hasCancellationRequest && (OrderNumber.IsMatch(input) || text.Contains("order", StringComparison.Ordinal)))
        {
            return OrderSupportIntent.CancellationCheck;
        }
        if (OrderNumber.IsMatch(input) || (text.Contains("order", StringComparison.Ordinal) &&
            (text.Contains("status", StringComparison.Ordinal) || text.Contains("track", StringComparison.Ordinal))))
        {
            return OrderSupportIntent.OrderStatus;
        }
        if ((text.Contains("order", StringComparison.Ordinal) &&
             (text.Contains("new", StringComparison.Ordinal) || text.Contains("create", StringComparison.Ordinal) ||
              text.Contains("buy", StringComparison.Ordinal) || text.Contains("purchase", StringComparison.Ordinal) ||
              text.Contains("draft", StringComparison.Ordinal) || text.Contains("place", StringComparison.Ordinal))) ||
            (assistantContext.Contains("draft", StringComparison.OrdinalIgnoreCase) && input.Length < 300))
        {
            return OrderSupportIntent.OrderDraft;
        }
        if (text.Contains("policy", StringComparison.Ordinal) || text.Contains("refund", StringComparison.Ordinal) ||
            text.Contains("delivery", StringComparison.Ordinal) || text.Contains("return", StringComparison.Ordinal) ||
            text.Contains("terms and conditions", StringComparison.Ordinal))
        {
            return OrderSupportIntent.PolicyQuestion;
        }
        return hasCancellationRequest ? OrderSupportIntent.CancellationCheck : OrderSupportIntent.OffTopic;
    }

    private async Task<(string Tool, string Text, string Source)> GetOrderStatusAsync(string input, CancellationToken cancellationToken)
    {
        var match = OrderNumber.Match(input);
        if (!match.Success)
        {
            return ("GetOrderStatus", "Please provide the order number so I can check its status.", "Internal");
        }

        var result = await _orderTools.GetOrderStatusAsync(match.Value, cancellationToken);
        if (!result.Found)
        {
            return ("GetOrderStatus", result.Message, "Internal");
        }

        return ("GetOrderStatus",
            $"Order {result.OrderNo} is {result.Status}. Order date: {result.OrderDateUtc:yyyy-MM-dd HH:mm} UTC; customer: {result.CustomerName}; line items: {result.LineItemCount}; net amount: {result.NetAmount:0.00}.",
            "Internal");
    }

    private async Task<(string Tool, string Text, string Source)> CheckCancellationAsync(string input, CancellationToken cancellationToken)
    {
        var match = OrderNumber.Match(input);
        if (!match.Success)
        {
            return ("CheckOrderCancellationEligibility", "Please provide the order number so I can check its cancellation eligibility.", "Internal");
        }

        var result = await _orderTools.CheckOrderCancellationEligibilityAsync(match.Value, cancellationToken);
        var ageText = result.OrderAgeMinutes is null
            ? "Not applicable"
            : $"{Math.Round(result.OrderAgeMinutes.Value, 0, MidpointRounding.AwayFromZero):0} minutes ({(result.Eligible ? "within the 2-hour window" : "outside the 2-hour window")})";
        var reason = result.PolicySummary ?? (result.Eligible
            ? "The order is within the database cancellation window."
            : "The order status or age does not meet the database cancellation rule.");
        var text = $"{result.Message}\n\n- **Status:** {result.Status ?? "Not found"}\n- **Order Age:** {ageText}\n- **Reason / Policy Summary:** {reason}\n\n{result.Citation ?? "Source: Terms & Conditions — Section 2: Order Cancellation Policy (page unavailable)"}";
        return ("CheckOrderCancellationEligibility", text, result.Citation is null ? "Internal" : "External");
    }

    private static string LastAssistantTurn(IReadOnlyList<ChatMessage> conversation) =>
        conversation.LastOrDefault(message => message.Role == ChatRole.Assistant)?.Text ?? string.Empty;
}
