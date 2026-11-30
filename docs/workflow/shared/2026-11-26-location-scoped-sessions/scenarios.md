# Scenarios: Sessions limited to one location

**Plan:** docs/workflow/shared/2026-11-26-location-scoped-sessions/plan.md
**Coverage:** 26 scenarios (36 test cases) — 1 happy · 4 edge · 6 failure · 12 security · 4 guard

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
| 16 | T3 | Guard | A manager on a pass bound to Batel can grant at Batel | `RequireAsync_PassBoundToBatelManagerGrantsAtBatel_Passes` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberRulesLocationBoundTests.cs` |
| 17 | T3 | Security | The same manager is refused a grant at Mercado Municipal | `RequireAsync_PassBoundToBatelManagerGrantsAtMercado_Refuses403` | same |
| 18 | T3 | Security | The Owner on a bound pass is refused member access changes and invitations | `RequireAsync_OwnerWithPassBoundToBatelGrantsAtBatel_Refuses403` | same |
| 19 | T3 | Failure | A manager on a pass bound to one of two locations is refused a role edit | `RequireAsync_PassBoundToBatelManagerProposesRoleLevelsWhileMercadoIsOpen_Refuses403` | same |
| 20 | T3 | Guard | The same manager may edit a role when Batel is the only non-closed location | `RequireAsync_PassBoundToBatelManagerProposesRoleLevelsAndBatelIsTheOnlyLocation_Passes` | same |
| 21 | T3 | Security | The Owner on a bound pass is refused a role edit | `RequireAsync_OwnerWithPassBoundToBatelProposesRoleLevels_Refuses403` | same |
| 22 | T3 | Security | The Owner on a bound pass is refused setting the PIN of a member who works at no location | `SetAsync_OwnerWithPassBoundToBatelSetsThePinOfAMemberWhoWorksNowhere_Refuses403` | same |
| 23 | T4 | Security | A malformed location claim answers 401 with the same error code as a forged token | `GetMenus_LocationClaimThatIsNotAnId_AnswersLikeAForgedToken` | `tests/RestaurantManagement.Web.Tests/Shared/LocationBoundTokenAnswerTests.cs` |
| 24 | T3 | Security | A bound manager is refused changing a stored member's access or PIN at Mercado Municipal | `RequireAsync_PassBoundToBatelManagerChangesAStoredMemberAtMercado_Refuses403` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberRulesLocationBoundTargetTests.cs` |
| 25 | T3 | Security | The Owner on a bound pass is refused changing a stored member | `RequireAsync_OwnerWithPassBoundToBatelChangesAStoredMember_Refuses403` | same |
| 26 | T3 | Guard | The bound manager may change a stored member at Batel | `RequireAsync_PassBoundToBatelManagerChangesAStoredMemberAtBatel_Passes` | same |

## Spec Outcome coverage
No spec exists (source: request of 2026-11-26, item 7). Outcome #7 "a tablet session can act at its own location only" is covered by scenarios 1-26.

| Outcome | Scenarios |
|---|---|
| #7 a bound session acts at its own location only | 1-26 |

## Existing tests updated
None. No existing test class implements `ICurrentUser` (all use `Substitute.For`), and tokens without the claim behave as before. Test helper `TestAccessTokens.CreateWithSubject` gained an optional claim argument; existing callers are unchanged.

## Read closely before approving
- #14 / SH175. The tester picked "malformed claim means the request fails". If you want it to count as no claim instead, the test and plan change. The exact status is pinned: 401 (token rejected). The existing malformed `org_id` test only checks the value is null, so it gave no status; 401 was the decision taken by the main session.
- #4 / SH164 and #12 / SH172. The Owner with a bound pass is refused everything Owner-only, and also refused ordinary Read at Batel ("no stored cells, flag ignored"). This means an Owner on a tablet pass has no access at all unless they hold stored cells. Confirmed intent (plan assumption: the Owner flag counts as false).
- #2 / #11. "Every location" is refused while another non-closed location exists, even when the member holds Read at two locations. This is the widest behaviour change for list endpoints such as /api/v1/menus. Confirmed intent (plan assumption).

- #18 / #21 / #25 / T221, T224, T227, T225. The Owner on a bound pass is refused everything: no stored cells and the Owner flag is ignored. Confirmed intent: an Owner on a tablet pass has no access unless they hold stored cells at the bound location.
- #19 / T222. A bound manager's role edit is refused while another non-closed location exists, because roles are organization-wide (confirmed intent). Guard T223 holds the single-location case.
- #23 / SH177. Requires the same code as a forged token (and status). Either route in the guide satisfies it; the message text is not pinned.

## Review-fix scenarios (B3: T3 and T4)
- Existing tests updated for T3 and T4: none. Existing Identity tests use a substituted `ICurrentUser` whose `LocationId` is null, so they stay unchanged.
- Invitations are tested through `MemberDelegationRules.RequireAsync(null, grants)`, the rule they call.
- T4 picks the review's "answer exactly like a forged token" option (code `auth.invalid_token`, decision taken by the main session's option A, recommended). The existing scenario #14 (401 only) is unchanged.
- #22 covers only the PIN rule for a member who works nowhere (delegation rules substituted); the stored-target path of the delegation rules is covered by #24-#26. A narrowing of only the no-target path would fail #24 and #25.
- #16, #20 and #26 are guards (pass today); #17, #18, #19, #21, #22, #23 fail until T3 and T4 are built.
- Matrix rows: T219-T228 in identity-matrix.md, SH177 in shared-matrix.md.

## Assumptions
- Tests that need no new behaviour (#1, #9, #13, the Batel-header case of #6, the Centro case of #7) pass before the change and are Guards.
- B2 Expected result says another organization's location gives 404; its DoD says 403 for the header. Both hold: path 404, header 403 (existing SH59 behaviour).
- Menu endpoints (`/api/v1/menus`, `/menus/location/{id}`) and `PUT /api/v1/organizations/edit` stand in for the guard's checks end to end; no new endpoint is needed.
- The empty ID (all zeros) in `loc_id` is a valid ID, so it is covered by #15 (no access), not #14.
- Matrix rows SH161-SH176 were added; SH161, SH163, SH169, SH173, SH174 are already ✅ (guards), the rest ❌ until built.
