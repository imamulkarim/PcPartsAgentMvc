using System.Collections.Concurrent;

namespace PcPartsAgentMvc.Web.AI.Middleware;

public sealed class TokenBudgetMiddleware(IConfiguration configuration)
{
    private readonly ConcurrentDictionary<Guid, int> _sessionUsage = new();
    private readonly int _maxPromptTokens = Math.Max(1, configuration.GetValue("Ai:MaxPromptTokens", 4000));
    private readonly int _maxSessionTokens = Math.Max(1, configuration.GetValue("Ai:MaxSessionTokens", 20000));

    public TokenBudgetDecision TryBegin(Guid sessionKey, string prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        var promptTokens = EstimateTokens(prompt);
        var current = _sessionUsage.GetOrAdd(sessionKey, 0);
        if (promptTokens > _maxPromptTokens || current + promptTokens > _maxSessionTokens)
        {
            PrometheusAiMetrics.RecordTokenBudgetRejection();
            return new(false,
                promptTokens > _maxPromptTokens
                    ? $"This message exceeds the {_maxPromptTokens}-token prompt limit. Please shorten it and try again."
                    : $"This chat has reached its {_maxSessionTokens}-token session limit. Start a new chat to continue.",
                new(current, _maxSessionTokens, promptTokens, 0));
        }

        while (true)
        {
            current = _sessionUsage.GetOrAdd(sessionKey, 0);
            if (current + promptTokens > _maxSessionTokens)
            {
                PrometheusAiMetrics.RecordTokenBudgetRejection();
                return new(false,
                    $"This chat has reached its {_maxSessionTokens}-token session limit. Start a new chat to continue.",
                    new(current, _maxSessionTokens, promptTokens, 0));
            }
            if (_sessionUsage.TryUpdate(sessionKey, current + promptTokens, current))
            {
                return new(true, string.Empty, new(current + promptTokens, _maxSessionTokens, promptTokens, 0));
            }
        }
    }

    public TokenUsageMetadata AddOutput(Guid sessionKey, string output, int promptTokens)
    {
        ArgumentNullException.ThrowIfNull(output);
        var outputTokens = EstimateTokens(output);
        while (true)
        {
            var current = _sessionUsage.GetOrAdd(sessionKey, 0);
            if (current + outputTokens > _maxSessionTokens)
            {
                return new(current, _maxSessionTokens, promptTokens, 0);
            }
            if (_sessionUsage.TryUpdate(sessionKey, current + outputTokens, current))
            {
                return new(current + outputTokens, _maxSessionTokens, promptTokens, outputTokens);
            }
        }
    }

    public bool FitsOutput(Guid sessionKey, string output)
    {
        var fits = _sessionUsage.GetOrAdd(sessionKey, 0) + EstimateTokens(output) <= _maxSessionTokens;
        if (!fits)
        {
            PrometheusAiMetrics.RecordTokenBudgetRejection();
        }
        return fits;
    }

    public TokenUsageMetadata GetCurrentUsage(Guid sessionKey) =>
        new(_sessionUsage.GetOrAdd(sessionKey, 0), _maxSessionTokens, 0, 0);

    public static int EstimateTokens(string text) => Math.Max(1, (text.Length + 3) / 4);
}

public sealed record TokenUsageMetadata(int UsedTokens, int MaxTokens, int PromptTokens, int OutputTokens);
public sealed record TokenBudgetDecision(bool Allowed, string Message, TokenUsageMetadata Usage);
