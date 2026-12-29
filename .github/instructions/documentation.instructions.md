---
applyTo: "**/*.md"
---

# Documentation conventions

- Update documentation in the same change as the behaviour it describes.
- A new feature needs a section in the root `README.md`, including setup, migrations and what it does not do.
- A new project needs its own `readme.md` and a row in the root Projects table.
- Record a significant design decision as an ADR in `docs\adr`, using the next number and the Status, Context, Decision and Consequences headings. Do not rewrite an accepted decision; add a new record which supersedes it.
- Track known gaps in the feature's known issues file, and move them to fixed when resolved.
