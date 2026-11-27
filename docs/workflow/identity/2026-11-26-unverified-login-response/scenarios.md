# Scenarios: Tell an unverified account to verify, once its password is proven

**Plan:** docs/workflow/identity/2026-11-26-unverified-login-response/plan.md
**Coverage:** 7 scenarios — 0 happy · 0 edge · 1 failure · 6 security · 0 guard (#2, #3, #4 and #6 already pass today and act as guards; #1, #5 and #7 fail until built)

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Security | Unverified account, right password, active and not locked: login answers 403 `auth.email_not_verified` | `LoginAsync_UnverifiedAccountCorrectPassword_Throws403EmailNotVerified` | `tests/RestaurantManagement.Modules.Identity.Tests/SessionServiceUnverifiedLoginTests.cs` |
| 2 | T1 | Security (passes now, must stay) | That answer changes nothing: last login unchanged, no refresh token, address failures not cleared, no failure added | `LoginAsync_UnverifiedAccountCorrectPassword_ChangesNoLoginRecord` | same |
| 3 | T1 | Security (passes now, must stay) | Unverified account with a wrong password, a locked account, a locked address or a deactivated account: still the generic 401 | `LoginAsync_UnverifiedAccountWithoutAProvenPassword_ThrowsGeneric401` (4 cases) | same |
| 4 | T1 | Failure (passes now, must stay) | Wrong password on an unverified account is still counted as a failure | `LoginAsync_UnverifiedAccountWrongPassword_IsCountedAsAFailure` | same |
| 5 | T1 | Security | Over HTTP the answer is 403 with code `auth.email_not_verified` and a message in English, Portuguese and French | `Login_UnverifiedAccountCorrectPassword_Answers403WithCodeAndTranslatedMessage` (3 cases) | `tests/RestaurantManagement.Web.Tests/Identity/UnverifiedLoginEndpointTests.cs` |
| 6 | T1 | Security (passes now, must stay) | Over HTTP that answer sets no cookie and returns no token | `Login_UnverifiedAccountCorrectPassword_SetsNoCookieAndReturnsNoToken` | same |
| 7 | T1 | Security | Unverified account with the right password costs as many database commands as a wrong password (timing rule L6) | `LoginAsync_UnverifiedAccountCorrectPassword_RunsAsManyDatabaseCommandsAsAWrongPassword` | same as #1 |

## Existing tests updated
Forced by the new answer (user chose option A); the matrix rows are changed with them:
- `SessionServiceLoginTests.LoginAsync_UnverifiedCorrectPassword_MatchesGenericFailure` (L5): removed; its case moved to scenarios #1 and #3.
- `SessionServiceLoginTests` L38 theory: renamed to `LoginAsync_UnknownEmailWrongPasswordUnverifiedWrongPasswordOrDeactivatedAccount_ThrowTheSameInvalidCredentialsCode`; the unverified case now sends a wrong password.
- `AuthUniformResponseTests.AuthFailures_AcrossFoldedCases_UseOneMessagePerEndpoint` (L5): the unverified login case now sends a wrong password.
- `SessionServiceVerificationTests.LoginAsync_UserNotVerified_ThrowsBusinessExceptionAndIssuesNoTokens` (L12): expects 403 instead of 401 (still no token stored). Fails until T1 is built; list under "Tests to make pass".
- Searched and unaffected: `LoginLockoutEndpointTests` (verified users only), `ErrorCodesOpenApiTests` (the code list is read from the catalogs, so the new code is listed once the stub exists), `ErrorCodeCatalogsAcrossModulesTests`, `MessageCatalogCompletenessTests`, `IdentityMessagesEndpointTests`.
- Matrix `docs/security/identity-matrix.md`: L5 and L38 rewritten, new rows L43 and L44 (❌ until built).

## Spec Outcome coverage
No spec; the plan Outcome is #6 (the app can send the unverified owner back to the verify step).
| Outcome | Scenarios |
|---|---|
| #6 distinct answer for an unverified account with the right password | 1, 2, 3, 4, 5, 6, 7 |
| OpenAPI error list shows the new code | existing `ErrorCodesOpenApiTests` (WD4), checked at review |

## Read closely before approving
- #3 and #4: they pass today and are the enumeration defense. Wrong password, account lock, address lock and deactivated must all stay 401. Wrong password must still count as a failure.
- #5: it fixes the en, pt and fr texts exactly. Change the wording now if you want different texts.
- The rewritten L5 and L38 matrix rows and the L12 test (`SessionServiceVerificationTests`), now expecting 403. This reverses an existing security rule on purpose (option A).
- #7: added after review; it forces the unverified-with-right-password path to run the same database work as a wrong password.

## Assumptions
- Reviewer watch-outs taken: new test file converted to Shouldly; L6 command-count test added as #7 (compared with a wrong password on a verified account). In the Delivered note, say that #2, #3, #4 and #6 were already green.
- Message texts (en "Verify your email to sign in.", pt "Verifique seu e-mail para entrar.", fr "Vérifiez votre courriel pour vous connecter.") — plan only says "translated"; resource key suggested `EmailNotVerified`. fr uses "courriel" like the existing `InvalidEmailOrPassword`.
- A stub property `SessionErrorCodes.EmailNotVerified` (403) was added so tests compile; it holds no logic.
- Scenarios #2, #3, #4, #6 pass before the change because today every failure is a refused 401 with no side effect; they guard what must not change.
