# Review: Sessions limited to one location

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 existing warnings in test projects)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Second and final review, after the fix round. Scope: this plan's commits only, range `3bc3b7e..HEAD`
(7239b18 baseline, 3610212 T1, 4cd0a26 T2, f06fb9e plan T3/T4, b553b46 B3 baseline tests, c1d17c2 T3,
547da54 T4, 2d6ebe5 matrix rows).
No test changed after either baseline commit (`git diff b553b46..HEAD -- tests/` is empty).
`python3 .claude/scripts/check-security-matrices.py` passes. Rows SH161-SH177 and T219-T228 match the code and name existing tests.
The DoD (Definition of Done) line "Affected tests green; full suite green in CI" is unticked on purpose.

First review, resolved:
- **Fix first 1:** resolved by T3 (c1d17c2). `MemberDelegationRules`, `RoleManagementRules` and `MemberPinService` drop the Owner shortcut on a bound pass and count only the bound location's cells. This is the same narrowing as `AccessGuard.NarrowTo`. Rows T219-T228 prove it. No other Identity rule reads the caller's own levels.
- **Watch out 1:** resolved by T4 (547da54). A malformed `loc_id` now answers 401 `auth.invalid_token`, the same as a forged token (SH177). The B2 Delivered note now states the real mechanism.
- **Watch out 2:** resolved. The T2 Files row in B2 lists `LocationClaimValidator.cs` (new) and `Program.cs`.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Web/Auth/LocationClaimValidator.cs:19-20 · src/RestaurantManagement.Web/Program.cs:105-109 | `context.NoResult()` does not stop the request. JwtBearer returns "no result", so the caller is anonymous, and `UseAuthentication` still calls the next middleware. On an `[Authorize]` endpoint, this is safe. The challenge runs, `OnChallenge` calls `HandleResponse`, and its `WriteProblemAsync` does nothing, because `ProblemResponse.WriteAsync` returns early once `HasStarted` is true. So the answer is never written twice. On an `[AllowAnonymous]` endpoint (for example `POST /auth/refresh`, `/auth/logout` or `/auth/login`), the endpoint still runs after the 401 is sent. Its side effects happen (a refresh token is rotated), and writing its own result then fails. With T2's `context.Fail`, the endpoint would have answered normally. Today nothing signs a malformed `loc_id`, so nobody can reach this. `OnAuthenticationFailed` (forged or expired token) already has the same behaviour, and T4 copied it | In `RejectMalformedAsync`, call `context.Fail("Malformed location claim")` and write nothing. In `OnChallenge`, write `ErrorCodes.InvalidToken`/`"InvalidToken"` when `ctx.AuthenticateFailure is not null`, else keep `Unauthorized`. SH177 stays green, because `/api/v1/menus` is an `[Authorize]` endpoint. Doing the same in `OnAuthenticationFailed` also closes the forged and expired token case |

## Check before merging
- `AccessGuard.cs` narrowing and T3's Identity rules: a bound pass loses the Owner shortcut everywhere. Every "every location" list (for example `/api/v1/menus`), every role edit and every Owner-only action is refused while the organization has another non-closed location. This is the widest behaviour change, and it is intended (scenarios #2, #11, #19-#22).
- `LocationAccessMiddleware.cs`: a bound pass always selects its location, even one of another organization (SH176). No data leaks, because the narrowed grid refuses every check there. This now holds in Identity too (T219-T228).
- `LocationClaimValidator` writes the 401 itself (Watch out 1). `[Authorize]` endpoints stop at the challenge, with no second write. `[AllowAnonymous]` endpoints still run. Nothing can reach this until a bug signs a malformed claim.

## Decisions for you
None

## Pull request description
**Sessions limited to one location (Shared, Web, Identity)**

An access token may now carry a `loc_id` claim. A pass with this claim acts at that location
only. Nothing issues such tokens yet: PIN (Personal Identification Number) sessions come in
slice `2026-11-26-pin-session-tokens`.

- **Shared:** `AppClaimTypes.LocationId` and `ICurrentUser.LocationId` are new. With the claim set, `AccessGuard` decides on a narrowed copy of the grid: only the cells of the bound location, and the Owner flag off. Owner-only checks, other locations and "every location" checks are refused while another non-closed location exists. `LocationAccessMiddleware` selects the bound location when no header (or the same location) is sent. Any other header gets 403 `location.access_denied`.
- **Identity:** member access changes, invitations, role edits and PIN management apply the same narrowing. A bound pass never counts as the Owner. A bound manager may grant only at the bound location. Role edits are refused while another non-closed location exists.
- **Web:** `ClaimsCurrentUser` reads `loc_id`. A `loc_id` that is not an ID makes the token fail with 401 `auth.invalid_token`, the same answer as a forged token. So it never widens into an unrestricted pass.
- **Outcome delivered:** #7, a tablet session can act at its own location only.
- **Risk:** High. This is an auth change in the Shared access guard, which every module uses, and in Identity's own access rules. Tokens without the claim behave as before.
- **Security matrices:** rows SH161-SH177 in `docs/security/shared-matrix.md` and T219-T228 in `docs/security/identity-matrix.md`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
