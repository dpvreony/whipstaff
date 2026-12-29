# Multi-tenancy known issues

Gaps found when assessing the `feature/efcore-multitenancy-singledb` branch.

## Fixed

1. **Cross-tenant writes.** The save guard ignored deletes and only checked the in-memory `TenantId`, so an attached entity could take over another tenant's row. It now checks adds, updates and deletes, current and original values, and relies on `TenantId` being a concurrency token.
2. **No read isolation.** `ApplyTenantIsolation` adds a query filter, which also limits `ExecuteUpdate` and `ExecuteDelete` to the current tenant's rows.
3. **Guard not connected to tenant resolution.** The Finbuckle, ABP and standalone registrations now supply `ITenantIdentifierProvider<Guid>` and the interceptor. Finbuckle tenant IDs must be GUIDs for this.

Also fixed: `SavingChangesAsync` no longer uses a `DbContext` from another thread through `Task.Run`, and the standalone package now targets .NET 11 / EF Core 11 like the other projects.

## Remaining limits of fixes 1-3

- `ExecuteUpdate` can assign the current tenant's rows to another tenant.
- `IgnoreQueryFilters` and raw SQL bypass isolation. `Find` returns an already tracked entity without applying filters.
- Database cascade deletes and entities without `ITenantId<T>`, including owned types in separate tables, are not protected.
- Foreign keys pointing at another tenant's rows are not validated.
- Isolation is opt-in per `DbContext`; a context without `ApplyTenantIsolation` and the interceptor is unprotected.

## Open

### Security

4. Finbuckle and standalone resolution do not check that the user belongs to the tenant, so a tenant A user can visit tenant B's host. Applications must authorize this.
5. Standalone email or Entra ID resolution returns 404 to anonymous requests before a login challenge can happen, and endpoints cannot opt out.
6. Entra tokens often omit `email`, and `preferred_username` is not read.
7. Another directory's administrator can set the email claim, so email lookup can be spoofed in multi-tenant Entra applications.
8. Email lookup matches exact addresses only, with no domain matching.

### Design and packaging

9. `TenantKeyReader` is public in `Whipstaff.AspNetCore` and also compiled into the standalone package, so referencing both causes CS0433.
10. The ABP package references all of `Whipstaff.AspNetCore`, including Finbuckle and Exceptionless. A small shared project would address this and issue 9.

### Tests and documentation

11. `TenantKeyReader` has no direct tests.
12. Only the standalone integration has invalid-configuration tests.
13. The README's ABP documentation links point at version 10.7.

### Smaller items

14. The interceptor hardcodes event ID 25 instead of using `WhipstaffEventIdFactory.TenantIdMismatch()`.
15. Tenant lookups are not cached.
