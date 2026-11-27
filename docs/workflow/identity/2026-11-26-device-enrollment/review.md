# Review: Enroll a shared tablet to one location

**Verdict:** Ready to merge
**Build:** pass   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Second (final) review. Scope: this plan's commits only, f18856f (baseline tests) to 414d624 (`git diff bc2ae93..HEAD`). Build: 0 errors, 6 warnings, all in existing test files outside this plan. `python3 .claude/scripts/check-security-matrices.py` passes. No package added.

Fix round (414d624), checked against the first review:
- Fix first 1 (audit write not wrapped): fixed. `DeviceService.RecordAsync` (DeviceService.cs:207-225) catches and logs the error, with the same "why" comment as `MemberPinService`. The logger is an optional last constructor parameter with a `NullLogger` fallback. Dependency injection (Program.cs:345) still passes the real logger. The log line names the action and device ID only, never the token.
- Fix first 2 (no name maximum length): fixed. `Device.NameMaxLength = 100`, `[MaxLength]` on `EnrollDeviceRequest.Name` with the existing `MaxLengthAttribute_ValidationError` key, `HasMaxLength` in `ConfigureDevices`. Migration regenerated as `20261127144036_AddDevices` (`character varying(100)`), and the old one is removed.
- Watch out 1 (same-location move): fixed. The no-op return comes after the bound-pass, device, location and access checks (DeviceService.cs:117-118), so it opens no path around a refusal.
- Watch out 2 (`UserId ?? Guid.Empty`): fixed. It now throws `Unauthorized` (DeviceService.cs:64-65).

Tests: `git diff f18856f..HEAD -- tests/` adds only one new file, `Web.Tests/Identity/DeviceEnrollNameLengthEndpointTests.cs` (scenario #30, row T257, `[Trait("Rule", "T257")]`). No test was edited, deleted, skipped or weakened. Putting it in a new file keeps the baseline files untouched.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | docs/workflow/identity/2026-11-26-device-enrollment/scenarios.md:4 | The Coverage line still says "29 scenarios — … 6 failure". Scenario #30 makes it 30 scenarios and 7 failures. | Change it to `30 scenarios — 6 happy · 3 edge · 7 failure · 14 security · 0 guard`. |
| 2 | docs/workflow/identity/2026-11-26-device-enrollment/batches/B1.md:36 | The T1 Delivered note still names migration `20261127143429_AddDevices` near its start. Later in the same note it says the migration was regenerated as `20261127144036_AddDevices`. | Replace the first migration name with `20261127144036_AddDevices`. |

## Check before merging
- Row T257 is ✅, but the Delivered notes do not say the new name-length test was run. The new test and the other device tests are proven only when CI is green.
- The device token, a new credential. It appears only in `EnrolledDeviceResponse` and is stored as a SHA-256 fingerprint with a unique index. It is not in any audit entry or log line (including the new error log). Enroll has `[IgnoreIdempotencyKey]`. Revocation only sets `RevokedAt`. Nothing checks the token until slice `2026-11-26-pin-sign-in`.
- Migration `20261127144036_AddDevices` adds only the new `devices` table, and existing tables are unchanged.

## Decisions for you
None

## Pull request description
**Enroll a shared tablet to one location (Identity)**

A manager signed in with a password can enroll a shared tablet to one location, list tablets, move a tablet to another location and remove (revoke) it. Enrolling answers a long random device token once. Only its fingerprint is stored. PIN (Personal Identification Number) sign-in on the tablet comes in a later slice.

What changed
- Identity: new `Device` entity and `devices` table (migration `AddDevices`, name limited to 100 characters). New `DevicesController` with these routes:
  - `POST api/v1/devices`: enroll. The answer carries the token, and the route ignores the idempotency key.
  - `GET api/v1/devices`: list. Never shows a token.
  - `PUT api/v1/devices/{deviceId}/location`: move. A move to the current location changes nothing.
  - `DELETE api/v1/devices/{deviceId}`: revoke. The row is kept with its revoked time.
  New error codes: `device.location_closed` (400) and `device.not_found` (404). A failed audit write is logged and does not fail the request.
- Shared: audit actions `device.enrolled`, `device.location_changed` and `device.revoked`, plus en, pt and fr messages.
- Web: one service registration.

Rules
- Enroll and revoke need Locations Manage at the tablet's location. A move needs Locations Manage at both locations. The Owner may always do all three.
- The list shows tablets only at locations where the caller has Locations Read.
- A location-bound (PIN) session gets 403 on all four routes.
- Another organization's location answers 404. A missing, revoked or other organization's tablet answers 404, and this check comes before the access check.
- A closed location cannot receive tablets. A blank name or a name over 100 characters is refused with 400.

Outcome delivered: request item #7 (part 3 of 5), "a tablet is tied to one location", including switching location and removing a lost tablet.

Risk and flags: High. This adds a new device credential and a new table. Security flags: a new long random token (T1) and revocation of a credential (T2). Matrix rows: Identity T229-T257 and Shared SH178.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
