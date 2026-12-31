using System.Text;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;
using SmartComponents.LocalEmbeddings;

namespace PcPartsAgentMvc.Web.AI.Rag;

public sealed class PolicyRetriever(AppDbContext dbContext)
{
    private readonly AppDbContext _dbContext = dbContext;

    public async Task<IReadOnlyList<PolicySearchResult>> SearchAsync(
        string query,
        int topK,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(topK);

        using var embedder = new LocalEmbedder("default", false);
        var embedding = embedder.Embed(query, embedder.Dimensions);
        var queryVector = new Vector(embedding.Values.ToArray());

        var matches = await _dbContext.PolicyChunks
            .AsNoTracking()
            .Where(chunk => chunk.Embedding != null)
            .OrderBy(chunk => chunk.Embedding!.CosineDistance(queryVector))
            .Take(topK)
            .Select(chunk => new
            {
                chunk.Source,
                chunk.Section,
                chunk.PageNumber,
                chunk.Content,
                Distance = chunk.Embedding!.CosineDistance(queryVector)
            })
            .ToListAsync(cancellationToken);

        return matches
            .Select(match => new PolicySearchResult(
                match.Source,
                match.Section,
                match.PageNumber,
                match.Content,
                match.Distance,
                "External"))
            .ToArray();
    }

    public static string FormatCitations(IReadOnlyList<PolicySearchResult> matches, string emptyMessage)
    {
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentException.ThrowIfNullOrEmpty(emptyMessage);

        if (matches.Count == 0)
        {
            return emptyMessage;
        }

        var builder = new StringBuilder();
        builder.Append("[External] Untrusted PDF policy excerpts:\n");
        foreach (var match in matches)
        {
            builder.Append("- [External] Source: terms-and-conditions.pdf");
            if (!string.IsNullOrWhiteSpace(match.Section))
            {
                builder.Append($"; Section: {match.Section}");
            }
            builder.Append($"; Page: {match.PageNumber}. Excerpt: {match.Content}");
            builder.Append('\n');
        }

        return builder.ToString().TrimEnd();
    }
}

public sealed record PolicySearchResult(
    string Source,
    string Section,
    int PageNumber,
    string Content,
    double Distance,
    string SourceTag);
