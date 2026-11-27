# Scenarios: Check a password-reset code before the new password

**Plan:** docs/workflow/identity/2026-11-26-check-reset-code/plan.md
**Coverage:** 17 scenarios — 3 happy · 4 edge · 6 failure · 2 security · 2 guard (the plan has no spec.md; the Outcome is #11 of the request named in the plan)

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | A correct code is confirmed with a translated message and stays unused; the password is unchanged | `CheckResetCodeAsync_ValidCode_ReturnsMessageAndLeavesTheCodeUnused` | `tests/RestaurantManagement.Modules.Identity.Tests/PasswordResetCheckTests.cs` |
| 2 | T1 | Happy | After a successful check, the reset with the same code still works | `CheckResetCodeAsync_ValidCode_TheFollowingResetWithItStillWorks` | same |
| 3 | T1 | Edge | A correct check after two wrong ones leaves the failure count at 2 (no clearing) | `CheckResetCodeAsync_CorrectCheckAfterWrongOnes_KeepsTheFailureCount` | same |
| 4 | T1 | Failure | A wrong code gets the reset's 401, same message, and counts one failure | `CheckResetCodeAsync_WrongCode_RejectedWithTheResetsRejectionAndCountsOneFailure` | same |
| 5 | T1 | Security | An unknown email gets the same 401 as a wrong code | `CheckResetCodeAsync_UnknownEmail_SameRejectionAsWrongCode` | same |
| 6 | T1 | Failure | An expired, used or replaced code gets the 401 and counts one failure (3 cases) | `CheckResetCodeAsync_ExpiredUsedOrReplacedCode_RejectedAndCountsOneFailure` | same |
| 7 | T1 | Failure | A deactivated account is refused and nothing is counted | `CheckResetCodeAsync_DeactivatedAccount_RejectedAndCountsNothing` | same |
| 8 | T1 | Failure | A reset-locked account refuses even the correct code and nothing is counted | `CheckResetCodeAsync_ResetLockedAccount_CorrectCodeRejectedAndNothingChanges` | same |
| 9 | T1 | Edge | 3 wrong checks then 2 wrong resets lock the reset and cancel open codes | `CheckResetCodeAsync_ThreeWrongChecksThenTwoWrongResets_LocksTheResetAndCancelsOpenCodes` | same |
| 10 | T1 | Edge | Wrong checks alone reach the limit and lock the reset | `CheckResetCodeAsync_WrongChecksReachTheLimit_LocksTheResetAndCorrectCodeIsRejected` | same |
| 11 | T1 | Security | Unknown email and real email with a wrong code run the same database reads | `CheckResetCodeAsync_UnknownAndKnownEmailWithWrongCode_RunTheSameReads` | same |
| 12 | T1 | Failure | A missing code or one over 6 characters is a validation error (3 cases) | `Validate_CodeMissingOrOverSixCharacters_ReturnsErrorOnCode` | `.../CheckResetCodeRequestValidationTests.cs` |
| 13 | T1 | Failure | A missing or malformed email is a validation error (2 cases) | `Validate_EmailMissingOrMalformed_ReturnsErrorOnEmail` | same |
| 14 | T1 | Edge | Email is trimmed and lowercased, the code trimmed, like the reset | `Email_TypedWithSpacesAndCapitals_IsTrimmedAndLowercasedLikeTheReset` | same |
| 15 | T1 | Happy | Over HTTP with no sign-in: correct code gives 200, then the reset with it works | `CheckResetCode_ValidCodeAndNoSignIn_Returns200AndTheResetStillWorks` | `tests/RestaurantManagement.Web.Tests/Identity/PasswordResetCheckEndpointTests.cs` |
| 16 | T1 | Failure | Over HTTP: wrong code and unknown email give identical 401 status and body | `CheckResetCode_WrongCodeAndUnknownEmail_IdenticalUnauthorizedStatusAndBody` | same |
| 17 | T1 | Guard | A check and a reset share one rate limit: after one, the next is 429 (passes on the stub because the route and policy are already wired) | `ResetAfterCheck_OneRequestAllowedPerWindow_ReturnsTooManyRequests` | `tests/RestaurantManagement.Web.Tests/Identity/AuthRateLimitingResetCheckTests.cs` |

## Existing tests updated
| Test | Change | Why |
|---|---|---|
| `PrivateByDefaultTests.PublicAuthEndpoint_NoAccessToken_IsNotRefusedAsUnauthorized` (W4, T3) | New `[InlineData]` for `/api/v1/auth/reset-password/check`; fails until built | The new route is public |
| `AuthRateLimitingTests.PasswordEndpoint_LimitExceeded_ReturnsTooManyRequests` (P13, C10) | New `[InlineData]` for the check route with policy `ResetPassword`; substitute answers the check | Check uses the reset policy; passes on the stub (policy already wired) |
| `ClientTimeHeadersOpenApiTests` and `IdempotencyKeyWiringTests` | Check route added to the `PublicWrites` list | A public write needs no device-time headers or idempotency key header; they pass now and after |
Matrix: `docs/security/identity-matrix.md` rows P30–P37 added (❌), P13 wording widened; `docs/security/web-matrix.md` W4 wording names the check route.

## Spec Outcome coverage
| Outcome | Scenarios |
|---|---|
| #11 The code step can show "wrong code" before the new password | 1–17 |

## Read closely before approving
- Scenarios 9 and 10 — the shared 5-try lock is the security point of this slice. Scenario 10 uses `maxAttempts: 3`; confirm the config override is honoured.
- Scenario 3 — a correct check must not clear the failure count.
- Scenario 11 — the only timing and enumeration check, and weaker than its name: it compares the SELECT count only, not the hash comparison (see Assumptions).

## Assumptions
- Scenario 17 and matrix row P36 are marked Guard / ✅ because the stub controller already carries the shared policy; the test stops the implementer removing it.
- Scenario 11 does not assert that the unknown-email path runs the same hash comparison: the reset skips it too today, and the service has no seam to observe it. Limit accepted.
- Success message key is `ResetCodeValid` (scenario 1 asserts it through the test localizer, which echoes the key); the implementer adds it to `SharedResource.resx`, `.pt.resx` and `.fr.resx`.
- "Unknown email does the same database work" is tested as the same number of SELECT commands (the lookup of the user and of the code), because a real account with a wrong code also writes its failure count and an unknown email cannot; the reset has the same shape today.
- Deactivated and locked accounts are not counted as failures (same as the reset, where those refusals come before counting).
- The rate-limit scenario is a Guard: the stub controller already uses the `ResetPassword` policy.
- `CheckResetCodeRequest` is a bare stub (plain properties, no rules) so the request tests fail until the implementer copies the reset request's rules.
- The plan has no spec.md and no scenario budget class; 17 scenarios fits an M budget.
