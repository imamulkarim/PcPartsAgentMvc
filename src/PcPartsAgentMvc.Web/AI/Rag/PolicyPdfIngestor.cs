using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using PcPartsAgentMvc.Web.Data;
using PcPartsAgentMvc.Web.Domain;
using SmartComponents.LocalEmbeddings;
using UglyToad.PdfPig;

namespace PcPartsAgentMvc.Web.AI.Rag;

public sealed class PolicyPdfIngestor(AppDbContext dbContext, IWebHostEnvironment environment)
{
    private const int MaximumChunkLength = 1500;
    private const int ChunkOverlap = 180;
    private readonly AppDbContext _dbContext = dbContext;
    private readonly IWebHostEnvironment _environment = environment;

    public async Task<int> IngestAsync(CancellationToken cancellationToken)
    {
        var pdfPath = Path.Combine(_environment.WebRootPath, "docs", "terms-and-conditions.pdf");
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("The terms-and-conditions PDF was not found.", pdfPath);
        }

        var pdfBytes = await File.ReadAllBytesAsync(pdfPath, cancellationToken);
        var pdfHash = Convert.ToHexString(SHA256.HashData(pdfBytes)).ToLowerInvariant();
        if (await _dbContext.PolicyChunks.AnyAsync(chunk => chunk.PdfHash == pdfHash, cancellationToken))
        {
            return 0;
        }

        var chunks = ExtractChunks(pdfBytes, pdfPath);
        using var embedder = new LocalEmbedder("default", false);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        await _dbContext.PolicyChunks.Where(chunk => chunk.Source == "terms-and-conditions.pdf").ExecuteDeleteAsync(cancellationToken);

        var chunkIndex = 0;
        foreach (var chunk in chunks)
        {
            var embedding = embedder.Embed(chunk.Content, embedder.Dimensions);
            var values = embedding.Values.ToArray();
            _dbContext.PolicyChunks.Add(new PolicyChunk
            {
                Source = "terms-and-conditions.pdf",
                Section = chunk.Section,
                PageNumber = chunk.PageNumber,
                ChunkIndex = chunkIndex++,
                PdfHash = pdfHash,
                Content = chunk.Content,
                Embedding = new Vector(values)
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return chunks.Count;
    }

    public static IReadOnlyList<PolicyChunkText> ExtractChunks(byte[] pdfBytes, string source)
    {
        ArgumentNullException.ThrowIfNull(pdfBytes);
        ArgumentException.ThrowIfNullOrEmpty(source);

        var chunks = new List<PolicyChunkText>();
        using var document = PdfDocument.Open(pdfBytes);
        var currentSection = "Terms and Conditions";
        var currentSectionPage = 1;
        var sectionBuffer = new StringBuilder();

        foreach (var page in document.GetPages())
        {
            var pageText = NormalizeText(page.Text);
            if (string.IsNullOrWhiteSpace(pageText))
            {
                continue;
            }

            var sections = SplitByNumberedSections(pageText, page.Number);
            foreach (var section in sections)
            {
                if (section.SectionNumber is not null)
                {
                    if (sectionBuffer.Length > 0)
                    {
                        AddSectionChunks(chunks, currentSection, currentSectionPage, sectionBuffer.ToString());
                        sectionBuffer.Clear();
                    }
                    currentSection = section.Section;
                    currentSectionPage = section.PageNumber;
                }

                sectionBuffer.Append(' ');
                sectionBuffer.Append(section.Content);
            }
        }

        if (sectionBuffer.Length > 0)
        {
            AddSectionChunks(chunks, currentSection, currentSectionPage, sectionBuffer.ToString());
        }

        return chunks;
    }

    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
        normalized = Regex.Replace(normalized, @"-\s*\n\s*", string.Empty);
        normalized = Regex.Replace(normalized, @"[\t ]+", " ");
        normalized = Regex.Replace(normalized, @"([.!?])(\d+)\.([A-Za-z])", "$1 $2. $3");
        normalized = Regex.Replace(normalized, @"([.!?])(\d+)", "$1 $2");
        normalized = Regex.Replace(normalized, @"([a-z])([A-Z])", "$1 $2");
        normalized = normalized.Replace("reservedupon", "reserved upon", StringComparison.OrdinalIgnoreCase);
        normalized = normalized.Replace("checkout.2.", "checkout. 2.", StringComparison.OrdinalIgnoreCase);
        normalized = Regex.Replace(normalized, @"(\d+)\.([A-Z][a-z])", "$1. $2");
        normalized = Regex.Replace(normalized, @"\n[\t ]+", "\n");
        normalized = Regex.Replace(normalized, @"[\t ]+", " ").Trim();
        return normalized;
    }

    public static IReadOnlyList<string> SplitWithOverlap(string text, int maximumLength, int overlap)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumLength);
        ArgumentOutOfRangeException.ThrowIfNegative(overlap);
        if (overlap >= maximumLength)
        {
            throw new ArgumentOutOfRangeException(nameof(overlap), "Overlap must be smaller than the chunk length.");
        }

        var normalized = NormalizeText(text);
        if (normalized.Length == 0)
        {
            return [];
        }
        if (normalized.Length <= maximumLength)
        {
            return [normalized];
        }

        var chunks = new List<string>();
        var start = 0;
        while (start < normalized.Length)
        {
            var length = Math.Min(maximumLength, normalized.Length - start);
            if (start + length < normalized.Length)
            {
                var breakAt = normalized.LastIndexOfAny([' ', '.', '\n'], start + length, length);
                if (breakAt > start)
                {
                    length = breakAt - start + 1;
                }
            }

            var chunk = normalized.Substring(start, length).Trim();
            if (chunk.Length > 0)
            {
                chunks.Add(chunk);
            }

            if (start + length >= normalized.Length)
            {
                break;
            }
            start += Math.Max(1, length - overlap);
        }

        return chunks;
    }

    public static IReadOnlyList<PolicySectionText> SplitByNumberedSections(string text, int pageNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageNumber);

        var normalized = NormalizeText(text);
        var matches = Regex.Matches(normalized, @"(?m)^\s*(\d+)\.\s*([A-Z][^\n]{2,120})\s*$");
        if (matches.Count == 0)
        {
            return [new PolicySectionText(null, "Terms and Conditions", pageNumber, normalized)];
        }

        var sections = new List<PolicySectionText>();
        for (var index = 0; index < matches.Count; index++)
        {
            var match = matches[index];
            var contentStart = match.Index;
            var contentEnd = index + 1 < matches.Count ? matches[index + 1].Index : normalized.Length;
            var content = normalized.Substring(contentStart, contentEnd - contentStart).Trim();
            var heading = normalized.Substring(match.Index, match.Length).Trim();
            sections.Add(new PolicySectionText(
                int.Parse(match.Groups[1].Value),
                heading,
                pageNumber,
                content));
        }

        var firstMatchIndex = matches[0].Index;
        if (firstMatchIndex > 0)
        {
            var preamble = normalized[..firstMatchIndex].Trim();
            if (preamble.Length > 0)
            {
                sections.Insert(0, new PolicySectionText(null, "Terms and Conditions", pageNumber, preamble));
            }
        }

        return sections;
    }

    private static void AddSectionChunks(List<PolicyChunkText> chunks, string section, int pageNumber, string content)
    {
        var normalized = NormalizeText(content);
        if (normalized.Length == 0)
        {
            return;
        }

        foreach (var text in SplitWithOverlap(normalized, MaximumChunkLength, ChunkOverlap))
        {
            chunks.Add(new PolicyChunkText(section, pageNumber, text));
        }
    }
}

public sealed record PolicyChunkText(string Section, int PageNumber, string Content);
public sealed record PolicySectionText(int? SectionNumber, string Section, int PageNumber, string Content);
