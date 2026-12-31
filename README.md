# PcPartsAgentMvc

A recruiter-facing .NET 10 MVC showcase for PostgreSQL-backed PC parts ordering, DB chat sessions, Microsoft Agent Framework (MAF), grounded PDF policy RAG, workflow guardrails, and single-node observability.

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

![PcPartsAgentMvc AI support overview](docs/Screenshot/AI%20overview.png)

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

## Verification

- Solution build: `dotnet build PcPartsAgentMvc.slnx`
- PostgreSQL tests: `dotnet test PcPartsAgentMvc.slnx --settings tests/PcPartsAgentMvc.Tests/test.runsettings`
- Compose validation: `docker compose config`
- Container build: `docker compose build web`
