# Review: Record consent to the Terms of use and Privacy policy

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 existing warnings in test projects)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed: commits f78a22b (baseline tests), 346df40 (T1), 7f3f407 (T2), 8e4e668 (plan docs and
matrix rows ✅), range 95a584b..HEAD. No test file changed after the baseline
(`git diff f78a22b..HEAD -- tests/` is empty). `python3 .claude/scripts/check-security-matrices.py`
passes. No package, Shared contract or new endpoint. One migration (`AddUserConsents`, new table,
no data), covered by the plan's High risk. No secrets in the diff. No backlog file added. The
unticked Overall DoD (Definition of Done) line for the affected and full suites is expected: they
run once after all plans on this branch.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Models/Registration/RegisterRequest.cs:44,48 and src/RestaurantManagement.Modules.Identity/Models/Invitations/InvitationModels.cs:113,117 | The request limit is the literal `20`, but the column limit is `UserConsent.VersionMaxLength`. If one changes and the other does not, a long version passes validation and the save fails with a 500. | Use `[MaxLength(UserConsent.VersionMaxLength, ...)]` in all four places. |
| 2 | src/RestaurantManagement.Modules.Identity/Entities/Users/UserConsent.cs:22 | `ForNewAccount` uses `yield return`. Each time the result is read, it builds new rows with new IDs. `JoinAsync` reads it once today, but reading it a second time (for example, a log or a count) would add a different set of rows. | Return `UserConsent[]` (`=> new[] { Create(...), Create(...) }`) and change the `JoinAsync` parameter to `IReadOnlyCollection<UserConsent>?`. |
| 3 | src/RestaurantManagement.Modules.Identity/Models/Registration/RegisterRequest.cs:43-49 | `TermsVersion` and `PrivacyPolicyVersion` sit between `FirstName` and `LastName`. This splits the name fields. | Move the two properties after the last personal field, as in `AcceptInvitationWithAccountRequest`. |

## Check before merging
- **Creating an account now needs both versions** (`RegisterRequest`, `AcceptInvitationWithAccountRequest`, `[Required]` + `[MaxLength(20)]`). Any client that does not send `termsVersion` and `privacyPolicyVersion` now gets a 400 on register and on accept-invitation. The frontend must ship this change at the same time.
- **Personal data (IP (Internet Protocol) address) is stored for good** in `user_consents`. It comes only from `HttpContext.Connection.RemoteIpAddress` (`RefreshTokenCookie.ClientOf`), never from the body (R21). It is not logged or returned. The FK (foreign key) uses `Restrict`, so a user with consent rows cannot be deleted. Account deletion will have to deal with this table.
- **Matrix rows R18–R21 and T190–T193 were turned ✅ in 8e4e668** before the full suite ran on this branch. This includes T193, the PostgreSQL race test, which could be flaky. CI must confirm these rows. The refusal paths are sound: the duplicate-email check throws before any row is added. The invitation claim `ExecuteUpdate` throws before the rows are added. The unique-index race fails the one `SaveChangesAsync` that holds the user and its consent rows.

## Decisions for you
None

## Pull request description
**Record consent to the Terms of use and Privacy policy when an account is created**

A person creating an account must now accept the current Terms of use and Privacy policy. The
server keeps proof of it, as the LGPD (Lei Geral de Proteção de Dados: Brazil's data protection
law) requires.

Identity:
- `POST /api/v1/auth/register` and `POST /api/v1/auth/accept-invitation` (new account) now
  require `termsVersion` and `privacyPolicyVersion` (free text, 20 characters max). If a version
  is missing, blank or too long, the answer is 400 on that field, and no account, consent row
  or email is created. A refused invitation request leaves the link usable.
- New `user_consents` table (migration `AddUserConsents`). Each new account gets one row for
  `terms` and one for `privacy_policy`: the version sent, the server time and the connection's
  IP address. The rows are saved in the same transaction as the user. They are never updated,
  and they carry no organization (consent is account data).
- Body fields for the time, address or user ID are ignored.
- Accepting with an existing signed-in account adds no consent row.
- Security matrix: rows R18–R21 (registration) and T190–T193 (invitation) in
  `docs/security/identity-matrix.md`.

Outcome delivered: #9 of the frontend onboarding gaps (every new account has its consent proof).

Risk and flags: High risk: a new table holding personal data (IP address) as proof of consent.
This is a breaking change for clients: register and accept-invitation now need both versions.
