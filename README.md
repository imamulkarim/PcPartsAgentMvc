# PcPartsAgentMvc

## Project Summary

PcPartsAgentMvc is a full-stack engineering sample that combines .NET 10 ASP.NET Core MVC with a PostgreSQL-backed PC-parts support platform and an AI support agent. It lets users browse seeded parts and orders, look up order status, check cancellation eligibility, prepare an order draft, ask questions about terms and conditions, and create an order only after explicit confirmation. The application keeps chat sessions and turns in the database and stores pending order state separately from message transcripts.

The implemented LLM features use an OpenAI-compatible chat endpoint for orchestration: Microsoft Agent Framework (MAF) performs typed C# tool calling, `OrderSupportWorkflow` routes and guards multi-step branches, and server-side tools execute PostgreSQL lookups and server-calculated pricing/VAT logic. Retrieval-Augmented Generation (RAG) uses local 384-dimensional embeddings and PostgreSQL + `pgvector` vector search over section-aware chunks from `terms-and-conditions.pdf`. SSE streaming delivers assistant responses incrementally, while token budgets, output sanitization, structured logging, and PII-free Prometheus metrics keep the system operationally controlled.

For readers familiar with Python AI frameworks, LangChain chains/tool bindings and RAG pipelines are represented here by MAF tools plus `IChatClient`, retrieval services, and the support workflow. LangGraph-style stateful branching is represented by `OrderSupportWorkflow`, persisted chat/session state, and explicit guards around order confirmation and policy answers.

The architecture is also compatible with Microsoft Foundry as a model-hosting and enterprise deployment bridge: the app depends on an OpenAI-compatible endpoint and bounded typed tools rather than a provider-specific SDK embedded in business logic. That makes model hosting, evaluation, and deployment choices configurable while keeping order math, confirmation, and policy grounding in server-side C#.

### Engineering Value

- Reduces manual support work for order status, cancellation, policy, and catalog questions.
- Keeps pricing and VAT deterministic by calculating totals on the server and requiring explicit confirmation before database writes.
- Grounds refund, delivery, and cancellation answers in PDF sections and clean citations, reducing unsupported policy claims.
- Separates session state from chat transcripts and tags retrieved policy context as `External` for prompt-injection safety.
- Makes container operations observable through HTTP/AI Prometheus metrics and Grafana dashboards.

**Key Learning:** [Microsoft Agent Framework documentation](https://learn.microsoft.com/en-us/agent-framework)

## Highlights

- ASP.NET Core MVC with a Compact SaaS Bento UI and a Home-only bounded chat dock.
- PostgreSQL plus `pgvector` for catalog, orders, order details, chat sessions/turns, and PDF vector chunks.
- MAF `AIAgent` with C# tools for order status, cancellation eligibility, server-calculated order drafts, and explicit confirmation.
- Two-step order creation: prepare a draft in `ChatSession.StateJson`, display server totals, then require explicit confirmation before snapshotting and creating the order.
- PDF RAG from `terms-and-conditions.pdf` using `UglyToad.PdfPig`, SmartComponents local 384-dimensional embeddings, section/page metadata, and cosine retrieval.
- RAG context and persisted policy turns use `External` source metadata; chat/UI text keeps internal tags separate and emits clean citations.
- `OrderSupportWorkflow` routes status, cancellation, draft, policy, off-topic, and security-intent branches through output guarding.
- Token budgets, structured safe logging, HTML/secret/stack-trace redaction, and PII-free Prometheus metrics.
- Non-root multi-stage Docker image plus db, pgAdmin, web, Prometheus, and Grafana Compose services.

## Architecture Flow

1. A browser sends a chat prompt to `POST /chat/stream`.
2. The controller loads the session transcript, records the user turn, and applies prompt/session token-budget checks.
3. `OrderSupportWorkflow` classifies intent and branches to MAF tools or policy retrieval.
4. Cancellation checks combine PostgreSQL status/age with an `External`-tagged PDF cancellation section and clean section/page citation.
5. SSE streams assistant text; the controller applies output guards and persists the assistant turn with its source tag.
6. Order draft and confirmation state remain in `ChatSession.StateJson`, separate from `ChatTurn` transcripts.

## Live Demo & Screenshots

The following captures are available in `docs/Screenshot/`.

### AI Overview

The AI overview view showing the Compact SaaS chat workspace and support experience.

![PcPartsAgentMvc chat and order workflow](docs/Screenshot/AI%20overview%202.png)

Additional chat workflow and order-support presentation.

![PcPartsAgentMvc chat response formatting](docs/Screenshot/AI%20overview%203.png)

Formatted response presentation with readable cancellation, policy, and citation output.

### Orders and Catalog

![PcPartsAgentMvc order page](docs/Screenshot/Order%20page.png)

Database-backed order status and detail view.

![PcPartsAgentMvc item catalog](docs/Screenshot/Item%20page.png)

Read-only seeded computer-parts catalog.

### Operations and Observability

![Docker Compose services](docs/Screenshot/docker.png)

Containerized application and supporting services.

![Prometheus targets and metrics](docs/Screenshot/Prometheus.png)

Prometheus scraping application metrics.

![Grafana dashboard](docs/Screenshot/Grafana.png)

Grafana connected to the pre-provisioned Prometheus datasource.

## Local .NET Setup

Prerequisites: .NET 10 SDK and a PostgreSQL database with `pgvector` support.

1. Configure a connection and local OpenAI-compatible endpoint through user secrets or environment variables. No key belongs in source or documentation.
2. Restore and build:

```powershell
dotnet restore PcPartsAgentMvc.slnx
dotnet build PcPartsAgentMvc.slnx
```

3. Run the PostgreSQL-backed suite with the existing runsettings file:

```powershell
dotnet test PcPartsAgentMvc.slnx --settings tests/PcPartsAgentMvc.Tests/test.runsettings
```

The runsettings file supplies only test infrastructure configuration and must not be committed with real credentials.

## Docker Compose Setup

1. Copy the placeholder environment template:

```powershell
Copy-Item .env.example .env
```

2. Replace placeholders in `.env`, especially `ConnectionStrings__Default`, `AI_ENDPOINT`, `AI_MODEL_ID`, and `AI_API_KEY`. Never commit `.env`.
3. Start the stack:

```powershell
docker compose up -d --build
```

Compose publishes:

- MVC app: `http://localhost:8081`
- pgAdmin: `http://localhost:8080`
- Prometheus: `http://localhost:9090`
- Grafana: `http://localhost:3000`
- Prometheus metrics: `http://localhost:8081/metrics`
- Direct web metrics target inside Compose: `web:8080/metrics`

The local LLM endpoint defaults to `http://host.docker.internal:31415/v1` and remains overridable through `AI_ENDPOINT`.

Validate Compose configuration without starting containers:

```powershell
docker compose config
```

## Documentation & Repo Hygiene Notes

- `README.md` describes what the system does and how to run it.
- `docs/architecture.md` describes how components interact and how data moves through the application.
- `docs/decisions.md` records why key trade-offs and boundaries were selected.
- `HANDOFF.md` records the current verified state and the next active step; update it by replacing relevant sections rather than appending logs.
- Keep screenshots and demo assets limited to real files under `docs/Screenshot/`, and use exact case-sensitive filenames in Markdown links.
- Document prerequisites, ports, environment variables, and verification commands clearly without embedding credentials.
- Never commit `.env` files, connection-string passwords, API keys, runsettings credentials, or real secrets.

## Verification

- Solution build: `dotnet build PcPartsAgentMvc.slnx`
- PostgreSQL tests: `dotnet test PcPartsAgentMvc.slnx --settings tests/PcPartsAgentMvc.Tests/test.runsettings`
- Compose validation: `docker compose config`
- Container build: `docker compose build web`
