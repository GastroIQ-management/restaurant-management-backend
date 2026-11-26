# Plan: Tables area in the access grid and role presets

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (tables)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — role and permission change: a new area in every grid and preset
**Kind:** Feature — members get a Tables level per location; new organizations' presets fill it

## Summary
2 tasks in 2 batches. Adds the Tables area to the access grid (None, Read or Manage per
location) and default levels to the five role presets of new organizations. Payment methods
reuse the existing Cashier area, so they need no new area. Depends on slice
`2026-11-26-tables-and-payments-module-docs`; used by `2026-11-26-location-tables`. Access data
is never offline: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Tables area in the Shared grid | B1 | P1 | — | #8 |
| 2 | T2 | Tables levels in the default role presets | B2 | P1 | T1 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Role and permission change: new access area |
| T2 | — | — | Role and permission change: preset levels |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Tables area in the Shared grid
- [ ] T2 — Tables levels in the default role presets

## Assumptions
- Preset levels for Tables: Admin Manage, Manager Manage, Cashier Read, Waiter Read, Kitchen Read — managers lay out the floor, everyone serving needs to see it
- Payment methods use the Cashier area (Read to see, Manage to change) instead of a new area — the area exists unused, and Admin and Cashier already hold Manage in it
- Existing organizations' presets and grids are not backfilled — not launched, no real data
- The new enum value goes last and is stored as text, so no stored cell changes meaning
