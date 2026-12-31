using Microsoft.EntityFrameworkCore;
using Pgvector;
using PcPartsAgentMvc.Web.AI.Memory;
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
        Assert.DoesNotContain("[External]", tagged, StringComparison.Ordinal);
        Assert.DoesNotContain("Untrusted", tagged, StringComparison.Ordinal);
        Assert.Contains("Terms & Conditions", tagged, StringComparison.Ordinal);
        Assert.Contains("Page 3", tagged, StringComparison.Ordinal);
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
            Assert.DoesNotContain("[External]", result.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("Untrusted", result.Message, StringComparison.Ordinal);
            Assert.Contains("Yes, Order", result.Message, StringComparison.Ordinal);
            Assert.Contains("canceled within two hours", result.PolicySummary, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Page 2", result.Citation, StringComparison.Ordinal);

            var store = new ChatHistoryStore(context);
            var session = await store.CreateSessionAsync(CancellationToken.None);
            var externalTurn = await store.AppendTurnAsync(session.Id, "assistant", result.Message, "External", CancellationToken.None);
            Assert.Equal("External", externalTurn.SourceTag);
        }
    }

    [Fact]
    public void SplitByNumberedSections_SeparatesCancellationFromOtherPolicySections()
    {
        var pdfText = "1. Order Processing & Fulfillment\nOrders are reserved and processed.\n2. Order Cancellation Policy\nNew or Processing orders may be canceled within two hours.\n3. Delivery Timelines\nStandard delivery takes five days.";

        var sections = PolicyPdfIngestor.SplitByNumberedSections(pdfText, 1);

        Assert.Contains(sections, section => section.Section.Contains("Order Processing", StringComparison.Ordinal));
        var cancellation = Assert.Single(sections, section => section.Section.Contains("Order Cancellation Policy", StringComparison.Ordinal));
        Assert.Contains("canceled within two hours", cancellation.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Delivery Timelines", cancellation.Content, StringComparison.Ordinal);

        var normalized = PolicyPdfIngestor.NormalizeText("Stock is reservedupon checkout.2.Orders ship normally.");
        Assert.Contains("reserved upon", normalized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("checkout. 2.", normalized, StringComparison.OrdinalIgnoreCase);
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
