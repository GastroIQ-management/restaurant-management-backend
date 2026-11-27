# Review: Public invitation preview

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 warnings, all in test files not touched by this plan)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed (second review): commits 0d2be10 (baseline tests), ea4c3a0 (feature) and b6f53aa (review fix), `git diff 19de50e..HEAD`.
Tests: `git diff 0d2be10..HEAD -- tests/` is empty: no test was edited, deleted, skipped or weakened after the baseline.
Security matrices: `python3 .claude/scripts/check-security-matrices.py` passes. Rows T175-T182 and the W4 change match the code and name tests that exist.

Earlier findings, now closed by b6f53aa:
- Fix first 1: `PreviewAsync` (Preview.cs:10-27) is now 18 lines and only finds the invitation, opens the tenant scope and builds the answer. `ReadInviterNameAsync` (Preview.cs:29-34) is used here and in `SendEmailAsync` (InvitationService.cs:216), so the inviter query is no longer copied. `ReadPreviewLocationsAsync` (Preview.cs:36-58) holds the role, level and name lookups. No change in behaviour: the inviter name is still trimmed for both the preview and the email.
- Watch out 1: role names now sort with `StringComparer.Ordinal` (Preview.cs:54), the same as locations.

The role and level queries now run inside the invitation's tenant scope (before, they ran just before it). They are filtered by invitation ID, and the scope is the invitation's own organization, so the result is the same.

## Check before merging
- **Who may call the endpoint**: `[AllowAnonymous]` on `InvitationsController.Preview` (Controllers/InvitationsController.cs:37-42). Anyone who holds the link can see the organization name, the inviter, the invited email and the location names. This is the intended design. It is safe only because the token is 32 random bytes, it is looked up by its fingerprint, and the Verify rate limit applies (10 requests per 10 minutes per IP (Internet Protocol) address, shared with accept). Scenarios #6, #7 and #9 are the guards. Confirm they are green in CI.
- **Tenant scope for a signed-in caller from another organization**: `_tenantScope.Begin(invitation.OrganizationId)` (Preview.cs:15) wins over the token's `org_id` because `TenantContext` reads the scope first. That is why names come from the invitation's own organization. Scenarios #8 and #9 (T179) cover this.
- **Same refusal for every bad link**: the preview reuses `FindOpenAsync`, so unknown, expired, used, replaced and cancelled links all take the same path to the same 400 as accepting. Never add an earlier exit for one of these cases.

## Decisions for you
None

## Pull request description
**Public invitation preview**

The accept-invitation screen can now show what an invitation offers before the person signs in
or creates an account.

**Identity**
- New public endpoint `POST api/v1/invitations/preview` with body `{ "token": "..." }`. No sign-in is needed.
- It answers 200 with `organizationName`, `inviterName`, `email`, `expiresAt` and `locations: [{ name, roles }]`, sorted by location name. A location that has only levels shows `roles: []`.
- An unknown, expired, used, replaced or cancelled link gets the same 400 `invitation.link_invalid` as accepting, with the same body every time.
- The answer holds no IDs and never the token. The preview is read-only: nothing is claimed, changed, audited or emailed.
- The token is required and has a maximum of 200 characters. The Verify rate limit applies (429 when over it).
- The inviter-name lookup is now one helper, shared by the preview and the invitation email.

**Outcome delivered:** #4 (frontend onboarding gaps of 2026-11-26): the accept screen shows the invitation, and probing tokens learns nothing.

**Risk and flags (from plan.md):** High risk: a new public endpoint that shows invitation data. It reads an invitation across organizations by its token fingerprint. No migration, no new package, no new Shared contract. It uses the existing `IOrganizationLookup` relation.

**Security matrices:** identity-matrix rows T175-T182 added and ✅. web-matrix W4 now lists the invitation preview as a public endpoint.

**Design choice:** the token goes in a POST body, not in `GET ?token=`, so the one-time token stays out of URLs, server logs and browser history.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
