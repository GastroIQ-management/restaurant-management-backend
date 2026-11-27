# Review: Tell an unverified account to verify, once its password is proven

**Verdict:** Fix first — three Overall DoD (Definition of Done: the checks that must pass to count as finished) lines in `plan.md` are not ticked
**Build:** pass (0 warnings, 0 errors)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed: commits c24d5d6 (baseline tests) and 4640bab (T1), range `25b7f39..HEAD`. No test
file changed after the baseline (`git diff c24d5d6..HEAD -- tests/` is empty).
`python3 .claude/scripts/check-security-matrices.py` passes. No package, migration, endpoint or
Shared contract added; the three `SharedResource` files gain one key (`EmailNotVerified`), as the
task's Files row lists. No secrets in the diff. No backlog file added. The unticked "Affected
tests green ... full suite green in CI" line is expected: those suites run once after all plans
on this branch. The reversal of L5 and L38 is the user's choice (option A) and is not a finding.

Enumeration check (`SessionService.cs:71-121`). The order of checks up to the password is
unchanged. The 401 fold now drops only `!user.IsVerified`, and the 403 branch comes after that
fold. So an unknown email, a wrong password (also on an unverified account), a locked account, a
locked address and a deactivated account all still get the one generic 401. Only a caller who
proved the password on an active, unlocked account learns the account is unverified. Timing
(L6): the paths without a proven password run the same commands as before. The new 403 path
runs `SimulateFailedAttemptAsync(false, ip)`, so its command count matches a wrong password
(scenario #7). It returns before `ClearAddressAsync`, `LastLoginAt`, `SaveChangesAsync` and
token issue (L44).

## Fix first
| # | File:line | Problem | Change |
|---|---|---|---|
| 1 | docs/workflow/identity/2026-11-26-unverified-login-response/plan.md:25,26,28 | The Overall DoD lines "All tasks done, tests passing", "All Outcomes met" and "No out-of-scope changes" are still `[ ]`. T1 is ticked, its Delivered note reports the relevant classes green, Outcome #6 is delivered, and the diff stays in scope. | Tick these three lines. Leave line 27 (affected and full suite) unticked until CI runs. |

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Services/Sessions/SessionService.cs:71-121 | `LoginAsync` grows from 43 to 51 lines. The clean-code limit for a method is 30. The new branch adds one more refusal step to a method that already makes every refusal decision. | Extract the refusal checks (simulate, fold to 401, unverified 403) into a private method such as `EnsureLoginAllowedAsync(user, isLocked, isPasswordValid, client)`. Keep the same order of checks, so scenario #7 and L6 still pass. |

## Check before merging
- **The fold condition at `SessionService.cs:95`.** This line is the enumeration defense. If
  `!user.IsActive` or `isLocked` were dropped or moved after the 403 branch, a deactivated or
  locked unverified account would leak its state. Scenario #3 (4 cases) guards this. Keep that
  theory green in CI.
- **Login can now answer 403 as well as 401.** A client that treats every non-200 as "wrong
  email or password" shows the wrong message. The frontend must read `auth.email_not_verified`
  and send the owner to the verify step (then call `resend-verification`). Ship both together.
- **Rows L5, L38, L43 and L44 were turned ✅ with only the relevant classes run.** The L12 test
  (`SessionServiceVerificationTests.LoginAsync_UserNotVerified_ThrowsBusinessExceptionAndIssuesNoTokens`)
  now expects 403. CI must confirm these rows and the unchanged `LoginLockoutEndpointTests`.

## Decisions for you
None

## Pull request description
**Tell an unverified account to verify, once its password is proven**

An owner who signed up but never verified their email could not tell why sign-in failed: login
answered "Invalid email or password", the same as for a wrong password. Now, when the password
is right, login answers 403 with the code `auth.email_not_verified`. The app can then send the
owner back to the verify step.

Identity:
- `POST /api/v1/auth/login`: an active, unlocked, unverified account with the correct password
  gets 403 `auth.email_not_verified`. The message is translated: "Verify your email to sign
  in." (en), "Verifique seu e-mail para entrar." (pt), "Vérifiez votre courriel pour vous
  connecter." (fr). No access token, no refresh token and no cookie are issued, and
  `LastLoginAt` is not set. The answer adds no failure and does not clear the address count.
- Every other failure keeps the one generic 401 `auth.invalid_credentials`: unknown email,
  wrong password (also on an unverified account), locked account, locked address and
  deactivated account. A wrong password on an unverified account still counts toward the lockout.
- The 403 path runs the same database commands as a wrong password, so timing does not set it
  apart (L6).
- The Identity `CLAUDE.md` login rule and the identity matrix are updated: L5, L6 and L38
  rewritten, new rows L43 and L44.

Outcome delivered: #6 (the app can send the unverified owner back to the verify step).

Risk and flags: High. This is an auth change that reverses matrix rows L5 and L38 on purpose
(option A). Only someone who knows the password learns that the account exists. No migration,
no package, no new endpoint.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
