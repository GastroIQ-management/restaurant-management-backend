# Review: Verifying the email signs the owner in

**Verdict:** Ready to merge
**Build:** pass   **Tests:** full suite runs in CI — merge only when it is green

Scope: commits `0a0d224` (baseline tests), `9bf175e` (T1 and T2 code), `fd0be8b` (docs), i.e.
`git diff 39cb6f2..HEAD`. The branch carries other plans; they are not reviewed here.

- Build: `dotnet build RestaurantManagement.sln` — 0 errors, 6 warnings (all pre-existing, in tests).
- `python3 .claude/scripts/check-security-matrices.py` — passes.
- No package added or updated, so no vulnerable-package check.
- No test changed since the baseline (`git diff 0a0d224..HEAD -- tests/` is empty).
- T1 and T2 landed in one commit (`9bf175e`): the commit-msg hook refused a 75-character
  subject and amending is forbidden. Accepted; its body lists scenarios 1–9 only, but the code
  also covers 10–11.
- Overall DoD (Definition of Done: the checks that must pass to count as finished) line
  "Affected tests green; full suite green in CI (Continuous Integration)" is open on purpose:
  the full suite runs after every plan on this branch.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | docs/security/identity-matrix.md:89 (V16) | The row says "the generic 401 as at login". Login refuses a deactivated account with `auth.invalid_credentials`. Verify refuses it through `StartSessionAsync` with `session.invalid_or_expired` (SessionService.cs:126-127). The test checks only the 401 status, so the row reads as if both answers have the same code | Reword the Expected cell to "The email is verified, then 401 `session.invalid_or_expired`; no cookie and no refresh token stored" |

## Check before merging
- **The verification code is now a sign-in factor** (AuthController.cs:138-145). A correct
  code gives a full session with no password. This is safe because the code is single-use,
  expires after 10 minutes and locks after 5 wrong tries (V2–V6). Also,
  `VerificationEmailProcessor` (line 75) issues no new code once the account is verified, so
  a verified account cannot get a session from a code.
- **The order for a deactivated account** (V16). `VerifyEmailAsync` saves the account as
  verified, then `StartSessionAsync` refuses it before any token is issued. If the two steps
  are swapped or put in one transaction, the result changes.
  `Verify_DeactivatedAccountWithCorrectCode_VerifiesButAnswers401WithNoToken` covers this.
- **The membership guard in the shared `StartSessionAsync`** (SessionService.cs:129-131). It
  now refuses an organization the person does not belong to. `AcceptInvitation`
  (AuthController.cs:83-86) still works because `AcceptWithNewAccountAsync` adds the person
  as a member first. Only the existing L41 tests and the invitation endpoint tests check
  this path.

## Decisions for you
None

## Pull request description
**Verifying the email now signs the owner in.** A correct code on `POST api/v1/auth/verify`
answers with the same body as login, with no organization yet. On the web, the refresh token
goes in the HttpOnly cookie. Native apps get it in the body. The owner goes straight to
creating the organization and skips a second login. Every refusal still gives the same 401 as
before and issues no token: wrong or expired code, unknown email, locked verification, the
same code used twice, and a deactivated account (the account is verified but gets no
session).

**Session start is limited to members.** `StartSessionAsync` now starts a session for an
organization only when the person is a member of it. Otherwise it gives the generic
`session.invalid_or_expired` 401 and stores no token. This fixes review finding 1 of
`2026-11-26-accept-invitation-returns-session`.

Identity
- `AuthController.VerifyEmail` returns `AuthResponse` through `RefreshTokenTransport`, like
  `AcceptInvitation`
- `IVerificationService.VerifyEmailAsync` returns the verified user's ID (`Task<Guid>`)
- `ISessionService.StartSessionAsync` takes `Guid? organizationId` and checks membership
- Matrix: V1 and V8 changed; new rows V13 to V17, L47 and L48, all ✅

Shared
- Removed the `UserVerified` localization key, which nothing uses now (en, pt, fr)

Outcomes delivered: #10 (verify leads straight to organization creation), plus the
membership guard from the accept-invitation review.

Risk: **High**. This is an auth change: a public endpoint now starts sessions, and the shared
session start gained a membership guard. No migration, no new package, no new Shared contract.
Breaking change for clients: the verify response is no longer `{ message }`. The frontend
must read the login body and the cookie.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
