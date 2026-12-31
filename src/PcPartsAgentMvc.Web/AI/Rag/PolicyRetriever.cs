using System.Text;
using System.Text.RegularExpressions;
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

        var results = matches
            .Select(match => new PolicySearchResult(
                match.Source,
                match.Section,
                match.PageNumber,
                match.Content,
                match.Distance,
                "External"))
            .ToList();

        if (query.Contains("cancel", StringComparison.OrdinalIgnoreCase))
        {
            var cancellation = results
                .Where(match => match.Section.Contains("Cancellation", StringComparison.OrdinalIgnoreCase) ||
                    match.Content.Contains("cancel", StringComparison.OrdinalIgnoreCase))
                .OrderBy(match => match.Distance)
                .Take(topK)
                .ToList();
            if (cancellation.Count > 0)
            {
                return cancellation;
            }
        }

        return results.ToArray();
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
        foreach (var match in matches)
        {
            var section = FormatSection(match.Section);
            builder.Append($"{CleanExcerpt(match.Content)}\nSource: Terms & Conditions — {section} (Page {match.PageNumber})");
            if (match != matches[^1])
            {
                builder.Append("\n\n");
            }
        }

        return builder.ToString().TrimEnd();
    }

    public static string GetCancellationPolicySummary(IReadOnlyList<PolicySearchResult> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        var cancellationMatch = matches.FirstOrDefault(match =>
            match.Section.Contains("Cancellation", StringComparison.OrdinalIgnoreCase) ||
            match.Content.Contains("cancel", StringComparison.OrdinalIgnoreCase));
        if (cancellationMatch is null)
        {
            return "No matching cancellation policy text was found in the ingested PDF.";
        }

        return CleanExcerpt(cancellationMatch.Content, 360);
    }

    public static string GetCleanCitation(IReadOnlyList<PolicySearchResult> matches)
    {
        ArgumentNullException.ThrowIfNull(matches);
        var cancellationMatch = matches.FirstOrDefault(match =>
            match.Section.Contains("Cancellation", StringComparison.OrdinalIgnoreCase) ||
            match.Content.Contains("cancel", StringComparison.OrdinalIgnoreCase))
            ?? matches.FirstOrDefault();
        if (cancellationMatch is null)
        {
            return "Source: Terms & Conditions — Order Cancellation Policy (page unavailable)";
        }

        return $"Source: Terms & Conditions — {FormatSection(cancellationMatch.Section)} (Page {cancellationMatch.PageNumber})";
    }

    private static string FormatSection(string section)
    {
        if (section.Contains("Cancellation", StringComparison.OrdinalIgnoreCase))
        {
            return "Section 2: Order Cancellation Policy";
        }
        if (section.Contains("Delivery", StringComparison.OrdinalIgnoreCase))
        {
            return "Section 3: Delivery Timelines";
        }
        if (section.Contains("Refund", StringComparison.OrdinalIgnoreCase))
        {
            return "Section 4: Refund & Return Policy";
        }

        var normalized = string.Join(' ', section.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(normalized) ? "Terms and Conditions" : normalized;
    }

    private static string CleanExcerpt(string content, int maximumLength = 320)
    {
        var normalized = PolicyPdfIngestor.NormalizeText(content);
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
        if (normalized.Length <= maximumLength)
        {
            return normalized;
        }

        var cut = normalized.LastIndexOf('.', maximumLength);
        if (cut > maximumLength / 2)
        {
            return normalized[..(cut + 1)].Trim();
        }
        return string.Concat(normalized.AsSpan(0, maximumLength - 3).TrimEnd(), "...");
    }
}

public sealed record PolicySearchResult(
    string Source,
    string Section,
    int PageNumber,
    string Content,
    double Distance,
    string SourceTag);
