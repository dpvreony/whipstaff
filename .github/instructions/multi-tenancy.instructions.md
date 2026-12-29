---
applyTo: "src/**/MultiTenancy/**/*.cs,src/*MultiTenancy*/**/*.cs"
---

# Multi-tenancy conventions

## Integrations

There are three integrations: Finbuckle (`Whipstaff.Finbuckle.AspNetCore`), ABP (`Whipstaff.Abp.AspNetCore`) and standalone (`Whipstaff.MultiTenancy.AspNetCore`). Apply a behaviour change to all three, or say why not. Put shared code in `Whipstaff.AspNetCore\MultiTenancy`.

## Resolution

- A tenant resolves from an Entra ID tenant ID, a sign in email address or domain, or a host name prefix, using the lookup database.
- Read `Request.Host`, never raw `X-Forwarded-*` headers. Proxy and WAF trust is configured with forwarded headers middleware.
- Normalize lookup values before storing or comparing them.
- A resolved tenant does not authorize the user. Membership is a separate check.

## Trust

- An email claim from an Entra ID identity is only trusted when the identity's directory belongs to the matched tenant.
- A tenant may pin many email domains; a domain belongs to only one tenant. Globally blocked domains cannot be used.
- Directory auto registration is opt-in.
- Domain verification is recorded, not enforced. Do not describe it as enforced until resolution checks it.

## Data isolation

- Tenant owned entities implement `ITenantId<T>`, and the context applies both the query filter and the save guard.
- Cover reads and writes, including deletes and attached entities, when changing the guard.

See [the decision records](../../docs/adr/README.md) and [known issues](../../multi-tenancy-known-issues.md).
