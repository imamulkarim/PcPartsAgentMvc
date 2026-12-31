using System.Security.Cryptography;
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
        foreach (var page in document.GetPages())
        {
            var pageText = NormalizeText(page.Text);
            if (string.IsNullOrWhiteSpace(pageText))
            {
                continue;
            }

            var section = FindSection(pageText);
            var splitText = SplitWithOverlap(pageText, MaximumChunkLength, ChunkOverlap);
            foreach (var text in splitText)
            {
                chunks.Add(new PolicyChunkText(section, page.Number, text));
            }
        }

        return chunks;
    }

    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return Regex.Replace(text.Replace("\r\n", "\n"), @"[\t ]+", " ").Trim();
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

    private static string FindSection(string pageText)
    {
        var lines = pageText.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines.Take(8))
        {
            if (line.Length <= 100 && (char.IsDigit(line[0]) || line.Contains("Cancellation", StringComparison.OrdinalIgnoreCase) || line.Contains("Refund", StringComparison.OrdinalIgnoreCase) || line.Contains("Delivery", StringComparison.OrdinalIgnoreCase)))
            {
                return line;
            }
        }

        return "Terms and Conditions";
    }
}

public sealed record PolicyChunkText(string Section, int PageNumber, string Content);
