# Architecture & Domain Specification — PcPartsAgentMvc

## Folder Tree
PcPartsAgentMvc/
├── AGENTS.md
├── HANDOFF.md
├── CLAUDE.md
├── .github/copilot-instructions.md
├── docs/
│   ├── plan.md
│   ├── architecture.md
│   └── decisions.md
├── .agents/skills/
├── PcPartsAgentMvc.slnx
├── src/PcPartsAgentMvc.Web/
│   ├── Program.cs
│   ├── appsettings.json
│   ├── appsettings.Development.json
│   ├── Domain/
│   ├── Data/
│   ├── AI/{Tools,Workflows,Rag,Memory,Middleware,Security}/
│   ├── Controllers/
│   ├── Models/
│   ├── Views/{Shared,Home,Items,Orders,Chat}/
│   ├── Storage/maf-skills/
│   └── wwwroot/docs/terms-and-conditions.pdf
└── tests/PcPartsAgentMvc.Tests/

## AI & Middleware Pipeline
- UI: ASP.NET Core MVC (`net10.0`) — Home (status summary + PDF link in new tab), Items (read-only), Orders (details + status dropdown), bottom Chat dock (`Views/Chat/_ChatDock.cshtml`) with left session history and 4 prompt-suggestion buttons that pre-fill the input box.
- AI Pipeline: `IChatClient` (FreeLLMAPI config) -> MAF `AIAgent` + `OrderSupportWorkflow` -> C# tools (`GetOrderStatus`, `CheckOrderCancellationEligibility`, `PrepareOrderDraft`, `ConfirmCreateOrder`).
- Middleware Order: `AgentLoggingMiddleware` -> `TokenBudgetMiddleware` -> `OutputGuardMiddleware`.
- RAG: `UglyToad.PdfPig` chunks `wwwroot/docs/terms-and-conditions.pdf` -> `SmartComponents.LocalEmbeddings` -> PostgreSQL `pgvector` -> stamped `External` with citations.

## Canonical Domain Entities (All Agents Must Match)
- `OrderStatus` (enum): `New = 0`, `Processing = 1`, `Delivering = 2`, `Complete = 3`.
- `ComputerPart` (flat catalog table; no group/subgroup/supplier FKs):
  - `int Id` (PK), `string Sku` (unique, e.g., `CPU-R7-9800X3D`), `string Name`, `decimal UnitPrice` (`numeric(18,2)`), `int StockQty`, `bool IsActive`.
- `Order` (header):
  - `int Id` (PK), `string OrderNo` (unique, e.g., `ORD-2026-0001`), `DateTimeOffset OrderDateUtc`, `string CustomerName`, `string CustomerEmail`, `OrderStatus Status`, `decimal TotalAmount` (`numeric(18,2)`), `decimal DiscountAmount` (`numeric(18,2)`), `decimal VatAmount` (`numeric(18,2)`), `decimal NetAmount` (`numeric(18,2)`), `ICollection<OrderDetail> Details`.
- `OrderDetail` (line items):
  - `int Id` (PK), `int OrderId` (FK -> `Order`), `int ComputerPartId` (FK -> `ComputerPart`), `string ItemNameSnapshot`, `string SkuSnapshot`, `int Quantity`, `decimal UnitPriceSnapshot` (`numeric(18,2)`), `decimal LineTotal` (`numeric(18,2)`).

## Calculation & Transition Rules
- `LineTotal = Quantity * UnitPriceSnapshot`
- `TotalAmount = sum(LineTotal)`
- `NetAmount = TotalAmount - DiscountAmount + VatAmount` (computed server-side only; never trusted from LLM output).
- Status updates allowed only via `Orders` page dropdown (`New` / `Processing` / `Delivering` / `Complete`); no standalone create-order page.