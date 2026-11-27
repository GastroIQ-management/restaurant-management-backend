# Plan: Setup progress for the Done-screen checklist

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 8   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new Shared contract read across modules
**Kind:** Feature — the dashboard shows which next steps are done

## Summary
2 tasks in 2 batches. `GET api/v1/organizations/setup-progress` answers `onboardingCompletedAt`
and the checklist steps, each `{ key, done }`. Each module reports its own step through a new
Shared contract, `ISetupStepSource`, so Organization never reads another module's data. This
slice adds the contract, the endpoint and the `menu` step; `tables`, `paymentMethods` and
`staffPins` come in slice `2026-11-26-setup-progress-steps`. Depends on slice
`2026-11-26-onboarding-completed`. Read-only and online: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Setup step contract and the progress endpoint | B1 | P1 | — | #8 |
| 2 | T2 | Menu step | B2 | P1 | T1 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New Shared contract; new relations Organization uses Menu, Tables, Payments, Identity (context map `Through` column) |
| T2 | — | — | Menu answers about the token organization only |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Setup step contract and the progress endpoint
- [x] T2 — Menu step

## Assumptions
- Only the Owner reads setup progress — the checklist guides the person who set the business up
- Step order is fixed by each source's position (menu, tables, paymentMethods, staffPins); a step is shown as soon as its module reports it
- `menu` is done when the organization has at least one menu
- Each source answers a yes or no for the token organization through its own query filters; no source uses `IgnoreQueryFilters`
