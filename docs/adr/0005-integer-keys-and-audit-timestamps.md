# 0005. Integer keys and audit timestamps

Date: 2026-12-29

## Status

Accepted

## Context

The repository's entity design uses `int` or `long` primary keys with creation and modification times.

## Decision

- Use `int` keys, and `long` for high volume logs, through `IIntId` and `ILongId`.
- Entities record `Created` and, where they change, `Modified`, through `ICreateable` and `IModifiable`. Both properties are settable.
- A `SaveChanges` interceptor sets the times.
- `Created` is held at its original value on update: EF ignores changes after insert, and the interceptor restores the tracked value.

## Consequences

- Making the interface properties settable is a breaking change for implementers of `Whipstaff.Core`.
- After updating a detached entity, the object in memory may not show the stored `Created`.
- `ExecuteUpdate` and raw SQL bypass these rules.
- Identifiers owned by ABP and Finbuckle keep their own types.
