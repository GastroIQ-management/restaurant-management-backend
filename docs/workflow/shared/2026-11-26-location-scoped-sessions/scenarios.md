# Scenarios: Sessions limited to one location

**Plan:** docs/workflow/shared/2026-11-26-location-scoped-sessions/plan.md
**Coverage:** 15 scenarios (24 test cases) — 1 happy · 3 edge · 4 failure · 5 security · 2 guard

Rows marked Guard already pass and must keep passing. Scenario 13 (two tests) and scenarios 1 and 9 are the guards; #13 counts once.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Guard | A pass bound to Batel keeps the member's levels at Batel | `RequireAtLocationAsync_PassBoundToBatelAsksBatel_Passes` | `tests/RestaurantManagement.Shared.Tests/Auth/AccessGuardLocationBoundTests.cs` |
| 2 | T1 | Failure | A pass bound to Batel is refused another location, a set that includes it, and "every location" while another exists | `Require_PassBoundToBatelAsksBeyondBatel_IsRefused` | same |
| 3 | T1 | Edge | When Batel is the only location involved (a set of one, or the only non-closed location) the bound pass passes | `Require_PassBoundToBatelWhenBatelIsTheOnlyLocationInvolved_Passes` | same |
| 4 | T1 | Security | The Owner with a bound pass is refused Owner-only checks and gets no free access at Batel | `RequireOwnerAsync_OwnerWithPassBoundToBatel_IsRefused` | same |
| 5 | T1 | Edge | A member whose levels are all at other locations has no access at all on a bound pass | `RequireAnyAccessAsync_PassBoundToBatelAndCellsOnlyAtMercado_IsRefused` | same |
| 6 | T1 | Happy | No location header, or the bound location in it, selects the bound location | `InvokeAsync_PassBoundToBatelWithNoHeaderOrTheSameHeader_SelectsBatelAndContinues` | `tests/RestaurantManagement.Shared.Tests/Middleware/LocationAccessMiddlewareBoundTests.cs` |
| 7 | T1 | Security | A different location in the header (same organization or another) is refused with 403 `location.access_denied` | `InvokeAsync_PassBoundToBatelWithAnotherLocationHeader_ThrowsForbiddenAndStops` | same |
| 8 | T2 | Failure | Through the real endpoints a Batel pass is refused Mercado Municipal's menus, the same member with a normal pass is not | `GetMenusByLocation_PassBoundToBatelAsksMercadoMunicipal_ReturnsForbidden` | `tests/RestaurantManagement.Web.Tests/Shared/LocationBoundSessionEndpointTests.cs` |
| 9 | T2 | Guard | A Batel pass reads Batel's menus with no header or the Batel header | `GetMenusByLocation_PassBoundToBatelWithNoHeaderOrTheSameHeader_ReturnsOk` | same |
| 10 | T2 | Failure | A Batel pass sending the Mercado Municipal header gets 403 `location.access_denied` | `GetMenusByLocation_PassBoundToBatelSendsAnotherLocationHeader_ReturnsForbiddenWithLocationCode` | same |
| 11 | T2 | Failure | A Batel pass cannot list menus "of every location", though the member holds Read at two | `GetMenus_PassBoundToBatelAndMemberHoldsLevelsAtTwoLocations_ReturnsForbidden` | same |
| 12 | T2 | Security | The Owner with a Batel pass cannot edit the organization | `EditOrganization_OwnerWithPassBoundToBatel_ReturnsForbidden` | same |
| 13 | T2 | Guard | Cross-tenant: a Batel pass asking another organization's location by ID gets 404 (path) and 403 `location.access_denied` with nothing returned (header) | `GetMenusByLocation_PassBoundToBatelAsksAnotherOrganizationsLocation_ReturnsNotFound`, `GetMenusByLocation_PassBoundToBatelSendsAnotherOrganizationsLocationHeader_ReturnsForbiddenAndNothingOfIt` | same |
| 14 | T2 | Security | A location claim that is not an ID (text or empty) is rejected with 401 and never turns into an unrestricted pass | `GetMenus_OwnerWithLocationClaimThatIsNotAnId_IsRejectedAsUnauthorized` | same |
| 15 | T2 | Edge | A pass bound to another organization's location, to an unknown location or to the empty ID gets 403 and no data | `GetMenusByLocation_PassBoundToAnotherOrganizationsOrUnknownLocation_ReturnsForbiddenAndNoData` | same |

## Spec Outcome coverage
No spec exists (source: request of 2026-11-26, item 7). Outcome #7 "a tablet session can act at its own location only" is covered by scenarios 1-15.

| Outcome | Scenarios |
|---|---|
| #7 a bound session acts at its own location only | 1-15 |

## Existing tests updated
None. No existing test class implements `ICurrentUser` (all use `Substitute.For`), and tokens without the claim behave as before. Test helper `TestAccessTokens.CreateWithSubject` gained an optional claim argument; existing callers are unchanged.

## Read closely before approving
- #14 / SH175. The tester picked "malformed claim means the request fails". If you want it to count as no claim instead, the test and plan change. The exact status is pinned: 401 (token rejected). The existing malformed `org_id` test only checks the value is null, so it gave no status; 401 was the decision taken by the main session.
- #4 / SH164 and #12 / SH172. The Owner with a bound pass is refused everything Owner-only, and also refused ordinary Read at Batel ("no stored cells, flag ignored"). This means an Owner on a tablet pass has no access at all unless they hold stored cells. Confirmed intent (plan assumption: the Owner flag counts as false).
- #2 / #11. "Every location" is refused while another non-closed location exists, even when the member holds Read at two locations. This is the widest behaviour change for list endpoints such as /api/v1/menus. Confirmed intent (plan assumption).

## Assumptions
- Tests that need no new behaviour (#1, #9, #13, the Batel-header case of #6, the Centro case of #7) pass before the change and are Guards.
- B2 Expected result says another organization's location gives 404; its DoD says 403 for the header. Both hold: path 404, header 403 (existing SH59 behaviour).
- Menu endpoints (`/api/v1/menus`, `/menus/location/{id}`) and `PUT /api/v1/organizations/edit` stand in for the guard's checks end to end; no new endpoint is needed.
- The empty ID (all zeros) in `loc_id` is a valid ID, so it is covered by #15 (no access), not #14.
- Matrix rows SH161-SH176 were added; SH161, SH163, SH169, SH173, SH174 are already ✅ (guards), the rest ❌ until built.
