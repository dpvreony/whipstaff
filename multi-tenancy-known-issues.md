# Multi-tenancy known issues

Gaps found when assessing the `feature/efcore-multitenancy-singledb` branch.

## Fixed

1. **Cross-tenant writes.** The save guard ignored deletes and only checked the in-memory `TenantId`, so an attached entity could take over another tenant's row. It now checks adds, updates and deletes, current and original values, and relies on `TenantId` being a concurrency token.
2. **No read isolation.** `ApplyTenantIsolation` adds a query filter, which also limits `ExecuteUpdate` and `ExecuteDelete` to the current tenant's rows.
3. **Guard not connected to tenant resolution.** The Finbuckle, ABP and standalone registrations now supply `ITenantIdentifierProvider<Guid>` and the interceptor. Finbuckle tenant IDs must be GUIDs for this.
4. **No membership check.** `UseStandaloneTenantMembershipValidation` and `UseLookupTenantMembershipValidation` reject signed in users who do not belong to the resolved tenant.
5. **Anonymous requests rejected before sign in.** Standalone Entra ID and email resolution now issues the default challenge, and endpoints can opt out with `SkipTenantResolution`.
6. **`preferred_username` not read.** It is now used when an Entra ID identity has no email claim.

<!-- Separate lists so that issue numbers are preserved. -->

9. **Duplicate `TenantKeyReader` (CS0433).** The standalone package now references `Whipstaff.AspNetCore` instead of linking the source file.

Also fixed: `SavingChangesAsync` no longer uses a `DbContext` from another thread through `Task.Run`, and the standalone package now targets .NET 11 / EF Core 11 like the other projects.

## Remaining limits of fixes 1-3

- `ExecuteUpdate` can assign the current tenant's rows to another tenant.
- `IgnoreQueryFilters` and raw SQL bypass isolation. `Find` returns an already tracked entity without applying filters.
- Database cascade deletes and entities without `ITenantId<T>`, including owned types in separate tables, are not protected.
- Foreign keys pointing at another tenant's rows are not validated.
- Isolation is opt-in per `DbContext`; a context without `ApplyTenantIsolation` and the interceptor is unprotected.

## Remaining limits of fixes 4-6

- Membership validation is opt-in; an application which does not add it is unprotected.
- A directory or email address can be a member of only one tenant.
- The challenge uses the default scheme only. Endpoints with their own authentication scheme are not yet authenticated when resolution runs.
- `preferred_username` is mutable, like the email claim.

## Open

### Security

7. Another directory's administrator can set the email claim, so email lookup can be spoofed in multi-tenant Entra applications.
8. Email lookup matches exact addresses only, with no domain matching.

### Design and packaging

10. The ABP and standalone packages reference all of `Whipstaff.AspNetCore`, including Finbuckle and Exceptionless. A small shared project would avoid this.

### Tests and documentation

11. `TenantKeyReader` only has direct tests for `preferred_username`.
12. Only the standalone integration has invalid-configuration tests.
13. The README's ABP documentation links point at version 10.7.

### Smaller items

14. The interceptor hardcodes event ID 25 instead of using `WhipstaffEventIdFactory.TenantIdMismatch()`.
15. Tenant lookups are not cached.
