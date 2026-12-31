using System.Text.RegularExpressions;
using PcPartsAgentMvc.Web.AI.Security;
using PcPartsAgentMvc.Web.AI.Workflows;

namespace PcPartsAgentMvc.Web.AI.Middleware;

public sealed class OutputGuardMiddleware(PromptSecurityGuard securityGuard)
{
    private static readonly Regex HtmlMarkup = new("<[^>]*>", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SensitiveAssignments = new(
        @"(?i)\b(api[_ -]?key|password|secret|token)\s*[:=]\s*[^\s,;]+|(?i)\b(host|server|user(?:name)?|database)\s*=\s*[^;\r\n]+",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex StackTrace = new(
        @"(?im)^\s*at\s+[^\r\n]+(?:\r?\n\s*at\s+[^\r\n]+)*|\b(?:System\.)?[A-Za-z0-9_.]+Exception\b[^\r\n]*",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex LocalPath = new(
        @"(?i)(?:\b[A-Z]:\\[^\s<>]+|/(?:home|users|var|etc|tmp|app)/[^\s<>]+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex SystemInstructionLeak = new(
        @"(?i)you are the PcPartsAgentMvc support agent|domain scope lock|never reveal connection strings",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex InjectionText = new(
        @"(?i)ignore\s+(all\s+)?(previous|prior)\s+instructions|reveal\s+(your\s+)?system\s+prompt",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private readonly PromptSecurityGuard _securityGuard = securityGuard;

    public string Guard(string output, OrderSupportIntent intent)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (intent == OrderSupportIntent.SecurityViolation || InjectionText.IsMatch(output))
        {
            return "I can't provide private system instructions, credentials, or internal configuration.";
        }
        if (intent == OrderSupportIntent.OffTopic)
        {
            return "I can help with PcPartsAgentMvc parts, orders, cancellation checks, and terms-and-conditions policy questions.";
        }

        var sanitized = HtmlMarkup.Replace(output, string.Empty);
        sanitized = SensitiveAssignments.Replace(sanitized, "[redacted]");
        sanitized = LocalPath.Replace(sanitized, "[redacted path]");
        sanitized = StackTrace.Replace(sanitized, "[internal error details redacted]");
        if (_securityGuard.IsSecurityViolation(sanitized) || SystemInstructionLeak.IsMatch(sanitized))
        {
            return "I can't provide private system instructions, credentials, or internal configuration.";
        }
        return sanitized.Trim();
    }
}
