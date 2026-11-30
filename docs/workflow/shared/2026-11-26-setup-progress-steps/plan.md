# Plan: Tables, payment methods and staff PIN steps in setup progress

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 8   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — three modules implement a Shared contract that crosses module lines
**Kind:** Feature — the checklist reports every Done-screen step

## Scope change (2026-11-27)
Only T3 (`staffPins`) is built in this plan. T1 (`tables`) and T2 (`paymentMethods`) are out of
scope: Payments dropped by the user; the tables step moves to the Tables plan 2026-11-26-location-tables. The endpoint answer therefore lists `menu` then `staffPins`; `staffPins`
keeps order 4 so the `tables` step (order 2) slots in before it later.

## Summary
3 tasks in 3 batches, one per module. Tables, Payments and Identity each implement
`ISetupStepSource`, so `GET api/v1/organizations/setup-progress` reports `menu`, `tables`,
`paymentMethods` and `staffPins` as done or not. Depends on slices
`2026-11-26-setup-progress-endpoint`, `2026-11-26-location-tables`,
`2026-11-26-location-payment-methods` and `2026-11-26-member-pin`. Read-only: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Tables step — out of scope (see Scope change) | B1 | P1 | — | #8 |
| 2 | T2 | Payment methods step — out of scope (see Scope change) | B2 | P1 | — | #8 |
| 3 | T3 | Staff PINs step | B3 | P1 | — | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Answers about the token organization only |
| T2 | — | — | Answers about the token organization only |
| T3 | — | — | Reads PIN presence, never the PIN |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers: the `staffPins` step only)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- T1 — Tables step: out of scope (Payments dropped by the user; the tables step moves to the Tables plan 2026-11-26-location-tables)
- T2 — Payment methods step: out of scope (Payments dropped by the user; the tables step moves to the Tables plan 2026-11-26-location-tables)
- [x] T3 — Staff PINs step

## Assumptions
- Out of scope: `tables` (order 2) is done when the organization has at least one table not removed
- Out of scope: `paymentMethods` (order 3) is done when at least one location accepts at least one method
- `staffPins` (order 4) is done when the organization has at least one member who is not the Owner and every such member has a PIN — with no staff yet, the step stays open
- Each step answers for the whole organization, not per location — the checklist is one list for the Owner
