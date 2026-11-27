# Review: Accepting an invitation signs the person in

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 existing warnings)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed: commits c901706 (baseline tests), d812c43 (T1), 3a206c6 (T2), c0b5246 (matrix rows ✅),
f5367c7 (T74 test setup), range d6f70ba..HEAD. `python3 .claude/scripts/check-security-matrices.py`
passes. No package, migration, Shared contract or new endpoint added. No secrets in the diff.
No backlog file added. The unticked Overall DoD (Definition of Done) lines are expected: the
affected and full suites run once after all plans on this branch.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Services/Sessions/SessionService.cs:115 | `StartSessionAsync` mints an access token and a refresh token for any `organizationId` it gets, with no membership check. Today the only caller passes the organization just joined, so it is safe. But `SelectOrganizationAsync` (`CanSelectAsync`) and `RefreshTokenAsync` (`IsMemberOfAsync`) both check membership, and slice `2026-11-26-verify-returns-session` will reuse this method. The scenarios file says this case has no test. | Before the verify slice reuses the method, add a guard: `if (!await _organizations.IsMemberOfAsync(user.Id, organizationId)) throw InvalidSession();`. Add a matrix row and a unit test for it. |
| 2 | docs/workflow/identity/2026-11-26-accept-invitation-returns-session/batches/B1.md:60 | The T2 Delivered note still says the T74 test is failing and was left alone. f5367c7 fixed it. | Replace the "Open: ..." sentence with: "The T74 test setup now uses the real `SessionService` (f5367c7, at the user's direction; assertions unchanged)." |
| 3 | docs/security/identity-matrix.md:326 | Row T74 now expects "answers 200 with a session", but its named test only checks `IsSuccessStatusCode`. It does not check 200 or the session. | Reword the Expected text to: "The account is created verified and joins with exactly the invited grid; the session it answers with is covered by T185, T186". |

## Check before merging
- **A public endpoint now issues tokens** (`AuthController.cs:80`, `[AllowAnonymous]`, Verify rate limit). The session starts only after `AcceptWithNewAccountAsync` returns. Every refusal throws first, so no refresh token is stored (T188, T189). The organization comes from the invitation (`InvitationService.Accept.cs:53`), never from the request body. The route is in the idempotency public-writes list (`IdempotencyKeyWiringTests.cs:26`), so no token response is cached or replayed.
- **Login now builds its session through the shared code** (`SessionService.cs:112`, `BuildSessionAsync(user, null, client)`). Arguments and output are unchanged, so the L14 one-or-many rule still applies. The existing login tests in CI prove this.
- **A test file was edited after the baseline** (f5367c7, `InvitationAcceptEndpointTests.cs:77-85`). The user asked for this fix. Only the setup changed: the test now uses the real `SessionService` instead of the factory's stub, which returns null. No assertion changed.

## Decisions for you
None

## Pull request description
**Accepting an invitation now signs the person in**

When someone without an account accepts an invitation, they can now give a phone number, and they
are signed in straight into the organization that invited them. They no longer have to sign in
again after joining.

**Identity**
- `POST api/v1/auth/accept-invitation` takes an optional `phoneNumber`, with the same rules as
  registration: phone format, 20 characters at most, translated error, blank stored as none.
- On success it answers 200 with the login body instead of 204. The access token is for the
  invitation's organization. Web clients get the refresh token in the secure cookie; native apps
  get `refreshToken` and `refreshTokenExpiresAt` in the body.
- New `ISessionService.StartSessionAsync(userId, organizationId, client)` starts a session for an
  explicit organization. Login now builds its session through the same code; its answers are
  unchanged.
- Every refused accept (unknown or used link, email already has an account, already a member,
  second of two concurrent uses) still answers 400, stores no refresh token and sets no cookie.
- The signed-in `POST api/v1/invitations/accept` keeps its 204.

**Outcome delivered:** request item #5 (after accepting, the person is inside the organization
without signing in again).

**Risk and flags:** High. Auth change: a public endpoint now issues sessions (T1, T2). Covered by
identity matrix rows L41, L42, T183–T189, and T74 was updated. The 204 to 200 change inside v1 is
allowed before launch.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
