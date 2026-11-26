# Plan: Tables of a location

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (tables)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — new module's first table, endpoints on tenant data
**Kind:** Feature — the owner or a manager creates, lists, edits and removes a location's tables

## Summary
3 tasks in 2 batches. A location's tables have a name or number (unique among its tables) and a
seat count. Lists need Tables Read at the location, writes Tables Manage; the Owner is
unrestricted; data is filtered by organization. Removing keeps the row (removed time), so
history survives once orders reference tables. Ends with the offline task; the change feed is
its own slice, `2026-11-26-tables-change-feed`. Depends on slices
`2026-11-26-tables-module-setup` and `2026-11-26-tables-access-area`.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Create and list a location's tables | B1 | P1 | — | #8 |
| 2 | T2 | Edit and remove a table | B1 | P1 | T1 | #8 |
| 3 | T3 | Make tables offline-capable | B2 | P2 | T1, T2 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New module endpoints on tenant data; context map relations (Tables uses Organization, Identity) from slice `2026-11-26-tables-and-payments-module-docs` |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Create and list a location's tables
- [ ] T2 — Edit and remove a table
- [ ] T3 — Make tables offline-capable

## Assumptions
- Name: 1–30 characters, unique per location among tables not removed, any casing ("Mesa 12", "Terraço 3"); seats: 1–99, required
- Remove is a soft remove (removed time kept, hidden from lists, name free again) — domain rule "nothing in use is deleted"; orders will reference tables
- Closed locations take no new tables (400 `table.location_closed`); their tables stay listed
- Tables are listed per location only; no organization-wide list — every screen works at one location
- No audit entries — tables are not money, roles, permissions, settings or status
