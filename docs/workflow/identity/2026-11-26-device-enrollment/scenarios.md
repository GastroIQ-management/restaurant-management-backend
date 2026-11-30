# Scenarios: Enroll a shared tablet to one location

**Plan:** docs/workflow/identity/2026-11-26-device-enrollment/plan.md (made from a request, no spec.md)
**Coverage:** 29 scenarios — 6 happy · 3 edge · 6 failure · 14 security · 0 guard (above the M budget of 25: the High-risk credential and cross-tenant cases of a move each need a test, decided in auto mode after the test-reviewer's findings)

Unit tests (SQLite) hold the rules of the service; Web.Tests (PostgreSQL) hold what is HTTP- or grid-specific.
Matrix rows: Identity T229-T257, Shared SH178 (all ❌ until implemented).

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | Enrolling a tablet answers a long random token once and stores only its fingerprint | `EnrollAsync_ValidRequest_AnswersTheTokenOnceAndStoresOnlyItsFingerprint` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceEnrollTests.cs` |
| 2 | T1 | Security | A pass bound to one location cannot enroll a tablet, even at its own location | `EnrollAsync_PassBoundToALocation_Refuses403AndStoresNothing` | `.../DeviceServiceEnrollTests.cs` |
| 3 | T1 | Failure | A location that does not exist or belongs to another organization answers "location not found" | `EnrollAsync_LocationUnknownOrOfAnotherOrganization_Refuses404AndStoresNothing` | `.../DeviceServiceEnrollTests.cs` |
| 4 | T1 | Failure | A closed location cannot get a tablet | `EnrollAsync_ClosedLocation_Refuses400AndStoresNothing` | `.../DeviceServiceEnrollTests.cs` |
| 5 | T1 | Happy | The Owner enrolls a tablet and gets 200 with the token; only the fingerprint and the enrolling user are stored | `Enroll_OwnerAtBatel_Returns200WithTheTokenAndStoresOnlyItsFingerprint` | `tests/RestaurantManagement.Web.Tests/Identity/DeviceEnrollEndpointTests.cs` |
| 6 | T1 | Security | One audit entry per enrollment, never holding the token | `Enroll_OwnerAtBatel_WritesOneAuditEntryThatNeverHoldsTheToken` | `.../DeviceEnrollEndpointTests.cs` |
| 7 | T1 | Security | Manager, Cashier, Waiter and Kitchen (Locations Read only) get 403 on enrolling | `Enroll_CallerWithLocationsReadOnly_ReturnsForbiddenAndStoresNothing` | `.../DeviceEnrollEndpointTests.cs` |
| 8 | T1 | Edge | An Admin who manages Locations at Batel only can enroll at Batel but not at Mercado Municipal | `Enroll_AdminWithLocationsManageAtBatelOnly_EnrollsAtBatelButNotAtMercado` | `.../DeviceEnrollEndpointTests.cs` |
| 9 | T1 | Security | Another organization's location answers 404 and nothing is stored anywhere | `Enroll_LocationOfAnotherOrganization_Returns404LocationNotFoundAndStoresNothing` | `.../DeviceEnrollEndpointTests.cs` |
| 10 | T1 | Failure | Reusing a client ID answers 409 and keeps the first tablet | `Enroll_IdAlreadyUsed_Returns409IdAlreadyUsedAndKeepsOneDevice` | `.../DeviceEnrollEndpointTests.cs` |
| 11 | T1 | Security | An Idempotency-Key on the enrollment stores no replay row (it would keep the token) | `Enroll_RequestWithAnIdempotencyKey_StoresNoIdempotencyRow` | `.../DeviceSecretEndpointTests.cs` |
| 12 | T1/T2 | Security | A pass bound to Batel (even with Manage there) gets 403 on enroll, list, move and remove | `DeviceRoutes_PassBoundToBatelEvenWithManageThere_ReturnForbidden` | `.../DeviceSecretEndpointTests.cs` |
| 13 | T1 | Happy | The Owner lists tablets of two locations; no token or fingerprint is shown | `List_OwnerWithTabletsAtTwoLocations_ReturnsBothAndNeverATokenOrFingerprint` | `.../DeviceListEndpointTests.cs` |
| 14 | T1 | Security | A Waiter with Locations Read at Batel only sees only Batel's tablets | `List_WaiterWithLocationsReadAtBatelOnly_ReturnsOnlyTheTabletsAtBatel` | `.../DeviceListEndpointTests.cs` |
| 15 | T1 | Security | Another organization's tablets are never listed | `List_AnotherOrganizationHasATablet_NeverListsIt` | `.../DeviceListEndpointTests.cs` |
| 16 | T2 | Edge | A revoked tablet disappears from the list | `List_RevokedTablet_IsNotListed` | `.../DeviceListEndpointTests.cs` |
| 17 | T2 | Happy | The Owner moves a tablet; answer has no token; one audit entry | `Move_OwnerMovesATabletToMercado_Returns200WithoutATokenAndWritesOneAuditEntry` | `.../DeviceMoveEndpointTests.cs` |
| 18 | T2 | Security | Manage at only the old or only the new location: 403 and the tablet stays | `Move_AdminWithManageAtOnlyOneOfTheTwoLocations_ReturnsForbiddenAndTheTabletStays` | `.../DeviceMoveEndpointTests.cs` |
| 19 | T2 | Security | Moving another organization's tablet answers 404 and changes nothing | `Move_TabletOfAnotherOrganization_Returns404AndTheTabletIsUnchanged` | `.../DeviceMoveEndpointTests.cs` |
| 20 | T2 | Edge | A caller without Manage who asks about a missing tablet gets 404, not 403 | `Move_CallerWithoutManageAsksAboutAnUnknownTablet_Returns404NotForbidden` | `.../DeviceMoveEndpointTests.cs` |
| 21 | T2 | Happy | The Owner removes a tablet: 204, row kept with revoked time, one audit entry | `Revoke_OwnerRemovesATablet_Returns204KeepsTheRowWithItsRevokedTimeAndWritesOneAuditEntry` | `.../DeviceRevokeEndpointTests.cs` |
| 22 | T2 | Failure | Removing an already revoked tablet answers 404 and adds no audit entry | `Revoke_TabletAlreadyRevoked_Returns404` | `.../DeviceRevokeEndpointTests.cs` |
| 23 | T2 | Security | Removing another organization's tablet answers 404; it stays active | `Revoke_TabletOfAnotherOrganization_Returns404AndTheTabletStaysActive` | `.../DeviceRevokeEndpointTests.cs` |
| 24 | T2 | Security | A Waiter (Locations Read) gets 403 on removing a tablet; it stays active | `Revoke_WaiterWithLocationsReadOnly_ReturnsForbiddenAndTheTabletStaysActive` | `.../DeviceRevokeEndpointTests.cs` |
| 25 | T1/T2 | Happy | The three device actions are part of the fixed audit action list | `All_FixedListOfAuditedActions_ContainsTheDeviceActions` | `tests/RestaurantManagement.Shared.Tests/Auth/AuditActionsDeviceTests.cs` |
| 26 | T2 | Security | Moving a tablet to another organization's location answers 404 and the tablet stays | `Move_ToALocationOfAnotherOrganization_Returns404LocationNotFoundAndTheTabletStays` | `.../DeviceMoveEndpointTests.cs` |
| 27 | T2 | Failure | Moving a tablet to a closed location answers 400 and the tablet stays | `MoveAsync_NewLocationIsClosed_Refuses400AndTheTabletStays` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceMoveTests.cs` |
| 28 | T2 | Security | An Admin who manages only Batel cannot remove a tablet at Mercado Municipal | `Revoke_AdminWithManageAtBatelOnlyRemovesATabletAtMercado_ReturnsForbiddenAndTheTabletStaysActive` | `.../DeviceRevokeEndpointTests.cs` |
| 29 | T1 | Failure | A tablet name of only blanks is refused with 400 | `Enroll_NameOnlyBlanks_Returns400AndStoresNothing` | `.../DeviceEnrollEndpointTests.cs` |
| 30 | T1 | Failure | A tablet name over 100 characters is refused with 400 and nothing is stored | `Enroll_NameOver100Characters_Returns400AndStoresNothing` | `.../DeviceEnrollNameLengthEndpointTests.cs` |

## Spec Outcome coverage
No spec.md; the Outcome is request item #7 (part 3 of 5): "a tablet is tied to one location", with switch location and removal.
| Outcome | Scenarios |
|---|---|
| #7 a manager enrolls a tablet to one location and gets its token once | 1-12, 29 |
| #7 devices are listed, never with a token, only where the caller may read | 13-16 |
| #7 switch location (Manage at both locations) | 17-20, 26, 27 |
| #7 remove a lost tablet (revoke) | 21-24, 28 |
| #7 access changes are audited | 6, 17, 21, 25 |

## Existing tests updated
| Test | Change | Why |
|---|---|---|
| `tests/RestaurantManagement.Web.Tests/Web/ChangeTrackingCoverageTests.cs` (W37) | `Device` added to the written list of tenant entities that are not synced | The new `Device` tenant entity must be on the list or change tracked; the test would fail once the entity is mapped |
| `tests/RestaurantManagement.Web.Tests/Web/IdempotencyKeyWiringTests.cs` (WD13, WD14) | New list `SecretWrites` (`/api/v1/devices`, plus the two PIN routes) is left out of the "signed-in writes show the header" check and counted with the "no header" group | The enroll action ignores the idempotency key (its answer holds a secret). WD13 was already failing for the two PIN routes (earlier plan); it now passes |

## Read closely before approving
- #12 (T240): one test covers four routes. It asserts 403 `access.denied` before any lookup, using an unknown device ID.
- #20 (T248): fixes the order "404 before 403" and the code `device.not_found`, which the plan does not name.
- #18 (T246) with #26 and #27: this is where the cross-tenant and closed-location risk of a move sits.

## Assumptions
- Error code `device.not_found` (404) for a missing, revoked or foreign device — the plan only says 404.
- The bound-pass refusal also covers list, move and remove (plan text names enroll and "devices are managed by password sessions only").
- Listing: the Owner sees every location; others see tablets at locations where they hold Locations Read or more. Closed locations are not filtered from the list.
- Tests seed devices only through the endpoints (no direct row inserts), because `Device` is not in the database model until the implementer adds the `DbSet` and migration. Reading rows back goes through `Set<Device>()` after the call.
- Name: only a blank name is tested (#29, 400); the maximum length (100) is covered by #30 (added in the review fix round). A name of exactly "" is already refused by the `[Required]` stub attribute.
- A move to the device's current location now returns the device with no save and no audit entry (review fix); not tested.
- Unit-test failures show "should throw BusinessException but threw NotImplementedException" (stub), a failed assertion for the right reason.
- The only change outside stubs in `src/` is the one-line `IDeviceService` registration in `Program.cs`, needed so the stub controller answers 500 instead of failing DI (without it the 404 scenarios would pass wrongly).
