# CLAUDE.md
Read `AGENTS.md`, `HANDOFF.md`, and `docs/architecture.md` first. `AGENTS.md` is authoritative.
- Use only `.agents/skills/` for coding-agent workflows; do not edit `Storage/maf-skills/` unless the active slice explicitly targets MAF runtime skills.
- Follow the exact `ComputerPart`, `Order`, and `OrderDetail` contracts in `docs/architecture.md`.
- Execute ONLY the `Single Next Step` in `HANDOFF.md`, run `dotnet build`, and overwrite `HANDOFF.md` sections before finishing.