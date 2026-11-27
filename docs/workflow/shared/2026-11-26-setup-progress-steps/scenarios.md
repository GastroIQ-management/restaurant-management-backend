# Scenarios: Staff PINs step in setup progress

**Plan:** docs/workflow/shared/2026-11-26-setup-progress-steps/plan.md
**Coverage:** 8 scenarios — 2 happy · 2 edge · 2 failure · 2 security · 0 guard

Scope: only T3 (`staffPins`). T1 and T2 are out of scope (plan "Scope change"); no scenarios for them.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T3 | Edge | An organization with only the Owner (no staff) keeps the step open | `IsDoneAsync_OnlyTheOwnerHasAMembership_ReturnsFalse` | `tests/RestaurantManagement.Modules.Identity.Tests/StaffPinsSetupStepTests.cs` |
| 2 | T3 | Failure | One staff member without a PIN keeps the step open | `IsDoneAsync_OneStaffMemberHasNoPin_ReturnsFalse` | same |
| 3 | T3 | Happy | Every staff member has a PIN (Owner has none): step done | `IsDoneAsync_EveryStaffMemberHasAPinAndTheOwnerHasNone_ReturnsTrue` | same |
| 4 | T3 | Security | A PIN the staff member holds in another organization does not count | `IsDoneAsync_StaffMemberHasAPinOnlyInAnotherOrganization_ReturnsFalse` | same |
| 5 | T3 | Security | Staff without PINs in another organization do not block this one | `IsDoneAsync_StaffOfAnotherOrganizationHaveNoPins_DoNotBlockTheStep` | same |
| 6 | T3 | Edge | The step is named `staffPins` and sits at position 4 | `KeyAndOrder_StaffPinsStep_AreStaffPinsAndFourth` | same |
| 7 | T3 | Failure | The Owner's checklist lists `menu` then `staffPins`, with `staffPins` not done while staff has no PIN | `GetSetupProgress_OwnerWithStaffWithoutPin_ListsMenuThenStaffPinsNotDone` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationSetupProgressStepsEndpointTests.cs` |
| 8 | T3 | Happy | The checklist shows `staffPins` done when every staff member has a PIN | `GetSetupProgress_OwnerWhenEveryStaffMemberHasAPin_ListsStaffPinsDone` | same |

## Spec Outcome coverage
No spec.md (plan from a request). Outcome #8 ("staff PINs" step): scenarios 1-8.

## Existing tests updated
None. Checked `OrganizationSetupProgressEndpointTests`, `MenuSetupStepEndpointTests`, `SetupProgressServiceTests` and `MenuSetupStepTests`: none asserts that `menu` is the only step (they read the `menu` step by key, or only check that `steps` is an array or use substituted sources), so they stay valid and pass.

## Matrices
Identity T299, T300; Organization OR112 (all ❌). The plan's DoD named T175/T176-style IDs only implicitly; T175-T298 were already taken, so the next free IDs are used.

## Read closely before approving
- #1/#3: "no staff keeps the step open, Owner needs no PIN". This comes from the plan Assumptions, not a spec. Confirm it is the product rule.
- #4/#5: tenant isolation. Identity has no query filter, so these two tests are the only guard against cross-organization leaks. Paolo (staff at Trattoria, no PIN) is seeded, so #5 is meaningful.
- #7/#8: the endpoint test fixes the order `menu` then `staffPins` and the Program.cs registration. #7 alone would pass with `return false`; #8 and the unit tests rule that out.

## Assumptions
- A membership with `IsOwner = false` is staff; Identity memberships have no removed/inactive flag, so every one counts.
- Endpoint scenarios are limited to the two HTTP-specific checks (order and wiring); the rules are unit tested only.
- Auto-approved run: recommended options taken, no open decisions.
