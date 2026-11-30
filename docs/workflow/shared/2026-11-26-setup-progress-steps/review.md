# Review: Tables, payment methods and staff PIN steps in setup progress

**Verdict:** Fix first — the new Organization-to-Identity relation (the `staffPins` setup step) has no row in the context map
**Build:** pass (0 errors, 6 existing warnings)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Reviewed commits `4a1449a..ca56b15` only (this branch also holds other plans). In scope: T3 (`staffPins`).
T1 (`tables`) and T2 (`paymentMethods`) are out of scope by user decision (plan.md, "Scope change").

## Fix first
| # | File:line | Problem | Change |
|---|---|---|---|
| 1 | docs/workflow/context-map.md:23 | T3 adds a new relation. Organization's setup checklist now asks Identity whether every staff member has a PIN, through `ISetupStepSource`. The context map lists only the Organization-to-Menu `menu` step. The batch file B3 "Files" row also leaves out `context-map.md` (planner gap) | Below line 23, add: `\| Organization \| Identity \| Whether every staff member of the organization has a PIN (the "staffPins" setup step) \| The Owner's setup checklist shows whether staff can sign in on tablets without Organization reading memberships \| `ISetupStepSource` \|`. Add `change docs/workflow/context-map.md` to the T3 Files row in `batches/B3.md` |

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Services/Pins/StaffPinsSetupStep.cs:23-25 | Each setup-progress read sends two database queries (any staff, then any staff without a PIN). This is correct, and the cost is small today | Optional: leave as is. A single query is only needed if the checklist is polled often |

## Check before merging
- `StaffPinsSetupStep.IsDoneAsync`: Identity has no tenant query filter, so the explicit `OrganizationId == organizationId` is the only cross-organization guard. It reads only `PinHash == null` (presence), never the hash. Scenarios #4/#5 (rows T300) cover it.
- Product rule (plan Assumptions, scenarios "Read closely"): an organization with only the Owner keeps `staffPins` open forever. An Owner who works alone never sees a fully done checklist. This was approved at Gates 1 and 2; confirm it is still what the frontend expects.
- `Program.cs:347` adds the second `ISetupStepSource` registration. `SetupProgressService` sorts by `Order`, so `menu` (1) comes before `staffPins` (4). Scenario #7 fixes the order on a real PostgreSQL database.

## Decisions for you
None

## Pull request description
**Setup progress: report the staff PINs step**

The Owner's setup checklist (`GET api/v1/organizations/setup-progress`) now has a second step,
`staffPins`, after `menu`. It is done when the organization has at least one staff member (a
member who is not the Owner) and every staff member has a tablet PIN. The Owner needs no PIN.
With no staff yet, the step stays open.

What changed per module:
- Identity: `StaffPinsSetupStep` (key `staffPins`, order 4) implements the Shared
  `ISetupStepSource`. It counts only the token organization's memberships and reads only whether
  a PIN is set, never the PIN hash.
- Web: registers the step in `Program.cs`.
- Organization: no code change; the endpoint picks up every registered source.
- Security matrices: Identity T299, T300; Organization OR112 (all ✅).

Outcome delivered: request item #8, the "staff PINs" step only. Out of scope by user decision:
the `tables` step moves to the Tables plan `2026-11-26-location-tables`, and the
`paymentMethods` step is dropped with Payments. `staffPins` keeps order 4, so `tables`
(order 2) can be added before it later.

Risk: High in the plan (a Shared contract implemented across modules). Only Identity implements
it in this slice. No migration, no new package, no new endpoint.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
