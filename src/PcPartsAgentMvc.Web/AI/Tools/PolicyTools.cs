using System.ComponentModel;
using PcPartsAgentMvc.Web.AI.Rag;

namespace PcPartsAgentMvc.Web.AI.Tools;

public sealed class SearchPolicyTool(PolicyRetriever policyRetriever)
{
    private readonly PolicyRetriever _policyRetriever = policyRetriever;

    [Description("Search the ingested terms-and-conditions PDF for cancellation, refund, or delivery policy text. Return only cited External-tagged excerpts and never invent policy facts.")]
    public async Task<string> SearchPolicyAsync(
        [Description("A concise policy question or search phrase.")] string query,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        var matches = await _policyRetriever.SearchAsync(query, 5, cancellationToken);
        return PolicyRetriever.FormatCitations(matches, "[External] No matching terms-and-conditions policy text was found.");
    }
}
