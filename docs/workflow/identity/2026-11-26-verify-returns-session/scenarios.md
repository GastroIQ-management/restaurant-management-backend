# Scenarios: Verifying the email signs the owner in

**Plan:** docs/workflow/identity/2026-11-26-verify-returns-session/plan.md
**Coverage:** 11 scenarios — 4 happy · 0 edge · 3 failure · 0 security · 4 guard

Scenarios 5 to 7 pass today (refusals already exist and issue no session) and must stay that way after the session is added. Both tasks are auth changes; their security cases are the failure rows (every refusal stores no token). The verify endpoint is public and holds no tenant data, so there is no cross-tenant or role case.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | A correct code verifies the account and hands back the verified user's ID | `VerifyEmailAsync_ValidCode_ReturnsTheVerifiedUsersId` | `tests/RestaurantManagement.Modules.Identity.Tests/VerificationServiceTests.cs` |
| 2 | T1 | Happy | From the web, a correct code answers 200 with the login body, no organization in the token, no organizations to choose from, no refresh token in the body, one session stored | `Verify_CorrectCodeFromTheWeb_Returns200WithTheLoginBodyAndNoOrganization` | `tests/RestaurantManagement.Web.Tests/Identity/VerifyReturnsSessionEndpointTests.cs` |
| 3 | T1 | Happy | From the web, the refresh cookie is HttpOnly, Secure, SameSite Strict and limited to the auth path | `Verify_CorrectCodeFromTheWeb_SetsTheRefreshCookieWithTheLoginFlags` | same |
| 4 | T1 | Happy | From a native app, the refresh token and its expiry come in the body and no cookie is set | `Verify_CorrectCodeFromANativeApp_ReturnsRefreshTokenAndExpiryInBodyAndSetsNoCookie` | same |
| 5 | T1 | Guard | A wrong code, or an unknown email, gets the same 401 `auth.invalid_code`, no cookie and no stored session | `Verify_WrongCodeOrUnknownEmail_Returns401InvalidCodeAndStoresNoRefreshToken` | same |
| 6 | T1 | Guard | An expired code gets 401, leaves the account unverified and stores no session | `Verify_ExpiredCode_Returns401AndStoresNoRefreshToken` | same |
| 7 | T1 | Guard | A locked account with the correct code gets 401, stays unverified and stores no session | `Verify_LockedAccountWithCorrectCode_Returns401AndStoresNoRefreshToken` | same |
| 8 | T1 | Failure | The same code used twice: the first signs in, the second gets 401 and no second session | `Verify_SameCodeTwice_SecondIs401AndStartsNoSecondSession` | same |
| 9 | T1 | Failure | A deactivated account with the correct code is verified but gets the generic 401 and no session | `Verify_DeactivatedAccountWithCorrectCode_VerifiesButAnswers401WithNoToken` | same |
| 10 | T2 | Failure | Starting a session for an organization the person never joined is refused with the generic invalid-session error and stores no session | `StartSessionAsync_OrganizationTheUserNeverJoined_ThrowsInvalidSessionAndStoresNoRefreshToken` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServiceStartSessionMembershipTests.cs` |
| 11 | T2 | Guard | Starting a session with no organization works as today: no organization in the token, one session stored with no organization | `StartSessionAsync_NoOrganization_StartsASessionWithNoOrganizationClaim` | same |

A removed member has no membership row, so #10 covers "removed" as well as "never joined". The member-of-the-organization case is already covered by the existing `SessionServiceStartSessionTests` (matrix L41).

## Spec Outcome coverage
There is no `spec.md`; the plan's outcomes are used.
| Outcome | Scenarios |
|---|---|
| #10 (request) Verify leads straight to step 3: a correct code signs the owner in | 1, 2, 3, 4 |
| #10 Every refusal keeps today's 401 and issues nothing | 5, 6, 7, 8, 9 |
| Review finding of `2026-11-26-accept-invitation-returns-session`: session only for an organization the person belongs to | 10, 11 (member case: existing L41 tests) |

## Existing tests updated
- `tests/RestaurantManagement.Modules.Identity.Tests/VerificationServiceTests.cs` — `VerifyEmailAsync_ValidCode_MarksUserVerifiedAndCodeUsed`: the "UserVerified" message assertion removed (verify no longer returns a message); still passes
- `tests/RestaurantManagement.Modules.Identity.Tests/AuthControllerTests.cs` — `VerifyEmail_ValidRequest_ReturnsOkWithMessageBody` (V1) deleted: verify no longer answers a message; the new behaviour is covered at HTTP level by #2 to #4 (matrix V1 now names #1)
- `tests/RestaurantManagement.Web.Tests/Identity/AuthRateLimitingTests.cs` — the verify substitute now returns the verified user's ID and the session substitute returns a session (`StartSessionAsync`); still passes
- `tests/RestaurantManagement.Web.Tests/Web/PrivateByDefaultTests.cs` — the session substitute also answers `StartSessionAsync`, so the public verify endpoint is not a 500 once it starts a session; still passes
- `tests/RestaurantManagement.Web.Tests/Identity/VerificationEmailWorkerEndpointTests.cs` (D27) — registers the real `ISessionService` next to the real `IVerificationService`, since verify now starts a session; passes before and after
- Signature changes only, no test edits needed: `IVerificationService.VerifyEmailAsync` returns `Task<Guid>`; `ISessionService.StartSessionAsync` takes `Guid?`. Other callers of `VerifyEmailAsync` (`AuthUniformResponseTests`, `SessionServiceVerificationTests`, `VerificationEmailProcessorCodeTests`, `RetireVerificationCodesMigrationTests`) ignore the return value and still pass
- Matrix `docs/security/identity-matrix.md`: V1 and V8 changed; V15 ✅ (guards 5 to 7); new rows V13, V14, V16, V17 and L47 (❌), L48 (✅ Guard)

## Read closely before approving
- #9: a deactivated account is verified (saved) and then refused; the 401 depends on the order of the two steps
- #8: the second request must start no second session; it also covers V8 over HTTP
- #10 and #11: `StartSessionAsync` is shared. Check that the invitation accept joins the person before it starts the session; only the existing member-case tests (L41) cover that

## Assumptions
- Membership only: the guard checks that the person is a member (as `RefreshTokenAsync` does), not that the organization is active; a deactivated or suspended organization is not checked in T2
- The service hands back the verified user's ID (`Task<Guid>`) and the controller starts the session, like `AcceptInvitation`; the plan only said "`VerificationService` changes"
- No controller unit test for verify: it needs an HTTP context and the native options, so the controller is covered at HTTP level (#2 to #4) only
- "Removed member" is the same as "never joined" (membership rows are deleted), so one test covers both
- The locked and expired cases are one test each because they need different seed data; wrong code and unknown email share one parameterized test
- Matrix: the cookie and native rows are new rows V13 and V14 (named "as L2" and "as L39") instead of extra tests on L2 and L39
- The `AuthController.VerifyEmail` stub is left as is (it now answers the user ID as its body until T1 is built)
