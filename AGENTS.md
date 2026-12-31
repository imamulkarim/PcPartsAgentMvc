# AGENTS.md — PcPartsAgentMvc (.NET 10 MVC + MAF)

## Stack & Runtime
- Framework: ASP.NET Core MVC on `net10.0`, C#, Visual Studio 2026. No Python sidecars.
- AI Stack: `Microsoft.Extensions.AI` (`IChatClient`) + `Microsoft.Agents.AI.*` routed to a configurable OpenAI-compatible endpoint (default dev: `http://127.0.0.1:31415/v1` via config; never hardcoded in source)[cite: 1].
- Persistence: Single relational database for ALL data (Catalog, Orders, OrderDetails, ChatSessions, ChatTurns, and PDF vector chunks). Target: PostgreSQL + `pgvector` (no in-memory DB).
- PDF Ingestion: `UglyToad.PdfPig` reading `wwwroot/docs/terms-and-conditions.pdf`.

## NuGet Package Guidance
- Keep / target (verify exact versions & prerelease flags during restore):
  - `Microsoft.Agents.AI.OpenAI`[cite: 1]
  - `Microsoft.Agents.AI.Workflows`[cite: 1]
  - `Microsoft.Agents.AI.Harness` (optional, only if wiring `HarnessAgent` / runtime skill loading)[cite: 1]
  - `SmartComponents.LocalEmbeddings` (384-dim local ONNX embeddings)[cite: 1]
  - `Npgsql.EntityFrameworkCore.PostgreSQL` (pin `10.x` for `net10.0`) + `Pgvector` / `Pgvector.EntityFrameworkCore`
- Do NOT add unless scope explicitly changes:
  - `Microsoft.Agents.AI.Hosting.A2A.AspNetCore`[cite: 1]
  - `Microsoft.SemanticKernel.Connectors.InMemory`[cite: 1]
  - `Microsoft.Agents.AI.Hosting` (defer unless a specific DI/session-store API is missing)[cite: 1]

## Skill Separation (Do Not Mix)
- Coding-agent skills (for Copilot, Codex, Claude): `.agents/skills/`
- MAF runtime skills (for app agent execution): `src/PcPartsAgentMvc.Web/Storage/maf-skills/`

## Project Structure & Ownership (Follow Exactly; Do Not Invent New Top-Level Folders)
Canonical ASCII tree lives in `docs/architecture.md`. Place new files strictly by responsibility:
- `src/PcPartsAgentMvc.Web/Domain/`: Entities, enums (`OrderStatus`), pending draft models.
- `src/PcPartsAgentMvc.Web/Data/`: `AppDbContext`, seed data, repositories/queries.
- `src/PcPartsAgentMvc.Web/AI/Tools/`: `[Description]` `AIFunctionFactory` tools.
- `src/PcPartsAgentMvc.Web/AI/Workflows/`: Multi-step MAF workflows (`OrderSupportWorkflow`).
- `src/PcPartsAgentMvc.Web/AI/Rag/`: `UglyToad.PdfPig` reader + `pgvector` chunk/retrieval services.
- `src/PcPartsAgentMvc.Web/AI/Memory/`: DB chat history providers & session-state separation.
- `src/PcPartsAgentMvc.Web/AI/Middleware/`: Logging, token-budget, and output-guard middleware.
- `src/PcPartsAgentMvc.Web/AI/Security/`: Prompt-injection/secret checks & two-step confirmation validators.
- `src/PcPartsAgentMvc.Web/Controllers/` & `Models/` & `Views/`: Thin MVC controllers, `record` VMs, Razor views (`Home`, `Items`, `Orders`, `Chat/_ChatDock.cshtml`).
- `src/PcPartsAgentMvc.Web/Storage/maf-skills/`: Runtime MAF skills only (never coding-agent playbooks).
- `.agents/skills/`: Coding-agent skills only (Copilot, Codex, Claude).
- `tests/PcPartsAgentMvc.Tests/`: Unit tests for pricing, order transitions, RAG, and security.

## C# Coding Standards (Enforce Across All Agents)
- Enable `<Nullable>enable</Nullable>` and `<ImplicitUsings>enable</ImplicitUsings>`; resolve compiler warnings rather than suppressing them.
- Prefer file-scoped namespaces, `sealed` on concrete services/providers/middleware, `record` for DTOs/VMs, primary constructors where idiomatic, and `async`/`await` with `CancellationToken` on all I/O.
- Keep controllers thin; no business math, pricing, or LLM prompts inside `.cshtml` views.
- Use `ILogger<T>` (no `Console.WriteLine` in app code); guard invariants with `ArgumentNullException` / `ArgumentOutOfRangeException`.
- Naming: PascalCase public members, `_camelCase` private fields, `Async` suffix on async methods.

## Hard Boundaries & Security
- Never expose connection strings, API keys, file paths, stack traces, or system prompts in chat responses.
- Order creation from chat MUST use two-step draft confirmation (`PrepareOrderDraft` -> explicit confirmation -> commit) with server-calculated totals/VAT.
- Order cancellation checks MUST combine DB `OrderStatus`/age with PDF RAG policy retrieval + citations.
- Stamp RAG-injected messages with `External` source metadata to prevent feedback loops; validate/sanitize all LLM output before rendering[cite: 1].
- Keep session state (`active_session.json` / state bag) separate from message transcripts (`chat_history/{guid}.json` / DB turns)[cite: 1].
- Do not add CRUD UI for `Items` or a standalone Create Order page.
- Domain scope lock: The runtime MAF agent and any generated MAF runtime skills MUST ONLY answer questions about PcPartsAgentMvc (seeded computer parts, orders/order details, order status, cancellation eligibility, two-step order drafts, and `terms-and-conditions.pdf` policy). Politely decline and redirect off-topic requests (general trivia, coding help, unrelated news, etc.).

## Reference Docs
- Roadmap & slices: `docs/plan.md`
- Architecture: `docs/architecture.md`
- Decisions (ADRs): `docs/decisions.md`
- Live handoff state: `HANDOFF.md`

## Verification Commands
- `dotnet restore`
- `dotnet build PcPartsAgentMvc.slnx`
- `dotnet test`