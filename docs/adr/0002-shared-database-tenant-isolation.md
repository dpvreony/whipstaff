# 0002. Shared database tenant isolation

Date: 2026-12-29

## Status

Accepted

## Context

Tenants sharing a database must not read, change or delete each other's rows.

## Decision

- Tenant owned entities implement `ITenantId<T>`.
- `ApplyTenantIsolation` adds a query filter and makes `TenantId` a concurrency token.
- A `SaveChanges` interceptor checks adds, updates and deletes against the resolved tenant.
- Each integration supplies the current tenant through `ITenantIdentifierProvider<T>`.

## Consequences

- Isolation is opt-in for each `DbContext`.
- Raw SQL, `IgnoreQueryFilters`, database cascades and entities without `ITenantId<T>` are not protected. See [known issues](../../multi-tenancy-known-issues.md).
