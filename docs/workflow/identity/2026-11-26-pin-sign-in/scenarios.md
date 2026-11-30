# Scenarios: PIN sign-in on an enrolled tablet

**Plan:** docs/workflow/identity/2026-11-26-pin-sign-in/plan.md
**Coverage:** 31 scenarios (30 for the plan, 1 extra) — 5 happy · 7 edge · 11 failure · 7 security · 1 guard

Row IDs are in `docs/security/identity-matrix.md` (T273-T298, F34) and `docs/security/web-matrix.md` (W4). The plan is size M (25 scenarios or fewer); scenarios 27-29 close gaps the test-reviewer found, and 26 is the extra scope below.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Failure | A tablet sending no token to the members list is refused with `device.invalid`, and no name is shown | `Members_NoDeviceTokenHeader_Returns401DeviceInvalidAndNoNames` | `tests/RestaurantManagement.Web.Tests/Identity/PinSignInMembersEndpointTests.cs` |
| 2 | T1 | Failure | A missing, empty, unknown or removed tablet token cannot list members (four cases) | `ListMembersAsync_MissingUnknownOrRevokedDeviceToken_ThrowsDeviceInvalid` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceListTests.cs` |
| 3 | T1 | Edge | The Owner (even with a stored PIN), a member with no PIN, a member with no level at the tablet's location, a deactivated person and an unverified person are not listed | `ListMembersAsync_OwnerNoPinOtherLocationDeactivatedOrUnverified_AreNotListed` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceListTests.cs` |
| 4 | T1 | Security | A person in two organizations is listed once on each organization's tablet, and another organization's members are never listed | `ListMembersAsync_MemberOfTwoOrganizations_AnotherOrganizationsMembersAreNeverListed` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceListTests.cs` |
| 5 | T1 | Happy | The tablet at Batel lists its members as first name plus last initial, sorted, with the ID to sign in | `ListMembersAsync_TabletAtBatel_ListsQualifyingMembersSortedByFirstNameAndLastInitial` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceListTests.cs` |
| 6 | T1 | Happy | Listing members records the tablet's last seen time | `ListMembersAsync_ActiveTablet_RecordsItsLastSeenTimeAsNow` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceListTests.cs` |
| 7 | T1 | Happy | Over HTTP, with only the tablet token and no sign-in, the list answers 200 with location and members, and shows no email, phone or full last name | `Members_TabletTokenAndNoAccessToken_Returns200WithQualifyingMembersAndOnlyTheirIdAndDisplayName` | `tests/RestaurantManagement.Web.Tests/Identity/PinSignInMembersEndpointTests.cs` |
| 8 | T1+T2 | Failure | Past the `PinSignIn` limit, both the members list and the sign-in answer 429 (two cases) | `PinSignInEndpoint_RequestsOverTheLimit_Return429` | `tests/RestaurantManagement.Web.Tests/Identity/PinSignInRateLimitTests.cs` |
| 9 | T2 | Failure | Signing in with a missing, empty, unknown or removed tablet token is refused with `device.invalid` and starts no session (four cases) | `LoginAsync_MissingUnknownOrRevokedDeviceToken_ThrowsDeviceInvalidAndStartsNoSession` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLoginTests.cs` |
| 10 | T2 | Failure | An unknown member, a member with no PIN, a wrong PIN, a member with no level at the location, a deactivated and an unverified person all get the same `auth.invalid_pin` and no session (six cases) | `LoginAsync_UnknownNoPinWrongPinOtherLocationDeactivatedOrUnverified_ThrowsTheSameInvalidPinAndStartsNoSession` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLoginTests.cs` |
| 11 | T2 | Failure | The Owner cannot sign in with a PIN even if one is stored | `LoginAsync_OwnerWithAStoredPinAndTheRightPin_ThrowsInvalidPin` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLoginTests.cs` |
| 12 | T2 | Happy | The right PIN starts a PIN session for the tablet's organization, location and device | `LoginAsync_RightPin_StartsAPinSessionForTheTabletsOrganizationLocationAndDevice` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLoginTests.cs` |
| 13 | T2 | Failure | The fifth wrong PIN locks the member: the right PIN is then refused | `LoginAsync_FifthWrongPin_LocksTheMemberSoTheRightPinIsRefused` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 14 | T2 | Edge | Four wrong PINs then the right one signs in, and after a second round of four wrong PINs the right one signs in again (a success resets the count) | `LoginAsync_FourWrongPinsThenTheRightOneTwice_SignsInBothTimesBecauseASuccessResetsTheCount` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 15 | T2 | Edge | A member's lock is over after 15 minutes and the right PIN signs in | `LoginAsync_MemberLockExpiredAfterFifteenMinutes_SignsIn` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 16 | T2 | Edge | A wrong PIN during the lock is not counted, so the lock still ends 15 minutes after the fifth wrong PIN | `LoginAsync_WrongPinDuringTheLock_IsNotCountedSoTheLockStillEndsAfterFifteenMinutes` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 17 | T2 | Security | Twenty wrong PINs across members on one tablet lock it: another member's right PIN is refused | `LoginAsync_TwentyWrongPinsAcrossMembersOnOneTablet_RefusesEvenARightPinOfAnotherMember` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 18 | T2 | Security | A locked tablet does not affect another tablet of the same organization | `LoginAsync_TabletLockedByTwentyWrongPins_AnotherTabletStillSignsInAnyMember` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 19 | T2 | Security | A member locked on one tablet is also refused on another tablet | `LoginAsync_MemberLockedOnOneTablet_IsRefusedOnEveryOtherTabletToo` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 20 | T2 | Edge | Ten wrong PINs, then ten more 61 minutes later, do not lock the tablet (only the last 60 minutes count) | `LoginAsync_TenWrongPinsThenTenMoreAfterSixtyOneMinutes_DoesNotLockTheTablet` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 21 | T2 | Happy | Over HTTP, the right PIN answers 200 with the tablet's location, an access token for its organization and location, and the refresh token only in the cookie | `Login_RightPin_Returns200WithTheLocationATokenBoundToItAndTheRefreshTokenOnlyInTheCookie` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 22 | T2 | Failure | Over HTTP, an unknown member and a wrong PIN of a real member get the same 401 body | `Login_UnknownMemberAndWrongPinOfARealMember_Answer401WithTheSameBody` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 23 | T2 | Failure | On the real database, five wrong PINs lock the member (the right PIN is refused) and no refresh token is stored | `Login_FiveWrongPinsOnTheDatabase_RefusesTheRightPinAndStoresNoRefreshToken` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 24 | T2 | Security | On the real database, twenty wrong PINs lock the tablet but not another tablet | `Login_TwentyWrongPinsAcrossMembersOnTheDatabase_LocksThatTabletButNotTheOther` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 25 | T2 | Security | A member of another organization with the right PIN cannot sign in on this organization's tablet and nothing is stored | `Login_MemberOfAnotherOrganizationWithTheRightPin_Returns401InvalidPin` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 26 | extra | Guard | A PIN session whose tablet belongs to another organization is not renewed (commit 625e704 added the check; no test covered it) | `Refresh_PinSessionWhoseTabletBelongsToAnotherOrganization_Returns401` | `tests/RestaurantManagement.Web.Tests/Identity/PinSessionRevocationEndpointTests.cs` |
| 27 | T2 | Failure | An empty member ID, an empty PIN or a missing PIN is refused with 400 and starts no session (three cases) | `Login_EmptyUserIdOrEmptyOrMissingPin_Returns400` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 28 | T2 | Edge | Five requests with an empty PIN are not counted as wrong PINs: the right PIN still signs in | `Login_FiveRequestsWithAnEmptyPin_AreNotCountedSoTheRightPinStillSignsIn` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 29 | T2 | Edge | A tablet's lock is over after 15 minutes and the right PIN signs in | `LoginAsync_TabletLockExpiredAfterFifteenMinutes_SignsIn` | `tests/RestaurantManagement.Modules.Identity.Tests/PinSignInServiceLockoutTests.cs` |
| 30 | T2 | Failure | A PIN over 4 characters is refused with 400 and a translated message, and six such requests are not counted as wrong PINs (added in fix round 2) | `Login_PinOverFourCharacters_Returns400AndIsNotCounted` | `tests/RestaurantManagement.Web.Tests/Identity/PinLoginEndpointTests.cs` |
| 31 | T2 | Security | 28 wrong PINs of one member sent in parallel on PostgreSQL: only 5 are checked (the attempt is reserved before the PIN check), the member ends locked and the right PIN is refused; the tablet counted exactly 5. Only the member limit is covered; the tablet limit uses the same reservation (added in fix round 2) | `Login_ParallelWrongPinsOfOneMember_CheckNoMoreThanTheLimitAndLockTheMember` | `tests/RestaurantManagement.Web.Tests/Identity/PinSignInBurstTests.cs` |

Scenario 26 is the extra scope from the pin-session-tokens review (matrix row F34). The code already exists, so it is a Guard: it passes now and its row is already ✅. Scenarios 2, 8, 9 and 10 are one test method each, run with several inputs.

## Spec Outcome coverage
There is no `spec.md`; the Outcome is request item 7 (part 5 of 5), named #7 in the plan.

| Outcome | Scenarios |
|---|---|
| #7 (T1) The tablet shows who can sign in: only qualifying members, first name and last initial, device token only, 401 `device.invalid`, last seen updated, 429 over the limit | 1-8 |
| #7 (T2) PIN sign-in with a short location session and lockout: right PIN signs in with `loc_id`; one `auth.invalid_pin` for every PIN refusal; member lock after 5 wrong PINs for 15 minutes on every tablet; tablet lock after 20 wrong PINs within 60 minutes; nothing stored when refused; another organization's member refused | 8-25, 27-31 |
| Extra: a PIN session refresh checks the tablet belongs to the session's organization | 26 |

The DoD item "the session is refused at another location" belongs to slice `2026-11-26-location-scoped-sessions` and the existing PIN session tests (T269); it is not repeated here.

## Existing tests updated
No existing test changed what it asserts. Two lists of public write endpoints gained the new `POST /api/v1/auth/pin/login` so the OpenAPI wiring tests keep passing once the endpoint exists (they still pass now):
- `tests/RestaurantManagement.Web.Tests/Web/IdempotencyKeyWiringTests.cs` (`PublicWrites`)
- `tests/RestaurantManagement.Web.Tests/Web/ClientTimeHeadersOpenApiTests.cs` (`PublicWrites`)

`PrivateByDefaultTests.PublicAuthEndpoint_NoAccessToken_IsNotRefusedAsUnauthorized` is not extended: a tablet call without a valid token is a 401 `device.invalid` by design. The W4 rule is proven for the tablet endpoints by scenario 7 and named in `docs/security/web-matrix.md` row W4.

## Read closely before approving
(from the test-reviewer)
- Scenarios 17-20 and 16: they fix the lock semantics. The tablet window is 60 minutes counting any member's wrong PINs. Wrong PINs during a lock are not counted. A member's lock holds on every tablet.
- Scenarios 10, 11 and 22: every PIN refusal must look identical, and the Owner is refused even with a stored PIN.
- Scenarios 23-25: these prove the new lock columns and the tenant isolation (another organization's member refused) on real PostgreSQL.

## Assumptions
- Decisions taken by the tester, as authorized (recommended options): the unit tests construct `PinSignInService(IdentityDbContext, IVerificationCodeHasher, ISessionService, IOrganizationLookup, IOptions<SecurityOptions>, TimeProvider, IStringLocalizer<SharedResource>)`; the service interface is `ListMembersAsync(string? deviceToken)` and `LoginAsync(string? deviceToken, PinLoginRequest, ClientInfo)`. The implementer keeps these signatures.
- The lock numbers (5 wrong, 15 minutes, 20 wrong in 60 minutes) are read from `SecurityOptions` defaults; the tests do not set them. The implementer adds the four new `SecurityOptions` settings with those defaults.
- Only wrong PINs of a real, qualifying member are asserted to count toward a tablet's lock. Whether an unknown member or a member without a PIN counts toward the tablet is not tested (not specified).
- A refused list or sign-in because the tablet is locked is one 401 `auth.invalid_pin` (the plan's assumption); a locked tablet's list is not tested.
- Plan file paths are stale: `Controllers/PinSignInController.cs`, `Models/Pins/PinModels.cs` and `Services/Pins/` match the current layout; the module folder is `src/RestaurantManagement.Modules.Identity/`. The `PinSignIn` rate limit policy already exists (`AuthRateLimitPolicies.PinSignIn`, 60 per minute).
- No migration is created by the tester. The new entity columns (member failed count and lock end; tablet failure window and lock end) are not referenced by any test; scenarios 23 and 24 prove them through HTTP on PostgreSQL, so the implementer may name them freely.
- Scenario 8 uses a substituted service and a limit lowered to 2 requests a minute: it fails now because the stub controller has no rate limit.
- Scenario 8 proves only the wiring (service substituted, limit lowered to 2 a minute); the shipped 60 a minute is not exercised. Scenario 22 compares the whole Problem Details body (status, title, detail, code) without the trace ID.
- The unit tests expecting `device.invalid` or `auth.invalid_pin` show a Shouldly assertion failure until the service exists, because the stub throws `NotImplementedException`; that is the expected reason.
