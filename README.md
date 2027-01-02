# Whipstaff

Whipstaff is a multi-project .NET/C# collection of libraries, UI integrations, developer tools, and example apps. It provides reusable building blocks for web, desktop, and cross-platform applications (ASP.NET Core, Blazor, WPF, MAUI, WinUI, Avalonia), integrations with common libraries (Entity Framework, MediatR, Syncfusion, Playwright, Markdig, Mermaid, OpenXml), and several developer tools (dotnet tools, diagram & markdown generators).

## Table of contents
- About
- Build & test
- Repository layout — notable files
- Projects
- Examples & samples
- Testing & benchmarks
- Contributing
- License
- Contact

## About
This repository is organized as a multi-project .NET solution (Whipstaff.sln) composed of many small focused projects. Most projects are libraries or integrations intended to be used independently or composed together. The design favors small, single-responsibility packages and includes multiple UI adapter libraries and provider/adapters for persistence and tooling.

## Standalone tenant lookup

`Whipstaff.MultiTenancy.AspNetCore` resolves tenants without using Finbuckle or ABP, although it references `Whipstaff.AspNetCore` for shared key reading and so brings in that package's dependencies. Select one source: `EntraTenantId`, `Email`, `EmailDomain`, or `HostPrefix`. There is no fallback between sources. See [Email domain pinning](#email-domain-pinning) for both email sources. Install an EF Core provider and configure the host-level lookup database, for example:

```csharp
using Microsoft.EntityFrameworkCore;
using Whipstaff.MultiTenancy.AspNetCore;

builder.Services.AddStandaloneTenantResolution(
    options => options.UseSqlServer(builder.Configuration.GetConnectionString("TenantLookup")),
    TenantLookupSource.HostPrefix,
    hostDomain: "example.com");

// Configure trusted proxies and forwarded headers before this point.
app.UseForwardedHeaders();
app.UseStandaloneTenantResolution();
app.UseAuthentication();
app.UseAuthorization();
```

Create and apply provider-specific EF Core migrations for `TenantLookupDbContext`. Provision `Tenants` and `Lookups` through a trusted administrative process. Each active tenant has an `int` `Id`, a `Name`, and any number of lookup rows; `(Source, Value)` is unique and `TenantId` is a foreign key. In all the lookup databases, this library's tables have integer primary keys (`long` for the verification attempt log) and `Created` and `Modified` columns, which `SaveChanges` sets. An update never changes `Created`. Each table has an `IEntityTypeConfiguration` class, applied by a `TenantLookupModelCreator`. For provider-specific changes, register your own `IModelCreator<TenantLookupDbContext>` (from `Whipstaff.EntityFramework`); you can derive from the configuration classes and apply them in it. Always normalize keys when provisioning:

```csharp
var tenant = new Tenant { Name = "Customer" };
lookupDb.Lookups.Add(new TenantLookup
{
    Tenant = tenant,
    Source = TenantLookupSource.HostPrefix,
    Value = TenantLookup.Normalize(TenantLookupSource.HostPrefix, "customer"),
});
await lookupDb.SaveChangesAsync();
```

Downstream request-scoped services can inject `CurrentTenant` and read its `Id` and `Name`. They are null outside the tenant middleware's downstream pipeline. Missing, invalid, unknown, and inactive tenants receive 404 without invoking the remaining pipeline; database errors propagate. With Entra ID or email lookup, an anonymous request is instead sent the default authentication challenge, if one is configured.

Endpoints which must work without a tenant, such as sign in pages and health checks, can opt out with `[SkipTenantResolution]` or `.SkipTenantResolution()`; `CurrentTenant` is null there. If you call `UseRouting()` yourself, call it before the tenant middleware.

```csharp
app.MapHealthChecks("/health").SkipTenantResolution();
```

Resolution does not authorize users: see [Tenant membership](#tenant-membership). For EF Core data, see [Tenant data isolation](#tenant-data-isolation).

For Entra or email lookups, authenticate **before** `UseStandaloneTenantResolution()` using a tenant-independent scheme that validates issuer, signature and audience. Only authenticated `tid` or mapped Microsoft tenant ID claims, and `email` or mapped email claims, are accepted; missing or conflicting claims do not resolve. When an Entra ID identity (one with `tid`) has no email claim, an email shaped `preferred_username` is used. Email claims and `preferred_username` can be missing, mutable, or unverified and are not proof of identity or authorization. Prefer stable Entra IDs.

For host lookups, only one prefix label under the configured parent domain is accepted. The middleware reads `Request.Host`, never raw `X-Forwarded-Host`. Behind a proxy or WAF configure forwarded-header middleware with explicit known proxies or networks, allowed hosts, and an appropriate forward limit; ensure the edge overwrites untrusted forwarded headers and block direct access. Configure host filtering and enforce tenant authorization separately. See [ASP.NET Core proxy configuration](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer).

## Tenant lookup with Finbuckle

`Whipstaff.Finbuckle.AspNetCore` provides a Finbuckle EF Core store and lookup table for resolving tenants by an authenticated Microsoft Entra tenant ID (`tid`), an authenticated email claim or [its domain](#email-domain-pinning), or a hostname prefix. Choose one `TenantLookupSource` per registration; there is no automatic fallback between sources. For example, with an EF Core SQL Server provider installed:

```csharp
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Microsoft.EntityFrameworkCore;
using Whipstaff.Finbuckle.AspNetCore.MultiTenancy;

builder.Services.AddLookupTenantResolution(
    options => options.UseSqlServer(builder.Configuration.GetConnectionString("TenantLookup")),
    TenantLookupSource.HostPrefix,
    hostDomain: "example.com");

// Configure trusted proxies and forwarded headers before this point when applicable.
app.UseForwardedHeaders();
app.UseMultiTenant();
app.UseAuthentication();
app.UseAuthorization();
```

The independent `TenantLookupDbContext` has a Finbuckle `TenantInfo` table and a `Lookups` table with a unique `(Source, Value)` key and a foreign key to the tenant's stable ID. Create and apply EF Core migrations for your chosen provider. Add each tenant's canonical `Id` and `Identifier`, then add lookup rows using `TenantLookup.Normalize(source, value)` for `Value`; GUIDs use canonical format, email is uppercased, and host prefixes are lowercased. Multiple keys can point to the same tenant. Provision lookup rows only from trusted administrative processes and handle duplicate-key errors explicitly.

For example, provision a tenant and a host lookup in a scoped administrative operation:

```csharp
using Finbuckle.MultiTenant.Abstractions;

lookupDb.TenantInfo.Add(new TenantInfo { Id = "0f4b6c1e-8d0a-4f55-9b43-6a1a2f3c9d10", Identifier = "customer" });
lookupDb.Lookups.Add(new TenantLookup
{
    TenantId = "0f4b6c1e-8d0a-4f55-9b43-6a1a2f3c9d10",
    Source = TenantLookupSource.HostPrefix,
    Value = TenantLookup.Normalize(TenantLookupSource.HostPrefix, "customer"),
});
await lookupDb.SaveChangesAsync();
```

For Entra ID or email resolution, configure an authentication scheme that validates the token issuer, audience and signature, and put `UseAuthentication()` **before** `UseMultiTenant()` so authenticated claims are available. The resolver accepts `tid` or the mapped Microsoft tenant ID claim, and `email` or the mapped email claim; missing, conflicting, or unauthenticated claims do not resolve. When an Entra ID identity has no email claim, an email shaped `preferred_username` is used. This ordering requires authentication that does not itself depend on the tenant being resolved. Email claims may be absent, mutable or not verified; they must not be used as proof of identity or authorization. Prefer stable Entra tenant IDs when possible.

For hostname resolution, the host must be exactly one label under the configured parent domain. The resolver reads `Request.Host`, never raw `X-Forwarded-Host`. Behind a proxy or WAF, configure ASP.NET Core forwarded headers with explicit known proxy addresses or networks, an appropriate forward limit and allowed hosts, and run it before tenant resolution. Ensure the edge overwrites untrusted forwarded headers and direct access to the application is restricted. Also configure host filtering at the edge/application. A hostname selects a tenant; it does not authorize a user for that tenant. Applications must reject unresolved tenants where required and enforce authorization for every request; see [Tenant membership](#tenant-membership).

See [Finbuckle stores](https://www.finbuckle.com/Docs/v10.2.0/Stores) and [ASP.NET Core proxy configuration](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer) for provider and proxy setup.

## Tenant lookup with ABP Framework

`Whipstaff.Abp.AspNetCore` provides an independent ABP Framework integration for the same lookup sources. It does not require the Finbuckle package. In an ABP application module that depends on `AbpAspNetCoreMultiTenancyModule`, configure ABP multi-tenancy and register **one** source in `ConfigureServices`, with a provider for the independent, host-level lookup database:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.MultiTenancy;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Whipstaff.Abp.AspNetCore.MultiTenancy;

[DependsOn(typeof(AbpAspNetCoreMultiTenancyModule))]
public class MyWebModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpMultiTenancyOptions>(options => options.IsEnabled = true);
        var configuration = context.Services.GetConfiguration();
        context.Services.AddAbpLookupTenantResolution(
            options => options.UseSqlServer(configuration.GetConnectionString("TenantLookup")),
            TenantLookupSource.HostPrefix,
            hostDomain: "example.com");
    }
}
```

In the ABP application pipeline, configure and run trusted forwarded-header processing before `UseMultiTenancy()`. For Entra ID or email, run authentication before `UseMultiTenancy()` and use a validated, non-tenant-dependent authentication scheme; ABP's normal per-tenant authentication cannot bootstrap itself from a tenant that has not yet been resolved. Configure an ABP `ITenantStore` (for example the Tenant Management module) separately. ABP validates the resulting tenant ID and checks that the tenant is active through that store.

Create and apply provider-specific migrations for `Whipstaff.Abp.AspNetCore.MultiTenancy.TenantLookupDbContext`. Its `Lookups` table has a unique `(Source, Value)` key and an indexed `TenantId` GUID, which must be the ID of an existing ABP tenant. There is deliberately no cross-database foreign key: trusted provisioning must synchronize lookup rows with the ABP tenant store and remove them when a tenant is deleted. For example, in a trusted provisioning operation:

```csharp
lookupDb.Lookups.Add(new TenantLookup
{
    TenantId = existingAbpTenantId,
    Source = TenantLookupSource.HostPrefix,
    Value = TenantLookup.Normalize(TenantLookupSource.HostPrefix, "customer"),
});
await lookupDb.SaveChangesAsync();
```

Registration replaces ABP's existing tenant contributors and disables `FallbackTenant`, so query-string, route, header and cookie resolution do not apply. An authenticated ABP user's existing tenant ID takes precedence. An authenticated ABP host user remains a host user with hostname resolution; with Entra ID or email resolution, an authenticated host user **without** an ABP tenant claim can instead resolve to the mapped tenant. Enable those identity mappings only when that behavior is intended. An unmatched key resolves to ABP's host context, not an HTTP error: explicitly deny unresolved requests on tenant-only endpoints. Ensure later option configuration does not re-enable fallback or add other contributors. The identity, email, host, proxy and independent tenant-authorization precautions described above apply equally to ABP.

See [ABP multi-tenancy](https://abp.io/docs/10.7/framework/architecture/multi-tenancy) and the [ABP tenant management module](https://abp.io/docs/10.7/modules/tenant-management).

## Email domain pinning

The `EmailDomain` source maps the domain of the user's email claim to a tenant, in all three integrations. A tenant can have any number of domains, and a domain can belong to only one tenant. Domains match exactly, so pin each subdomain you need.

```csharp
foreach (var domain in new[] { "contoso.com", "contoso.co.uk" })
{
    lookupDb.Lookups.Add(new TenantLookup
    {
        TenantId = id,
        Source = TenantLookupSource.EmailDomain,
        Value = TenantLookup.Normalize(TenantLookupSource.EmailDomain, domain),
    });
}

// The directory the tenant's Entra users sign in from.
lookupDb.Lookups.Add(new TenantLookup
{
    TenantId = id,
    Source = TenantLookupSource.EntraTenantId,
    Value = TenantLookup.Normalize(TenantLookupSource.EntraTenantId, entraDirectoryId),
});
await lookupDb.SaveChangesAsync();
```

**Entra ID users need a directory row.** Another directory's administrator can set any email claim. So when an identity has a `tid` claim, `Email` and `EmailDomain` matches (for resolution and membership) are only accepted if the matched tenant also has an `EntraTenantId` row for that directory. You can add the row yourself, or enable [auto registration](#entra-id-directory-auto-registration). Identities without `tid` come from other providers, whose email claims are trusted as they are: only use providers which verify email addresses.

**Public domains are blocked.** The `BlockedEmailDomains` table applies to every tenant and to both email sources. A blocked domain also blocks its subdomains. It is seeded with common public providers, such as `gmail.com` and `hotmail.com` (see `EmailDomains.DefaultBlocked`). That list is not exhaustive, so add to it as needed:

```csharp
lookupDb.BlockedEmailDomains.Add(new BlockedEmailDomain { Domain = EmailDomains.Normalize("example.net") });
await lookupDb.SaveChangesAsync();
```

`BlockedEmailDomain` and `EmailDomains` are in the `Whipstaff.MultiTenancy` namespace. Saving a blocked or unnormalized email value throws `InvalidOperationException`. Blocking a domain which is already in use stops it working immediately. Raw SQL and `ExecuteUpdate` bypass these save checks, although the block list is still applied to each request. Existing lookup databases need a new migration.

### Entra ID directory auto registration

Instead of provisioning each tenant's directory row, you can have it added on first use. Pin the tenant's email domains as above, then opt in (all three integrations):

```csharp
services.AddEntraDirectoryAutoRegistration();
```

In the Entra app registration, add the `email` and `xms_edov` optional claims to the token your application validates. Adding `acct` is also recommended. The directory is registered only when all of these are true:

- the lookup or membership source is `Email` or `EmailDomain`, and the matched tenant pins the domain with an `EmailDomain` row;
- the domain is not blocked, and the directory does not already belong to another tenant;
- there is one authenticated identity, with `xms_edov` true for its `email` claim;
- it is not a personal Microsoft account or a guest (`acct` is `1`, or `idp` names another provider).

Anything else is rejected as before. `xms_edov` matters: without it, any directory's administrator could claim a pinned domain and register their own directory. A tenant can gain several directories, one for each that verifiably owns one of its domains. Each registration is logged as a warning. Removing a domain does not remove directory rows already registered from it, so delete those too. The application needs write access to the lookup database in this mode.

## Domain verification

Saving an `EmailDomain` lookup row through any of the three `TenantLookupDbContext`s also creates a verification record with a random token. Removing the row removes the record and its attempt log, and moving the domain to another tenant starts again. Add a migration for the two new tables.

The DNS check itself is not included, and **verification is not yet enforced**: an unverified domain still resolves tenants. To run checks, reference `Whipstaff.MultiTenancy.Mediator`, register `Mediator`, and from a background job:

1. Send `GetPendingDomainVerificationsQuery` to get the domains which are due. `IsOnboarding` is true until a domain has passed once; otherwise it is a periodic re-check for a missing DNS record.
2. Check DNS for the returned `Token`.
3. Send `RecordDomainVerificationAttemptCommand` with the result. Every attempt is logged with its UTC time.

A passed domain is due again after a day and a failed one after an hour; change these with `services.Configure<DomainVerificationOptions>(...)`.

## Tenant membership

With hostname resolution, a user of one tenant can request another tenant's host. The standalone and Finbuckle integrations can reject that with 403. Choose the claim which proves membership, `EntraTenantId`, `Email` or `EmailDomain`, and provision lookup rows of that source for each tenant alongside its host rows.

```csharp
app.UseAuthentication();
app.UseAuthorization();
app.UseStandaloneTenantMembershipValidation(TenantLookupSource.EntraTenantId);
// Finbuckle: app.UseLookupTenantMembershipValidation(TenantLookupSource.EntraTenantId);
```

This is **not enabled automatically**. Add it after tenant resolution, `UseAuthentication()` and `UseAuthorization()`, so that users authenticated by an endpoint's own scheme are checked too. Anonymous requests and requests without a tenant pass through, so still require authorization on protected endpoints. A signed in user with a missing or unmapped claim is rejected. Each `(Source, Value)` key belongs to one tenant, so a directory or email address cannot be a member of several. Prefer `EntraTenantId`: email claims are mutable. The email options follow the [domain pinning](#email-domain-pinning) rules.

## Tenant data isolation

For a database shared by several tenants, each integration registers `ITenantIdentifierProvider<T>` and `TenantGuardSaveChangesInterceptor<T>`. `T` is `int` for the standalone integration, and `Guid` for ABP and Finbuckle, so Finbuckle tenant `Id` values must be GUIDs to use them. The examples below are for the standalone integration; for the others use `Guid` and `IGuidTenantId`. Isolation is opt-in per `DbContext`:

1. Implement `IIntTenantId` on every tenant owned entity, including child entities.
2. Implement `ITenantIdentifierProvider<int>` on the `DbContext` and call `ApplyTenantIsolation(this)` at the **end** of `OnModelCreating`.
3. Add the interceptor to the context.

```csharp
using Microsoft.EntityFrameworkCore;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

public sealed class AppDbContext : DbContext, ITenantIdentifierProvider<int>
{
    private readonly ITenantIdentifierProvider<int> _tenant;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantIdentifierProvider<int> tenant)
        : base(options) => _tenant = tenant;

    public int TenantId => _tenant.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Configure all entities first.
        modelBuilder.ApplyTenantIsolation(this);
    }
}

builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseSqlServer(connectionString)
    .AddInterceptors(services.GetRequiredService<TenantGuardSaveChangesInterceptor<int>>()));
```

Queries only return the current tenant's rows. `SaveChanges` rejects adding, changing or deleting another tenant's rows, and `TenantId` becomes a concurrency token so an attached entity carrying another tenant's key fails with `DbUpdateConcurrencyException`. Querying or saving tenant entities without a resolved tenant throws. Do not use `DbContext` pooling with these scoped services.

This is not a database security boundary. `IgnoreQueryFilters`, raw SQL, database cascade deletes and entities without `ITenantId<T>` are not protected; `ExecuteUpdate` is filtered to the current tenant's rows but can still assign them another `TenantId`; foreign keys to another tenant's rows are not validated. See the [known issues](multi-tenancy-known-issues.md).

## Build & test
To build everything from the solution root:
```bash
dotnet build src/Whipstaff.sln
```

To run unit and integration tests:
```bash
dotnet test src/Whipstaff.UnitTests
dotnet test src/Whipstaff.IntegrationTests
```

To run or build a sample app (example):
```bash
cd src/Whipstaff.Example.WebApiApp
dotnet run
```

For the dotnet tools included in the repo (MarkdownGen, EF diagram generator), run them via `dotnet run` from the tool project folder during development or install them when published:
```bash
# Example local invocation pattern
dotnet run --project src/Whipstaff.CommandLine.MarkdownGen.DotNetTool
```

## Repository layout — notable files
- src/Whipstaff.sln — main solution file that ties projects together  
- src/Directory.build.props, src/Directory.build.targets — centralized MSBuild configuration used by projects  
- src/stylecop.json, src/analyzers.ruleset — shared code-style and analyzer configurations  
- src/_shared — shared source/items used across multiple projects (MSBuild SharedItems)  
- src/*.csproj — project-level metadata and package references

## Projects
Below is a table summarizing the projects in src/, their likely purpose, primary technology, and type. Use the links to inspect each project for exact metadata and usage.

| Project | Purpose | Primary tech | Type | Link |
|---|---|---:|---|---|
| Whipstaff.Avalonia | Avalonia UI components for cross-platform desktop | C# / Avalonia | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Avalonia |
| Whipstaff.Abp.AspNetCore | ABP tenant lookup integration | C# / ABP / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Abp.AspNetCore |
| Whipstaff.AspNetCore | ASP.NET Core middleware and helpers | C# / ASP.NET Core | Library / Middleware | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.AspNetCore |
| Whipstaff.Finbuckle.AspNetCore | Finbuckle.MultiTenant tenant lookup integration | C# / ASP.NET Core / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Finbuckle.AspNetCore |
| Whipstaff.AspNetCore.StaticFiles | Static/embedded static-file helpers for ASP.NET Core | C# / ASP.NET Core | Middleware | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.AspNetCore.StaticFiles |
| Whipstaff.Benchmarks | BenchmarkDotNet benchmarks for performance testing | C# / BenchmarkDotNet | Benchmarks | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Benchmarks |
| Whipstaff.Blazor | Blazor UI utilities and shared components | C# / Blazor | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor |
| Whipstaff.Blazor.MudBlazor | MudBlazor integration/wrappers for Blazor | C# / MudBlazor | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.MudBlazor |
| Whipstaff.Blazor.Syncfusion | ReactiveUI Vetuviem Binding Models for Syncfusion Blazor components | C# / Syncfusion / Blazor | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion |
| Whipstaff.Blazor.Syncfusion.BarcodeGenerator | ReactiveUI Vetuviem Binding Models for the Syncfusion BarcodeGenerator component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.BarcodeGenerator |
| Whipstaff.Blazor.Syncfusion.Buttons | ReactiveUI Vetuviem Binding Models for the Syncfusion Buttons component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Buttons |
| Whipstaff.Blazor.Syncfusion.Calendars | ReactiveUI Vetuviem Binding Models for the Syncfusion Calendars component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Calendars |
| Whipstaff.Blazor.Syncfusion.Charts | ReactiveUI Vetuviem Binding Models for the Syncfusion Charts component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Charts |
| Whipstaff.Blazor.Syncfusion.Core | ReactiveUI Vetuviem Binding Models and core helpers for Syncfusion integrations | C# / Syncfusion | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Core |
| Whipstaff.Blazor.Syncfusion.Data | ReactiveUI Vetuviem Binding Models for Syncfusion data components | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Data |
| Whipstaff.Blazor.Syncfusion.DataVizCommon | ReactiveUI Vetuviem Binding Models and shared data-viz helpers for Syncfusion | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.DataVizCommon |
| Whipstaff.Blazor.Syncfusion.Diagram | ReactiveUI Vetuviem Binding Models for the Syncfusion Diagram component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Diagram |
| Whipstaff.Blazor.Syncfusion.DropDowns | ReactiveUI Vetuviem Binding Models for the Syncfusion DropDowns component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.DropDowns |
| Whipstaff.Blazor.Syncfusion.Inputs | ReactiveUI Vetuviem Binding Models for the Syncfusion Inputs component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Inputs |
| Whipstaff.Blazor.Syncfusion.Lists | ReactiveUI Vetuviem Binding Models for the Syncfusion Lists component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Lists |
| Whipstaff.Blazor.Syncfusion.Navigations | ReactiveUI Vetuviem Binding Models for the Syncfusion Navigations component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Navigations |
| Whipstaff.Blazor.Syncfusion.Notifications | ReactiveUI Vetuviem Binding Models for the Syncfusion Notifications component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Notifications |
| Whipstaff.Blazor.Syncfusion.Popups | ReactiveUI Vetuviem Binding Models for the Syncfusion Popups component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Popups |
| Whipstaff.Blazor.Syncfusion.Schedule | ReactiveUI Vetuviem Binding Models for the Syncfusion Schedule component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Schedule |
| Whipstaff.Blazor.Syncfusion.Spinner | ReactiveUI Vetuviem Binding Models for the Syncfusion Spinner component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.Spinner |
| Whipstaff.Blazor.Syncfusion.SplitButtons | ReactiveUI Vetuviem Binding Models for the Syncfusion SplitButtons component | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Blazor.Syncfusion.SplitButtons |
| Whipstaff.CommandLine | Command-line utilities and helpers | C# / .NET | CLI / Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.CommandLine |
| Whipstaff.CommandLine.MarkdownGen.DotNetTool | dotnet tool to generate Markdown documentation | C# / dotnet tool | Tool | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.CommandLine.MarkdownGen.DotNetTool |
| Whipstaff.Core | Core utilities and primitives shared across packages | C# / .NET | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Core |
| Whipstaff.Couchbase | Couchbase provider utilities | C# / Couchbase | Provider | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Couchbase |
| Whipstaff.CsvHelper | CSV parsing/writing utilities | C# / CsvHelper | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.CsvHelper |
| Whipstaff.EntityFramework | Entity Framework helper utilities | C# / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.EntityFramework |
| Whipstaff.EntityFramework.Diagram.DotNetTool | Tool for generating EF diagrams/schema visualizations | C# / dotnet tool | Tool | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.EntityFramework.Diagram.DotNetTool |
| Whipstaff.Entityframework.Relational | Relational EF helpers and adapters | C# / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Entityframework.Relational |
| Whipstaff.Example.AspireAppHost | Example Aspire host demonstrating hosting patterns | C# / Aspire | Example app | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Example.AspireAppHost |
| Whipstaff.Example.AspireServiceDefaults | Default services for Aspire examples | C# / Aspire | Example helper | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Example.AspireServiceDefaults |
| Whipstaff.Example.WebApiApp | Example ASP.NET Core Web API demonstrating usage | C# / ASP.NET Core | Example app | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Example.WebApiApp |
| Whipstaff.Example.WebMvcApp | Example ASP.NET Core MVC app | C# / ASP.NET Core MVC | Example app | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Example.WebMvcApp |
| Whipstaff.Example.WpfApp | Example WPF desktop app | C# / WPF | Example app | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Example.WpfApp |
| Whipstaff.Healthchecks.EntityFramework | EF-based health checks for ASP.NET Core | C# / HealthChecks / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Healthchecks.EntityFramework |
| Whipstaff.IntegrationTests | Integration test project | C# / test frameworks | Tests | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.IntegrationTests |
| Whipstaff.Markdig | Markdown processing utilities (Markdig) | C# / Markdig | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Markdig |
| Whipstaff.Maui | .NET MAUI components and helpers | C# / .NET MAUI | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Maui |
| Whipstaff.Maui.AspNetCore.WebView | WebView integration to host ASP.NET Core in MAUI | C# / MAUI / ASP.NET Core | Integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Maui.AspNetCore.WebView |
| Whipstaff.Maui.Syncfusion.Toolkit | ReactiveUI Vetuviem Binding Models for Syncfusion toolkit (MAUI) | C# / Syncfusion / MAUI | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Maui.Syncfusion.Toolkit |
| Whipstaff.MediatR | MediatR helpers and patterns | C# / MediatR | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MediatR |
| Whipstaff.MediatR.EntityFrameworkCore | MediatR + EF Core integration helpers | C# / MediatR / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MediatR.EntityFrameworkCore |
| Whipstaff.MediatR.Foundatio | MediatR + Foundatio integration helpers | C# / MediatR / Foundatio | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MediatR.Foundatio |
| Whipstaff.Mermaid | Mermaid diagram generation utilities | C# | Tool/Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Mermaid |
| Whipstaff.MultiTenancy.AspNetCore | Standalone ASP.NET Core tenant lookup | C# / ASP.NET Core / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MultiTenancy.AspNetCore |
| Whipstaff.MultiTenancy.Mediator | Mediator query and command for tenant domain verification | C# / Mediator / EF Core | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MultiTenancy.Mediator |
| Whipstaff.MsSql | MSSQL provider/adapters and helpers | C# / MSSQL | Provider | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.MsSql |
| Whipstaff.Nuget | Utilities for NuGet packaging/publishing | C# / NuGet | Tool/Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Nuget |
| Whipstaff.OpenXml | Utilities for working with OpenXML documents | C# / OpenXML SDK | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.OpenXml |
| Whipstaff.Oracle | Oracle provider/adapters and helpers | C# / Oracle | Provider | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Oracle |
| Whipstaff.Playwright | Playwright helpers for browser automation & E2E | C# / Playwright | Testing helper | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Playwright |
| Whipstaff.ReactiveUI | ReactiveUI helpers and view-model utilities | C# / ReactiveUI | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.ReactiveUI |
| Whipstaff.Rx | Reactive Extensions (Rx) helpers | C# / Rx.NET | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Rx |
| Whipstaff.Statiq | Statiq modules/integrations for static site generation | C# / Statiq | Tool/Plugin | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Statiq |
| Whipstaff.Syncfusion.Pdf | Helpers for generating PDFs (Syncfusion) | C# / Syncfusion | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Syncfusion.Pdf |
| Whipstaff.TestableIO.System.IO.Abstractions.TestingHelpers | Testable file I/O helpers (System.IO.Abstractions) | C# / System.IO.Abstractions | Testing helper | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.TestableIO.System.IO.Abstractions.TestingHelpers |
| Whipstaff.Testing | Testing utilities and helpers | C# / test frameworks | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Testing |
| Whipstaff.UnitTests | Unit test project | C# / test frameworks | Tests | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.UnitTests |
| Whipstaff.WinUI | WinUI helpers and components | C# / WinUI | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.WinUI |
| Whipstaff.Windows | Windows-specific helpers/integrations | C# / Windows | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Windows |
| Whipstaff.Wpf | WPF helpers and components | C# / WPF | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf |
| Whipstaff.Wpf.AvalonEdit | AvalonEdit integration for WPF | C# / AvalonEdit | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.AvalonEdit |
| Whipstaff.Wpf.AspNetCore.WebView | WebView integration to host ASP.NET Core in WPF | C# / WPF / ASP.NET Core | Integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.AspNetCore.WebView |
| Whipstaff.Wpf.CefSharp | CefSharp (embedded browser) integration for WPF | C# / CefSharp | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.CefSharp |
| Whipstaff.Wpf.Mahapps | MahApps theming/controls integrations for WPF | C# / MahApps | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.Mahapps |
| Whipstaff.Wpf.MaterialDesign | MaterialDesign integration for WPF | C# / MaterialDesign | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.MaterialDesign |
| Whipstaff.Wpf.Syncfusion.SfDiagram | ReactiveUI Vetuviem Binding Models for the Syncfusion SfDiagram component (WPF) | C# / Syncfusion | UI integration | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Wpf.Syncfusion.SfDiagram |
| Whipstaff.Runtime | Runtime and hosting helpers | C# / .NET | Library | https://github.com/dpvreony/whipstaff/tree/main/src/Whipstaff.Runtime |

## Examples & sample apps
- Whipstaff.Example.WebApiApp — example ASP.NET Core Web API demonstrating usage with Whipstaff libraries.  
- Whipstaff.Example.WebMvcApp — MVC sample app.  
- Whipstaff.Example.WpfApp — WPF sample application demonstrating desktop scenarios.  
- Whipstaff.Example.AspireAppHost, Whipstaff.Example.AspireServiceDefaults — Aspire hosting examples.

## Testing & benchmarks
- Unit tests: src/Whipstaff.UnitTests  
- Integration tests: src/Whipstaff.IntegrationTests  
- Benchmarks: src/Whipstaff.Benchmarks

Run with:
```bash
dotnet test src/Whipstaff.UnitTests
dotnet test src/Whipstaff.IntegrationTests
dotnet run --project src/Whipstaff.Benchmarks
```

## Contributing
- Open an issue to propose major changes.  
- Fork the repo and create a topic branch for changes.  
- Add tests for new features and run linters/formatters.  
- Follow the repository's StyleCop/analyzer rules (see src/stylecop.json and src/analyzers.ruleset).  

## License
This project is licensed under the MIT License — see the LICENSE file for details.
