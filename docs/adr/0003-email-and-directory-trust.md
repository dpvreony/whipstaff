# 0003. Email domain and directory trust

Date: 2026-12-29

## Status

Accepted

## Context

Any Entra ID directory administrator can set an email claim, and public email providers do not identify an organisation.

## Decision

- A tenant can pin many email domains, and a domain can belong to only one tenant.
- A global block list stops public provider domains being used.
- For an identity with a directory ID, the email claim is only accepted when that directory belongs to the matched tenant.
- Optionally, a directory is registered automatically when it owns the email domain pinned to the tenant.

## Consequences

- A tenant using Entra ID needs its directory registered, manually or by auto registration.
- Auto registration relies on the `xms_edov` and `idp` claims.
- Identities without a `tid` claim are still trusted for their email claim.
