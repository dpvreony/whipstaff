---
applyTo: "src/*Mediator*/**/*.cs"
---

# CQRS conventions

- Use the `Mediator` abstractions: `IQuery<T>` with `IQueryHandler`, and `ICommand<T>` with `ICommandHandler`.
- Put the handlers for a feature in a `*.Mediator` project, so the core package does not depend on Mediator.
- Queries, commands and results are sealed records.
- Handlers depend on a database context interface (for example `IDomainVerificationDbContext`), not a concrete context.
- Get the current time from an injected `TimeProvider`.
- Queries do not track entities, project to a result type and limit the batch size.
- Commands re-check that their target is still valid, because it may have changed since it was queried.
