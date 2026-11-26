# Plan: Payments module setup

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (payment methods)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — new module, new test project and a Shared contract change
**Kind:** Setup — empty module wired into the host and one contract field, no endpoint yet; skips `/test`

## Summary
3 tasks in 3 batches. Creates `RestaurantManagement.Modules.Payments` with its DbContext
(idempotency keys, version tokens, tenant query filters), an initial migration and its host
registration; the `RestaurantManagement.Modules.Payments.Tests` project; and adds the currency
to the organization summary other modules read, so Payments can allow Pix (Brazilian instant
payment) for BRL (Brazilian real) organizations only. Depends on slice
`2026-11-26-tables-and-payments-module-docs`. Payment methods come in
`2026-11-26-location-payment-methods`.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Payments project, DbContext and host registration | B1 | P1 | — | #8 |
| 2 | T2 | Payments test project and test database | B2 | P1 | T1 | #8 |
| 3 | T3 | Currency in the organization summary contract | B3 | P1 | — | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — (same packages as Menu) | New module; tenant query filters from day one |
| T2 | — | — | New test project (testing skill: flagged) |
| T3 | — | — | Shared contract change (`OrganizationSummaryDto`) |

## Overall Definition of Done
- [ ] All tasks done; build passes; affected existing tests pass
- [ ] All Outcomes met (the request items this plan covers, as foundations)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Payments project, DbContext and host registration
- [ ] T2 — Payments test project and test database
- [ ] T3 — Currency in the organization summary contract

## Assumptions
- No module brief (step 0 skipped, as the user asked); the module copies the Menu module's layout and packages
- The initial migration holds only `payments_idempotency_keys`
- The currency travels as its code (BRL, USD, CAD) in the existing summary, not a new contract — one more field on a lookup that already returns name and active flag
