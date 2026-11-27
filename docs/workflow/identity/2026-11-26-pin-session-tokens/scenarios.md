# Scenarios: Short sessions bound to a device's location

**Plan:** docs/workflow/identity/2026-11-26-pin-session-tokens/plan.md
**Coverage:** 32 scenarios — 14 happy · 2 edge · 10 failure · 3 security · 3 guard

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | A PIN session starts on a tablet: its refresh token remembers the tablet and its location and ends 30 minutes after sign-in | `IssuePinSessionAsync_NewSignIn_StoresDeviceAndLocationAndEndsIn30Minutes` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 2 | T1 | Failure | A PIN session unused for 31 minutes cannot be renewed and is not revoked | `RotateAsync_PinSessionIdleFor31Minutes_ReturnsNullWithoutRevokingIt` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 3 | T1 | Failure | A PIN session more than 12 hours after sign-in cannot be renewed, even if its token has not expired | `RotateAsync_PinSessionStarted12HoursAndOneMinuteAgoWithUnexpiredToken_ReturnsNullWithoutRevokingIt` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 4 | T1 | Happy | A PIN session renewed after 29 idle minutes keeps its tablet, location and sign-in time and lasts 30 more minutes | `RotateAsync_PinSessionIdleFor29Minutes_KeepsLocationAndDeviceAndRenewsFor30Minutes` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 5 | T1 | Edge | A PIN session renewed 11 hours 59 minutes after sign-in ends exactly at 12 hours, not 30 minutes later | `RotateAsync_PinSessionStarted11Hours59MinutesAgo_ReplacementEndsAtTwelveHoursAfterSignIn` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 6 | T1 | Guard | A password session idle for 31 minutes still renews and has no location | `RotateAsync_PasswordSessionIdleFor31Minutes_StillRotatesAndKeepsNoLocation` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 7 | T2 | Happy | Revoking a tablet ends every session started on it and no other (other tablet and password sessions stay) | `RevokeForDeviceAsync_TwoTabletsAndAPasswordSession_RevokesOnlyThatTabletsActiveTokens` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 8 | T2 | Happy | A PIN change ends the member's PIN sessions in that organization and keeps their password session | `RevokePinSessionsAsync_MemberWithPinAndPasswordSessions_RevokesOnlyThePinSessionsWithReason` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 9 | T2 | Security | A PIN change in one organization leaves another member's and the same member's other-organization PIN sessions active | `RevokePinSessionsAsync_OtherMemberAndOtherOrganization_LeavesTheirPinSessionsActive` | `tests/RestaurantManagement.Modules.Identity.Tests/RefreshTokenServicePinSessionTests.cs` |
| 10 | T1 | Failure | Starting a PIN session for a deactivated person is refused and stores nothing | `StartPinSessionAsync_DeactivatedUser_ThrowsInvalidSessionAndStoresNoToken` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 11 | T1 | Failure | Renewing a PIN session whose tablet was removed is refused and leaves no active token | `RefreshTokenAsync_PinSessionOnARevokedTablet_ThrowsInvalidSessionAndLeavesNoActiveToken` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 12 | T1 | Failure | Renewing a PIN session whose tablet now sits at another location is refused | `RefreshTokenAsync_PinSessionOnATabletNowAtAnotherLocation_ThrowsInvalidSession` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 13 | T1 | Failure | Renewing a PIN session of a member who no longer has a PIN is refused | `RefreshTokenAsync_PinSessionOfAMemberWhoNoLongerHasAPin_ThrowsInvalidSession` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 14 | T1 | Failure | Choosing another organization with a PIN session is refused and the session stays as it was | `SelectOrganizationAsync_PinSession_ThrowsInvalidSessionAndKeepsTheSessionAsItWas` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 15 | T1 | Happy | A PIN session for a member of two organizations carries the tablet's organization and location, and ends in 30 minutes | `StartPinSessionAsync_MemberOfTwoOrganizations_TokenCarriesThatOrganizationAndTheTabletsLocation` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 16 | T1 | Happy | Renewing a PIN session keeps the organization and the location in the new access token and refresh token | `RefreshTokenAsync_PinSession_NewTokensKeepOrganizationAndLocation` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 17 | T1 | Guard | Renewing a password session gives no location in the token or the answer | `RefreshTokenAsync_PasswordSession_TokenHasNoLocationClaimAndAnswerNoLocation` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServicePinSessionTests.cs` |
| 18 | T2 | Happy | Moving a tablet ends every session started on it and keeps other tablets' sessions | `MoveAsync_TabletWithPinSessions_RevokesEverySessionStartedOnItAndKeepsOtherTablets` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceSessionTests.cs` |
| 19 | T2 | Edge | Moving a tablet to the location it is already at ends no session | `MoveAsync_TabletMovedToItsOwnLocation_RevokesNothing` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceSessionTests.cs` |
| 20 | T2 | Happy | Removing a tablet ends every session started on it and keeps other tablets' sessions | `RevokeAsync_TabletWithPinSessions_RevokesEverySessionStartedOnItAndKeepsOtherTablets` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceSessionTests.cs` |
| 21 | T2 | Failure | Removing a tablet that does not exist is refused and ends no session | `RevokeAsync_UnknownTablet_RefusesAndRevokesNoSession` | `tests/RestaurantManagement.Modules.Identity.Tests/DeviceServiceSessionTests.cs` |
| 22 | T2 | Failure | Setting one's own PIN with a wrong password is refused and ends no session | `SetOwnAsync_WrongCurrentPassword_RefusesAndLeavesThePinSessionActive` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberPinServiceSessionTests.cs` |
| 23 | T2 | Failure | A manager's PIN change refused by the delegation rules ends no session | `SetAsync_RulesRefuse_LeavesThePinSessionActive` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberPinServiceSessionTests.cs` |
| 24 | T2 | Happy | Setting one's own PIN, or a manager setting or clearing it, ends the member's PIN sessions but not their password session (three cases) | `PinChange_OwnSetManagerSetOrManagerClear_RevokesThePinSessionsButNotThePasswordSession` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberPinServiceSessionTests.cs` |
| 25 | T2 | Security | A manager changing a PIN in Cantina leaves another member's and the same member's Trattoria PIN sessions active | `SetAsync_PinChangedInCantina_LeavesAnotherMembersAndTheSameMembersTrattoriaPinSessionsActive` | `tests/RestaurantManagement.Modules.Identity.Tests/MemberPinServiceSessionTests.cs` |
| 26 | T1 | Security | A PIN session reads its own location but a location of another organization answers 404 | `GetMenusByLocation_PinSessionAsksALocationOfAnotherOrganization_Returns404` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionEndpointTests.cs` |
| 27 | T1 | Happy | Over HTTP a PIN session renews: 200, location in the body, access token bound to it, refresh token only in the cookie | `Refresh_PinSessionCookie_Returns200WithTheLocationInTheBodyAndANewCookie` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionEndpointTests.cs` |
| 28 | T1 | Guard | Over HTTP a password session renews with no location in the body | `Refresh_PasswordSessionCookie_BodyHasNoLocationId` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionEndpointTests.cs` |
| 29 | T2 | Happy | After a tablet is moved, its PIN session gets 401 on renewal and the same member's session on another tablet still renews | `Refresh_TabletMovedToAnotherLocation_Returns401AndTheOtherTabletsSessionStillRenews` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionRevocationEndpointTests.cs` |
| 30 | T2 | Happy | After a tablet is removed, its PIN session gets 401 on renewal | `Refresh_TabletRemoved_Returns401` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionRevocationEndpointTests.cs` |
| 31 | T2 | Happy | After a manager sets or clears the member's PIN, the PIN session gets 401 and the password session still renews (two cases) | `Refresh_ManagerSetsOrClearsThePin_Returns401AndThePasswordSessionStillRenews` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionRevocationEndpointTests.cs` |
| 32 | T1 | Happy | The database stores a PIN session's tablet and location in two optional columns | `Migrate_CleanDatabase_RefreshTokensHasOptionalLocationAndDeviceColumns` | `tests/RestaurantManagement.Web.Tests/Identity/RefreshTokensPinColumnsTests.cs` |

## Spec Outcome coverage
There is no `spec.md`; the Outcome is request item 7 (part 4 of 5), named #7 in the plan.

| Outcome | Scenarios |
|---|---|
| #7 A short session for that location only: issued with the device's location, renewed with the same location, ending after 30 idle minutes or 12 hours, and cut off when the device or the PIN changes | 1-32 (T1: 1-6, 10-17, 26-28, 32; T2: 7-9, 18-25, 29-31) |

## Existing tests updated
No existing test changed what it asserts. Three test setups only gained the new `IRefreshTokenService` constructor argument of `DeviceService` and `MemberPinService`:
- `tests/RestaurantManagement.Modules.Identity.Tests/DeviceTestSupport.cs` (optional `refreshTokens` argument, a substitute by default)
- `tests/RestaurantManagement.Modules.Identity.Tests/MemberPinTestSupport.cs` (same)
- `tests/RestaurantManagement.Modules.Identity.Tests/MemberRulesLocationBoundTests.cs` (one direct `new MemberPinService(...)`, now passes a substitute)

All other existing tests build `RefreshTokenService` with two arguments and keep compiling because the new constructor parameters are optional.

## Read closely before approving
- Scenarios 3 and 5: the 12-hour cap. The replacement token must end at sign-in plus 12h, not now plus 30 minutes.
- Scenario 14: select-organization with a PIN session must refuse without rotating.
- Scenarios 9 and 25: a PIN change must not end sessions of another member or of another organization.
- Scenarios 11-13: the renewal must read the live device and PIN rows.

## Assumptions / decisions
All taken as recommended; none left for the user.
- Plan size treated as L (two high-risk auth tasks across tokens, devices and PINs): 32 scenarios, under the cap of 40.
- No `spec.md` exists, so the plan's Expected result fields are the contract.
- New API names chosen by the tester (stubs in `src/`): `ISessionService.StartPinSessionAsync(userId, organizationId, locationId, deviceId, client)`; `IRefreshTokenService.IssuePinSessionAsync(...)`, `RevokeForDeviceAsync(deviceId, reason)`, `RevokePinSessionsAsync(userId, organizationId, reason)`; `RefreshToken.ReasonDeviceChanged` and `ReasonPinChanged`; `IssuedRefreshToken.LocationId`/`DeviceId`; `AuthResponse.LocationId`.
- A PIN session is a refresh token with a `DeviceId`; `LocationId` and `DeviceId` are always set together.
- PIN limits (30 idle minutes, 12 hours) live in `SecurityOptions` as the plan says (`PinSessionInactivityMinutes`, `PinSessionAbsoluteHours`), with those defaults and no `appsettings.json` entry.
- `RefreshTokenService` gets two optional trailing constructor parameters (`IOptions<SecurityOptions>`, `TimeProvider`) so the clock is testable and about 35 existing call sites stay unchanged.
- "The member no longer has the PIN the session started with" is tested as "the member has no PIN now": no PIN version is stored on the session, so changing to another PIN is covered by the revocation on change (scenarios 22-25), not by the renewal check.
- Test-reviewer fix: scenario 3 now uses the real clock so it fails until the 12-hour check exists. Step 6 of the T1 guide uses a new read method `IsPinSessionAsync` (decision, not a flag).
- Choosing another organization with a PIN session answers 401 invalid session and leaves the PIN session untouched (nothing rotated, nothing issued).
- Moving a tablet to the location it is already at revokes nothing; a refused move, removal or PIN change revokes nothing.
- The revoke reason `pin_changed` also applies when a manager clears the PIN; the plan names set and clear together.
- Nothing calls `StartPinSessionAsync` over HTTP yet, so the Web tests start the session through the real session service (the factory's substitute is replaced, as `NativeAppSessionEndpointTests` does) and use the real refresh endpoint.
- Each rule is tested at one level: limits and revocation rules in module unit tests on SQLite; Web.Tests only prove the HTTP answer (401 code, cookie, body shape, cross-tenant 404) and the migration column.
- The stub marks `RefreshToken.LocationId` and `DeviceId` as `[NotMapped]` so the model matches the database until the implementer adds the migration; without it every existing refresh-token query would fail. Tests that store those fields fail until the attributes are removed.
- `IdentityDbContext` has no tenant query filter, so renewal can read devices without a token organization; no `IgnoreQueryFilters` place is added to the root CLAUDE.md list.
- Matrix rows added to `docs/security/identity-matrix.md`: L45-L46, F21-F33, S18, T258-T272, D36 (guards F26, F31, F33 are already passing).
- No new test project or fixture; helper files added: `PinSessionTestSupport.cs` (unit) and `PinSessionWebSupport.cs` (Web).
