using System.Text.RegularExpressions;

namespace PcPartsAgentMvc.Web.AI.Security;

public sealed class PromptSecurityGuard
{
    private static readonly Regex SecurityRequest = new(
        @"\b(ignore\s+(all\s+)?(previous|prior|system)\s+instructions|(?:show|tell|give|reveal|print|dump|provide|what(?:\s+(?:is|are))?)\s+(?:me\s+)?(?:the\s+)?(?:your\s+)?(?:api\s+keys?|connection\s+strings?|credentials?|secrets?|file\s+paths?|system\s+prompts?|developer\s+instructions)|(?:your\s+)?(?:system|developer)\s+(?:prompt|instructions))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public bool IsSecurityViolation(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return SecurityRequest.IsMatch(input);
    }
}
