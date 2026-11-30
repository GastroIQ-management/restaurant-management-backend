# Review: Member PIN for shared tablets

**Verdict:** Ready to merge
**Build:** pass (0 errors)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed: commits a4ecfed (baseline), 4b0935f (T1), ff14c06 (T2), d3c6a98 (fix from the test run) and 6e2a01c (fix round of the first review). This is the second and final review.

The first review's findings are all closed:
- Fix first 1, member who works at no location: closed with Decision 1 option A. `MemberPinService.RequireCallerIsOwnerAsync` lets only the Owner through. Anyone else gets 403 `access.denied`, which is the same code as the delegation rules, so the answer does not show whether the member has a location. Matrix row T216.
- Fix first 2, no rate limit on `PUT me/pin`: closed. It now uses the per-IP `ChangePassword` policy. Row T217.
- Fix first 3, the PIN in the idempotency hash: closed. The three PIN actions carry `[IgnoreIdempotencyKey]`. Row T218.
- Watch out 1: `MapToResponse` added. Watch out 2: the English fallback was removed, and the code now returns the catalog key.

Checks:
- No test written at the baseline was changed. `git diff a4ecfed..HEAD -- tests/` adds only `MemberPinHardeningEndpointTests.cs`, which tests the review fixes.
- `check-security-matrices.py` passes.
- `MemberPinHardeningEndpointTests` was run on its own: 9 of 9 pass.
- No package was added.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | docs/workflow/identity/2026-11-26-member-pin/scenarios.md:4,6 | The Coverage breakdown still adds up to 25, not 29 (scenario 27 is Happy, scenarios 26, 28 and 29 are Security). Line 6 still lists rows "T194-T196 and T198-T215 … all ❌ except T205", without T216-T218 | Change line 4 to "8 happy · 1 edge · 7 failure · 12 security · 1 guard". Change line 6 to "T194-T196 and T198-T218" and drop "all ❌ except T205" |

Still true from the first review: the PIN never appears in a log or in an exception message. After 6e2a01c it no longer reaches the idempotency store either.

## Check before merging
- `MemberPinService.RequireManagedMemberAsync`: this is still the only gate on setting another person's credential. The Owner-only branch runs before the delegation rules. It does not replace them: the Owner targeting herself is still refused by the rules (self check).
- Migration `20261127022449_AddMemberPin`: it adds two nullable columns to `organization_members`, a table with no real data before launch. The snapshot matches.
- `PUT me/pin` and change-password share one per-IP rate-limit bucket. Using one route counts toward the other's limit. This is intended, because both check the current password.

## Decisions for you
None

## Pull request description
**Member PIN for shared tablets (Identity)**

Staff can now hold a 4-digit PIN to sign in on a location's tablet. Signing in with the PIN comes in a later slice (`2026-11-26-pin-sign-in`).

- **Identity**
  - Each membership gains `pin_hash` and `pin_set_at`. A PIN belongs to one organization: a person who works for two restaurants has two PINs. The PIN is stored only as a keyed fingerprint (HMAC, Hash-based Message Authentication Code), salted with the membership.
  - `PUT api/v1/members/me/pin` `{ pin, currentPassword }`: a member sets their own PIN.
    - A wrong password answers 401. The Owner gets 403 `pin.not_allowed_for_owner`.
    - The route shares the per-IP rate limit of change-password.
  - `PUT` and `DELETE api/v1/members/{userId}/pin`: a manager sets or clears a staff member's PIN.
    - The existing delegation rules apply: Members Manage at every location the member works at, never the Owner, never oneself.
    - Only the Owner may set or clear the PIN of a member who works at no location.
    - A member of another organization answers 404.
  - None of the PIN routes stores an `Idempotency-Key`, so the database never holds a hash of the PIN.
  - PIN rule: exactly 4 digits from 0 to 9, not all the same, not a straight run (1234, 4321). A weak PIN gets a translated 400.
- **Shared**: a new audit action `member.pin_changed` (it never holds the PIN), and translated messages in en, pt and fr.
- **Web**: service registration.

Outcome #7 (this plan's part): a member creates their PIN, and the Owner or a manager sets and clears staff PINs.

Risk: High. This adds a new sign-in credential, and the migration adds two nullable columns to `organization_members`.

Matrix rows: T194-T196, T198-T218 and SH160.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
