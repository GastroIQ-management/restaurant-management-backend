# Plan: Payment methods each location accepts

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (payment methods)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — new module's first table, endpoints on tenant data
**Kind:** Feature — the owner or a cashier chooses which payment methods a location accepts

## Summary
2 tasks in 2 batches. Each location has one set of accepted methods from a fixed list: cash,
credit card, debit card and Pix (Brazilian instant payment, only for organizations selling in
BRL, the Brazilian real). The currency is the organization's and is returned, never stored here.
Reading needs Cashier Read at the location, changing Cashier Manage; the Owner is unrestricted.
Ends with the offline task. Depends on slices `2026-11-26-payments-module-setup` and
`2026-11-26-tables-and-payments-module-docs`.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Read and set a location's accepted payment methods | B1 | P1 | — | #8 |
| 2 | T2 | Make payment methods offline-capable | B2 | P2 | T1 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New module endpoints on tenant data; reads organization currency through `IOrganizationLookup` (context map relation from slice `2026-11-26-tables-and-payments-module-docs`) |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Read and set a location's accepted payment methods
- [ ] T2 — Make payment methods offline-capable

## Assumptions
- Shape: per location only, from a fixed list (`Cash`, `CreditCard`, `DebitCard`, `Pix`) — simplest shape that answers "what does this location accept"; an organization-wide list can be added later without breaking this one
- Access: the existing Cashier area (Read to see, Manage to change), so the Admin and Cashier presets can set it and Waiters cannot
- Pix sent by a USD or CAD organization: 400 `payment_method.not_available_for_currency`
- Changes are audited (`location.payment_methods_changed`, before and after lists) — they decide how money is taken
- No change feed: one small record per location that the app reads with GET when online; listed on the change-tracking coverage exclusions with that reason
