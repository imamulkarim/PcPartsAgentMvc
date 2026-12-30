# Copilot Instructions
Follow `AGENTS.md`, `HANDOFF.md`, and `docs/architecture.md` as the source of truth.
- Keep coding-agent playbooks in `.agents/skills/` separate from runtime MAF skills in `Storage/maf-skills/`.
- Match the domain entities, folder ownership, nullable types, file-scoped namespaces, and thin controllers.
- Never commit secrets, endpoints, or tokens; enforce two-step order confirmation and `External` RAG tagging.