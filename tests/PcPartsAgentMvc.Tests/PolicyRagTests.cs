using Microsoft.EntityFrameworkCore;
using Pgvector;
using PcPartsAgentMvc.Web.AI.Rag;
using PcPartsAgentMvc.Web.Domain;

namespace PcPartsAgentMvc.Tests;

[Collection("PostgreSQL chat history")]
public sealed class PolicyRagTests
{
    [Fact]
    public void ChunkingAndExternalTagging_AreSectionAwareAndCitable()
    {
        var text = string.Join(" ", Enumerable.Repeat("Cancellation policy text", 120));

        var chunks = PolicyPdfIngestor.SplitWithOverlap(text, 240, 40);
        var tagged = PolicyRetriever.FormatCitations(
            [new PolicySearchResult("terms-and-conditions.pdf", "Cancellation", 3, chunks[0], 0.12d, "External")],
            "No match");

        Assert.NotEmpty(chunks);
        Assert.True(chunks.All(chunk => chunk.Length <= 240));
        Assert.Contains("[External]", tagged, StringComparison.Ordinal);
        Assert.Contains("Section: Cancellation", tagged, StringComparison.Ordinal);
        Assert.Contains("Page: 3", tagged, StringComparison.Ordinal);
    }

    [Fact]
    public void CitationFormatting_ReturnsExplicitEmptyMatchMessage()
    {
        var formatted = PolicyRetriever.FormatCitations([], "No matching policy text was found.");

        Assert.Equal("No matching policy text was found.", formatted);
    }

    [PostgreSqlFact]
    public async Task CancellationCheck_AttachesCitedExternalPolicyText()
    {
        var (context, transaction) = await PostgreSqlTestDatabase.OpenScopeAsync();
        await using (context)
        await using (transaction)
        {
            context.PolicyChunks.Add(new PolicyChunk
            {
                Source = "terms-and-conditions.pdf",
                Section = "Cancellation",
                PageNumber = 2,
                ChunkIndex = 0,
                PdfHash = $"test-{Guid.NewGuid():N}",
                Content = "New or Processing orders may be canceled within two hours.",
                Embedding = new Vector(Enumerable.Repeat(0.01f, 384).ToArray())
            });
            await context.SaveChangesAsync();

            var order = new Order
            {
                OrderNo = $"ORD-RAG-{Guid.NewGuid():N}",
                OrderDateUtc = DateTimeOffset.UtcNow.AddMinutes(-30),
                CustomerName = "Policy Test",
                CustomerEmail = "policy@example.com",
                Status = OrderStatus.New,
                TotalAmount = 100m,
                DiscountAmount = 0m,
                VatAmount = 12m,
                NetAmount = 112m
            };
            context.Orders.Add(order);
            await context.SaveChangesAsync();

            var retriever = new PolicyRetriever(context);
            var tools = new PcPartsAgentMvc.Web.AI.Tools.OrderLookupTools(context, retriever);
            var result = await tools.CheckOrderCancellationEligibilityAsync(order.OrderNo, CancellationToken.None);

            Assert.True(result.Eligible);
            Assert.Equal(OrderStatus.New.ToString(), result.Status);
            Assert.Contains("[External]", result.PolicyNote, StringComparison.Ordinal);
            Assert.Contains("Cancellation", result.PolicyNote, StringComparison.Ordinal);
            Assert.Contains("Page: 2", result.PolicyNote, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RuntimeSkills_AreSeparatedInStorageFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var webRoot = Path.Combine(directory.FullName, "src", "PcPartsAgentMvc.Web");
        Assert.True(File.Exists(Path.Combine(webRoot, "Storage", "maf-skills", "scope-guard", "SKILL.md")));
        Assert.True(File.Exists(Path.Combine(webRoot, "Storage", "maf-skills", "policy-rag", "SKILL.md")));
        Assert.False(Directory.Exists(Path.Combine(directory.FullName, ".agents", "skills", "policy-rag")));
    }
}
