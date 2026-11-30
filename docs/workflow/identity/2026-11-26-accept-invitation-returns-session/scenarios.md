# Scenarios: Accepting an invitation signs the person in

**Plan:** docs/workflow/identity/2026-11-26-accept-invitation-returns-session/plan.md
**Coverage:** 15 scenarios (some are parameterized tests) — 6 happy · 1 edge · 2 failure · 3 security · 3 guard

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Security | A session started for someone in two organizations carries the organization passed in, not one picked by membership count | `StartSessionAsync_UserInTwoOrganizations_TokenCarriesTheOrganizationPassedIn` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServiceStartSessionTests.cs` |
| 2 | T1 | Happy | Starting a session stores one refresh token for that organization and the device | `StartSessionAsync_ValidUser_StoresOneRefreshTokenForThatOrganizationAndDevice` | same |
| 3 | T1 | Happy | The started session answers like login: organization choices listed, no phone number, expiry given | `StartSessionAsync_ValidUser_ReturnsTheLoginShapeWithChoicesAndNoPhoneNumber` | same |
| 4 | T2 | Edge | A given phone number is stored; a blank, spaces-only or missing one is stored as no phone number | `AcceptWithNewAccountAsync_PhoneNumberGivenBlankOrMissing_StoresItOrNull` | `tests/RestaurantManagement.Modules.Identity.Tests/InvitationAcceptTests.cs` |
| 5 | T2 | Happy | Accepting returns who joined and the invitation's organization | `AcceptWithNewAccountAsync_ValidLink_ReturnsTheNewUserAndTheInvitationsOrganization` | same |
| 6 | T2 | Failure | A badly formatted or over-20-character phone number is refused with 400; nothing created, no session | `AcceptWithNewAccount_InvalidOrTooLongPhoneNumber_Returns400AndJoinsNothing` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationAcceptSessionEndpointTests.cs` |
| 7 | T2 | Failure | The invalid-phone message is translated (pt, en) like at registration | `AcceptWithNewAccount_InvalidPhoneNumber_ReturnsLocalizedPhoneError` | same |
| 8 | T2 | Guard | An unknown link is refused with 400, no cookie, no refresh token stored | `AcceptWithNewAccount_LinkUnknown_Returns400AndStoresNoRefreshToken` | same |
| 9 | T2 | Guard | An invited email that already has an account is refused with 400; no session, nothing joined | `AcceptWithNewAccount_InvitedEmailAlreadyHasAnAccount_Returns400AndStoresNoRefreshToken` | same |
| 10 | T2 | Security | The same link used twice at once: one 200 with a session, the other a 400 with no cookie; one refresh token stored | `AcceptWithNewAccount_SameLinkTwiceAtTheSameMoment_StartsOneSessionAndRefusesTheOtherWithNoToken` | same |
| 11 | T2 | Happy | From the web, accepting answers 200, token for the invitation's organization, refresh token only in the secure cookie | `AcceptWithNewAccount_FromTheWeb_Returns200WithTokenForTheInvitationsOrganizationAndCookie` | same |
| 12 | T2 | Happy | The phone number given while accepting is stored on the new account | `AcceptWithNewAccount_PhoneNumberGiven_StoresItOnTheNewAccount` | same |
| 13 | T2 | Happy | From a native app origin, the refresh token and expiry come in the body and no cookie is set | `AcceptWithNewAccount_FromANativeApp_ReturnsRefreshTokenAndExpiryInBodyAndSetsNoCookie` | same |
| 14 | T2 | Security | The new session gets 404 on a location of another organization | `AcceptWithNewAccount_NewSession_GivesNotFoundOnALocationOfAnotherOrganization` | same |
| 15 | T2 | Guard | An account that already belongs to the organization is refused with 400; no cookie, no refresh token | `AcceptWithNewAccount_AccountAlreadyMemberOfTheOrganization_Returns400AndStoresNoRefreshToken` | same |

## Spec Outcome coverage
No `spec.md` exists for this plan; the Outcome is the plan's #5 (request item 5).
| Outcome | Scenarios |
|---|---|
| #5 After accepting, the person is inside the organization without signing in again (one shared way to start a session; phone number; web cookie and native body; every refusal stores no token) | 1–15 |

## Existing tests updated
None. Login tests (L1, L4, L12, L14, L15) are untouched and must keep passing when `LoginAsync` is switched to the shared step. The existing T74 and T75 endpoint tests only check "success" / "one success" and stay green with 200. The identity matrix gained rows L41, L42, T183–T189 and T74 changed its Expected result.

## Read closely before approving
- Scenario #10 and matrix row T189 (concurrent accept): the main risk. It passes only if the session is issued after the join commits and the loser gets a 400 with no token; a bad ordering stores two refresh tokens.
- Scenario #1 and row L41 (organization chosen by the caller, not by membership count): the auth core. Read with the assumption below that starting a session for an organization the user does not belong to has no test.
- Scenarios #14 and #11 (cross-tenant 404 and cookie flags): #14 now has a positive control (same token gets 200 on the invitation's own location, so the 404 is about tenancy) and relies on `/api/v1/menus/location/{id}` as the probe. #11 asserts the same cookie flags as L2.

## Assumptions
- Phone stays optional; blank stored as null — plan Assumptions.
- `IInvitationService.AcceptWithNewAccountAsync` now returns `AcceptedInvitation(UserId, OrganizationId)` and the controller calls `StartSessionAsync` after it succeeds (unattended run: recommended option; keeps `InvitationService` free of a session dependency and issues no token on any refusal).
- Stub kept the existing accept body and returns `AcceptedInvitation(Guid.Empty, Guid.Empty)` so existing tests still pass.
- Starting a session for an organization the user does not belong to is not specified, so it has no scenario (the controller only passes the organization of the invitation just joined).
- Scenarios 8 and 9 are Guards: refusals already store no token today; they must stay so once the success path issues one.
- The refresh-cookie flags (L2) are asserted in scenario 11 rather than duplicated in the matrix as separate tests.
- Scenario #15 is a guard: for a new account, "already a member" is only reachable when the email already has an account, so it answers the same 400 as #9.
- `AuthResponse.Organizations` lists only id and name (no current-organization marker), so scenario #3 asserts nothing about one.
- Endpoint tests swap the substituted session service for the real one, as `NativeAppSessionEndpointTests` does.
