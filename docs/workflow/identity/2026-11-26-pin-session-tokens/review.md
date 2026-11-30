# Review: Short sessions bound to a device's location

**Verdict:** Ready to merge
**Build:** pass   **Tests:** full suite runs in CI — merge only when it is green

Scope reviewed: commits 395157f (baseline tests) to 625e704 on the shared branch
`feat/2026-11-26-onboarding-backend` (8c87a72 T1, 75ebdcb T2, 0cfe12e T1 fix after the test run,
332140c matrix ticks, 625e704 review fix round). This is the second review, after one fix round.
Build: `dotnet build RestaurantManagement.sln`, 0 errors, 6 warnings, all in test files this plan
did not touch. `python3 .claude/scripts/check-security-matrices.py` passes. No package changed.
No test file changed after the baseline commit (`git diff 395157f..625e704 -- tests/` is empty).

Previous findings, all resolved in 625e704:
- Fix first 1 (device read by ID alone): `SessionService.IsPinSessionStillValidAsync` (line 197-198)
  now also matches `d.OrganizationId == token.OrganizationId`.
- Watch out 1: `RefreshTokenService.BuildRow` takes one private `RowSpec` record (line 186-190).
- Watch out 2: `StartPinSessionAsync` and `BuildSessionAsync` share `BuildResultAsync` (line 151).
  Password sessions pass `null` for the location, so their token and answer are unchanged (F31, F33).
- Watch out 3: the `Entities.Sessions` using is in order in `DeviceService` and `MemberPinService`.

Both Delivered notes in `batches/B1.md` record the fix round. Files stay under 300 lines
(`SessionService.cs` 265, `RefreshTokenService.cs` 235).

## Check before merging
- `SessionService.RefreshTokenAsync` / `IsPinSessionStillValidAsync`: this is the only gate that ends a PIN session when its device is removed or moved, or the member's PIN is cleared. It now also refuses a device of another organization. No matrix row or test covers that cross-organization case yet, because no caller can pair them today. Slice `2026-11-26-pin-sign-in` should add that row. The access token still lives up to 15 minutes after a revoke, as the plan's Assumptions accept.
- `RefreshTokenService.BuildRow` / `AbsoluteEnd`: the kind of session (30 minutes and 12 hours, or 7 and 30 days) is chosen only by `DeviceId.HasValue`. A password-session row that gets a `DeviceId` by mistake would silently become short, and a PIN row without one would get 30 days. The 0cfe12e fix shows this path already broke once.
- `StartPinSessionAsync` checks only that the user is active and verified. Membership, account lock, the PIN and the device (including that it belongs to `organizationId`) are left to the caller (slice `2026-11-26-pin-sign-in`). That slice's review must confirm all these checks run before this method is called.

## Decisions for you
None

## Pull request description
**Short PIN sessions bound to a tablet's location (Identity)**

The session service can now start a PIN (Personal Identification Number) session for a member on an enrolled tablet. Its access token carries `org_id` and `loc_id` (the tablet's location). Its refresh token remembers the tablet and the location, ends after 30 idle minutes or 12 hours after sign-in, and keeps `loc_id` on every refresh. Nothing calls it over HTTP yet: slice `2026-11-26-pin-sign-in` does.

Identity:
- `refresh_tokens` gains two optional columns, `location_id` and `device_id` (migration `AddPinSessionFields`).
- `RefreshTokenService`: `IssuePinSessionAsync`, the PIN limits on rotation, `IsPinSessionAsync`, `RevokeForDeviceAsync` and `RevokePinSessionsAsync`. Its clock now comes from `TimeProvider`.
- `SessionService`: `StartPinSessionAsync`. A PIN-session refresh is refused when the tablet is removed, moved, or not in the session's organization, or when the member has no PIN. `select-organization` with a PIN session answers 401 invalid session and changes nothing.
- Moving or removing a tablet ends every session started on it (`device_changed`).
- Setting or clearing a member's PIN ends that member's PIN sessions in that organization only (`pin_changed`). Their password sessions stay.
- The refresh answer has `locationId` for PIN sessions only. Password sessions are unchanged.

Shared: `SecurityOptions.PinSessionInactivityMinutes` (30) and `PinSessionAbsoluteHours` (12).

Outcome delivered: request item 7 (part 4 of 5), a short session for one location only, cut off when the tablet or the PIN changes.

Risk and flags (plan.md): high risk because this is an auth change (new session kind, new revocation triggers) with a schema change on `refresh_tokens`. No new package, no new public endpoint. Security matrix rows L45-L46, F21-F33, S18, T258-T272 and D36 are passing.
