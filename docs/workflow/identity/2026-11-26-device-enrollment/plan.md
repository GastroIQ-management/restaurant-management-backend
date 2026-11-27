# Plan: Enroll a shared tablet to one location

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 7 (part 3 of 5)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new device credential and a new table
**Kind:** Feature — a manager enrolls a tablet to a location, switches its location or removes it

## Summary
2 tasks in 1 batch. A manager signed in with a password enrolls a tablet to one location
(`POST api/v1/devices`), which answers a device token shown once (stored only as a fingerprint);
devices are listed, moved to another location ("switch location") or revoked. PIN (Personal
Identification Number) sign-in on the device is slice `2026-11-26-pin-sign-in`. Depends on slice
`2026-11-26-location-scoped-sessions` (refuses location-bound tokens). Devices are access data,
never offline: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Enroll and list devices | B1 | P1 | — | #7 |
| 2 | T2 | Switch a device's location and revoke a device | B1 | P1 | T1 | #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New device credential (long random token) |
| T2 | — | — | Revocation of a credential |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Enroll and list devices
- [x] T2 — Switch a device's location and revoke a device

## Assumptions
- Who may enroll, move or revoke: Locations Manage at the location involved (both locations for a move); the Owner always — a tablet is equipment of the location
- Only password sessions manage devices: a location-bound (PIN) token answers 403 — a staff member on the tablet must not re-enroll it
- The device token is 32 random bytes shown once, stored as a SHA-256 fingerprint (the invitation-token helper is reused); it never expires but is revoked by removal
- A closed location cannot get devices (400 `device.location_closed`); the create takes a client `id` like other creates (409 `id.already_used` on reuse)
- Audit entries `device.enrolled`, `device.location_changed`, `device.revoked` — access changes are logged
