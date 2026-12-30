# Implementation Plan — PcPartsAgentMvc

## Slice 1: Solution, Database Schema & MVC Pages
- [ ] Scaffold `net10.0` MVC + test project, EF Core DB context (PostgreSQL + `pgvector`), seeded `ComputerPart` (read-only) & sample `Order`/`OrderDetail` records per `docs/architecture.md`.
- [ ] Build `Items` (read-only), `Orders` (details + status dropdown), and `Home` (summary + PDF link opening in new tab).
- [ ] Acceptance: `dotnet build` and `dotnet test` pass; all 3 pages render from DB.

## Slice 2: Chat Shell & DB-Backed Session History
- [ ] Persist `ChatSession` and `ChatTurn` in DB (separate from session state bag); add left history sidebar, new session button, and streaming endpoint.
- [ ] Acceptance: Reloading or switching sessions restores transcripts from DB.

## Slice 3: MAF Agent, Tools, Cancellation Check & Two-Step Order Draft
- [ ] Register `IChatClient` + C# tools (`GetOrderStatus`, `CheckOrderCancellationEligibility`, `PrepareOrderDraft`, `ConfirmCreateOrder`).
- [ ] Enforce server-side totals/VAT and explicit confirmation UI before creating an order.
- [ ] Acceptance: Agent answers order status, checks cancellation eligibility, and requires confirmation to create orders.

## Slice 4: PDF RAG (`UglyToad.PdfPig` + `pgvector`) & Runtime Skills
- [ ] Parse `wwwroot/docs/terms-and-conditions.pdf` with `UglyToad.PdfPig`, store embeddings in `pgvector`, and isolate MAF runtime skills under `Storage/maf-skills/`.
- [ ] Stamp RAG context with `External` source metadata and return section/chunk citations.
- [ ] Acceptance: Cancellation, refund, and delivery questions return grounded, cited answers.

## Slice 5: Multi-Step Workflow, Middleware & Security Hardening
- [ ] Implement `OrderSupportWorkflow` (classify -> policy/order/draft branch -> guard).
- [ ] Add `TokenBudgetMiddleware` (check & UI readout), `AgentLoggingMiddleware`, and `OutputGuardMiddleware`.
- [ ] Verify secret/config refusal, output sanitization, and two-step order security with unit tests.
- [ ] Acceptance: Security and pricing tests pass; oversized prompts surface token limits cleanly.

## Slice 6: Polish & CV Verification
- [ ] Finalize `docs/architecture.md` and `docs/decisions.md`, verify zero secrets in Git, run full build/test pass.