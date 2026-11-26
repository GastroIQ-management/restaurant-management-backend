# Plan: Tables module setup

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (tables)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — new module and new test project
**Kind:** Setup — empty module wired into the host, no endpoint yet; skips `/test`

## Summary
2 tasks in 2 batches. Creates `RestaurantManagement.Modules.Tables` with its DbContext
(idempotency keys, version tokens, tenant query filters), an initial migration, its
registration in the host with the audit and client-time interceptors, and the
`RestaurantManagement.Modules.Tables.Tests` project with its SQLite test database. Depends on
slice `2026-11-26-tables-and-payments-module-docs`. Tables come in `2026-11-26-location-tables`.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Tables project, DbContext and host registration | B1 | P1 | — | #8 |
| 2 | T2 | Tables test project and test database | B2 | P1 | T1 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — (same packages as Menu) | New module; tenant query filters from day one |
| T2 | — | — | New test project (testing skill: flagged) |

## Overall Definition of Done
- [ ] All tasks done; build passes; affected existing tests pass
- [ ] All Outcomes met (the request items this plan covers, as foundations)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Tables project, DbContext and host registration
- [ ] T2 — Tables test project and test database

## Assumptions
- No module brief (step 0 skipped, as the user asked); the module copies the Menu module's layout and packages
- The initial migration holds only `tables_idempotency_keys`; the tables table comes with its feature
- The entity class will be `DiningTable` (table `dining_tables`), so it never clashes with the module's namespace segment `Tables` (the Organization module's known naming trap)
