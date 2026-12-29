# 0001. Tenant resolution through a lookup database

Date: 2026-12-29

## Status

Accepted

## Context

Applications need to identify the tenant from an Entra ID tenant ID, the sign in email address or a host name prefix, possibly behind a proxy or WAF. Consumers use Finbuckle.MultiTenant, ABP Framework or neither.

## Decision

- Provide three integrations: Finbuckle, ABP and standalone, each in its own project.
- Each maps normalized keys to tenants in an EF Core lookup database, separate from tenant data.
- Host resolution reads `Request.Host`. Proxy trust is left to ASP.NET Core forwarded headers middleware.
- Membership of the resolved tenant is a separate, opt-in check.

## Consequences

- Behaviour changes usually need making three times; shared code lives in `Whipstaff.AspNetCore`.
- The three integration packages also depend on everything `Whipstaff.AspNetCore` references.
- Tenant identifiers differ: `int` for standalone, ABP's `Guid`, and a GUID string for Finbuckle.
- A misconfigured proxy can let a client choose the host name.
