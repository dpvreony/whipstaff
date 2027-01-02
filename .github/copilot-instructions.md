# Whipstaff repository instructions

Whipstaff is a set of reusable .NET libraries. The solution is `src\Whipstaff.sln`; each library is its own `Whipstaff.*` project.

## Topic instructions

Path-specific rules live in `.github\instructions`. Read the ones which apply before changing code.

| File | Covers |
|------|--------|
| [csharp](instructions/csharp.instructions.md) | Code style, analyzers and project structure |
| [testing](instructions/testing.instructions.md) | Unit test layout and tooling |
| [entity-framework](instructions/entity-framework.instructions.md) | Entities, keys, timestamps and model configuration |
| [cqrs](instructions/cqrs.instructions.md) | Queries, commands and handlers |
| [multi-tenancy](instructions/multi-tenancy.instructions.md) | Tenant resolution, isolation and trust rules |
| [documentation](instructions/documentation.instructions.md) | Readmes, ADRs and known issues |

Architecture decisions are recorded in [docs/adr](../docs/adr/README.md). Follow them, and add or supersede a record when a decision changes.

## General rules

- Reuse the abstractions already in the repository (`Whipstaff.Core`, `Whipstaff.EntityFramework`, `Whipstaff.Testing`) before writing new ones.
- State what a change does not do. Do not describe recorded data or opt-in features as enforced.
