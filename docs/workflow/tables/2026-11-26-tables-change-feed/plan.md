# Plan: Tables change feed (device catch-up)

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (tables)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — migration with database triggers on the tables table
**Kind:** Feature — devices fetch only the tables changed since their last read

## Summary
1 task in 1 batch. Tables join the "changes since last read" contract: rows are stamped by
database triggers and `GET api/v1/locations/{locationId}/tables/changes` returns changed tables
of that location with the same access as the list (Tables Read). Removed tables come back as
changed with their removed time; no tombstones, as rows are never deleted. Split from
`2026-11-26-location-tables` to keep each slice small; depends on it. This slice is the offline
work itself, so it carries no separate offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Make tables offline-capable: change feed | B1 | P1 | — | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Feed of tenant data; cursor bound to the organization |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Make tables offline-capable: change feed

## Assumptions
- The feed is per location, like the list — a tablet only holds its location's tables
- No tombstone table (`ApplyChangeTracking` without one): tables are soft-removed, never deleted
- Feed name `tables` in `ChangeFeeds`; cursor rules (14-day expiry, organization-bound) as for locations (OR80, OR83)
