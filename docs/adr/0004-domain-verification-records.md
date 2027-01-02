# 0004. Domain verification records

Date: 2026-12-29

## Status

Accepted

## Context

A pinned domain should be proven by a DNS record, at onboarding and periodically afterwards in case the record is removed. A DNS checker will be added later.

## Decision

- Pinning an email domain creates a verification record with a token.
- Every run is logged with its time and result.
- A query returns the records which are due, and a command records a pass or fail. The handlers live in `Whipstaff.MultiTenancy.Mediator`.

## Consequences

- Verification is recorded but not enforced: resolution still accepts unverified and failed domains.
- Domains pinned before the migration need backfilling.
- Concurrent workers can pick up the same record.
