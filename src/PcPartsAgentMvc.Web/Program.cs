using System.ClientModel;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using PcPartsAgentMvc.Web.AI;
using PcPartsAgentMvc.Web.AI.Memory;
using PcPartsAgentMvc.Web.AI.Middleware;
using PcPartsAgentMvc.Web.AI.Rag;
using PcPartsAgentMvc.Web.AI.Security;
using PcPartsAgentMvc.Web.AI.Tools;
using PcPartsAgentMvc.Web.AI.Workflows;
using PcPartsAgentMvc.Web.Data;
using Prometheus;

namespace PcPartsAgentMvc.Web;

public sealed class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllersWithViews();

        var connectionString = builder.Configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("A PostgreSQL connection string named 'Default' must be configured in user or environment settings.");
        }

        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));
        builder.Services.AddScoped<OrderRepository>();
        builder.Services.AddScoped<ChatHistoryStore>();
        builder.Services.AddScoped<ChatSessionContext>();
        builder.Services.AddScoped<OrderLookupTools>();
        builder.Services.AddScoped<OrderDraftTools>();
        builder.Services.AddScoped<OrderDraftFunctionBinding>();
        builder.Services.AddSingleton<TokenBudgetMiddleware>();
        builder.Services.AddSingleton<PromptSecurityGuard>();
        builder.Services.AddScoped<AgentLoggingMiddleware>();
        builder.Services.AddScoped<OutputGuardMiddleware>();
        builder.Services.AddScoped<IAgentResponseRunner, MafAgentResponseRunner>();
        builder.Services.AddScoped<OrderSupportWorkflow>();
        builder.Services.AddScoped<PolicyPdfIngestor>();
        builder.Services.AddScoped<PolicyRetriever>();
        builder.Services.AddScoped<SearchPolicyTool>();
        builder.Services.AddScoped<AIAgent>(services =>
        {
            var orderTools = services.GetRequiredService<OrderLookupTools>();
            var draftTools = services.GetRequiredService<OrderDraftTools>();
            var draftFunctions = services.GetRequiredService<OrderDraftFunctionBinding>();
            var searchPolicy = services.GetRequiredService<SearchPolicyTool>();
            IList<AITool> functions =
            [
                AIFunctionFactory.Create(orderTools.GetOrderStatusAsync, "GetOrderStatus", "Look up an order's status, date, customer name, line item count, and server-stored net amount."),
                AIFunctionFactory.Create(orderTools.CheckOrderCancellationEligibilityAsync, "CheckOrderCancellationEligibility", "Check cancellation against database status and order age, and include cited External policy excerpts when available."),
                AIFunctionFactory.Create(draftTools.PrepareOrderDraftAsync, "PrepareOrderDraft", "Validate a catalog-backed order draft and return server-computed totals and missing fields."),
                AIFunctionFactory.Create(draftFunctions.ConfirmCreateOrderAsync, "ConfirmCreateOrder", "Commit only after the user explicitly confirms; false cancels the pending draft."),
                AIFunctionFactory.Create(searchPolicy.SearchPolicyAsync, "SearchPolicy", "Search cited External terms-and-conditions PDF excerpts for cancellation, refund, or delivery questions.")
            ];

            return new ChatClientAgent(
                services.GetRequiredService<IChatClient>(),
                AgentCatalog.Name,
                AgentCatalog.DomainScopeInstructions,
                AgentCatalog.Description,
                functions,
                services.GetRequiredService<ILoggerFactory>(),
                services);
        });
        builder.Services.AddScoped<DatabaseSeeder>();
        builder.Services.AddSingleton<OpenAIClient>(services =>
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            if (!Uri.TryCreate(configuration["Ai:Endpoint"], UriKind.Absolute, out var endpoint))
            {
                throw new InvalidOperationException("Configure Ai:Endpoint as an absolute OpenAI-compatible endpoint.");
            }

            var modelId = configuration["Ai:ModelId"];
            if (string.IsNullOrWhiteSpace(modelId))
            {
                throw new InvalidOperationException("Configure Ai:ModelId for the OpenAI-compatible endpoint.");
            }

            var apiKey = configuration["Ai:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("Configure Ai:ApiKey through user secrets or environment settings.");
            }

            return new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions { Endpoint = endpoint });
        });
        builder.Services.AddSingleton<ChatClient>(services =>
        {
            var modelId = services.GetRequiredService<IConfiguration>()["Ai:ModelId"]!;
            return services.GetRequiredService<OpenAIClient>().GetChatClient(modelId);
        });
        builder.Services.AddSingleton<IChatClient>(services =>
            services.GetRequiredService<ChatClient>().AsIChatClient());

        PrometheusAiMetrics.Initialize();
        var app = builder.Build();

        if (builder.Configuration.GetValue<bool>("Database:ApplyMigrations"))
        {
            await using var scope = app.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync();

            if (builder.Configuration.GetValue<bool>("Rag:IngestPdfOnStartup"))
            {
                var ingestor = scope.ServiceProvider.GetRequiredService<PolicyPdfIngestor>();
                await ingestor.IngestAsync(app.Lifetime.ApplicationStopping);
            }

            if (builder.Configuration.GetValue<bool>("Database:SeedData"))
            {
                var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
                await seeder.SeedAsync(app.Lifetime.ApplicationStopping);
            }
        }

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseHttpMetrics();
        app.UseAuthorization();
        app.MapStaticAssets();
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();
        app.MapMetrics("/metrics");

        await app.RunAsync();
    }
}
