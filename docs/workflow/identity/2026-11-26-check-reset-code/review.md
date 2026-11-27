# Review: Check a password-reset code before the new password

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 warnings, none in files this plan changed)   **Tests:** full suite runs in CI — merge only when it is green

Scope of this review: commits a2ac59d (baseline tests), d63a04b (feature), e793d34 (test setup
fix), 77cf464 and dee8b65 (docs) on the shared branch `feat/2026-11-26-onboarding-backend`.
`python3 .claude/scripts/check-security-matrices.py`: pass.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Models/Passwords/CheckResetCodeRequest.cs:5-25 | The email and code rules are a copy of `ResetPasswordRequest`. If the code length or email rules change in one, the check and the reset can drift apart, and the check would then confirm codes the reset refuses | Make `ResetPasswordRequest` inherit from `CheckResetCodeRequest` and keep only `NewPassword` in it, or drop this if the fix pass should stay inside the plan's Files |

## Check before merging
- `PasswordResetService.FindValidCodeAsync` (src/RestaurantManagement.Modules.Identity/Services/Passwords/PasswordResetService.cs:84-105) now serves both the reset and the check. It refuses before counting, and counts one failure on a wrong code. The check never marks the code used or clears the counter. The reset path behaves exactly as before. Scenarios 9 and 10 (shared 5-try lock) are the proof that checking gives no extra guesses.
- e793d34 edited two tests after the baseline, at the user's direction. The identical-body test now compares the 401 bodies without `traceId`: status, title, code and message are still compared. `PermissionProbeApiFactory` now substitutes `IPasswordResetService` for every class that uses it. None of those classes call a reset endpoint, so no other test loses real behaviour.
- The Overall DoD (Definition of Done: the checks that must pass to count as finished) box "Affected tests green; full suite green in CI" is still open. The batch note says the affected classes pass (76/76). Merge only when CI (Continuous Integration) is green, then tick it.

## Decisions for you
None

## Pull request description
**Check a password-reset code before the new password (Identity)**

The reset screen can now check the emailed code on its own step, before asking for the new
password.

- **Identity:** new public endpoint `POST api/v1/auth/reset-password/check` with `{ email, code }`.
  - A correct code returns 200 with a translated message (`ResetCodeValid`: en, pt, fr). Nothing changes: the code stays unused and the reset with it still works.
  - Every refusal returns the reset's 401 `InvalidEmailOrResetCode` with the same body: unknown email; wrong, expired, used or replaced code; deactivated or reset-locked account.
  - A wrong code counts toward the same 5-try reset lock as the reset (15 minutes, open codes cancelled). Checking never gives extra guesses, and a correct check does not clear the count.
  - The check shares the reset's rate limit: 10 per 10 minutes per IP (Internet Protocol) address.
  - The reset and the check now share one private lookup in `PasswordResetService`. The reset behaves as before.
- **Shared:** `ResetCodeValid` added to the three `SharedResource` files.
- **Security matrices:** identity rows P30–P37 added, all ✅. P13 and web W4 now name the check route.
- **Outcome delivered:** #11, the code step can show "wrong code" before the new password.
- **Risk:** High. This is a new public endpoint (`[AllowAnonymous]`) that tests a secret code. It was flagged in `plan.md`. It adds no migration, no package and no Shared contract.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
