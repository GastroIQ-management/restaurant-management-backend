# Plan: PIN sign-in on an enrolled tablet

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 7 (part 5 of 5)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new public sign-in endpoints with a 4-digit secret
**Kind:** Feature — staff pick their name on the tablet and sign in with their PIN

## Summary
2 tasks in 1 batch. With the device token in the `X-Device-Token` header, the tablet lists who
may sign in at its location (`GET api/v1/auth/pin/members`) and signs a member in with their PIN
(Personal Identification Number) (`POST api/v1/auth/pin/login`), answering a PIN session. Wrong
PINs lock the member after 5 tries and the device after 20 within an hour. Depends on slices
`2026-11-26-postal-code-client-and-rate-limits` (the `PinSignIn` limit) and
`2026-11-26-pin-session-tokens`. Sign-in is never offline: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Members who may sign in on this device | B1 | P1 | — | #7 |
| 2 | T2 | PIN sign-in with lockout | B1 | P1 | T1 | #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New public endpoint (device token only) that lists staff names |
| T2 | — | — | New public sign-in endpoint; lockout rules |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Members who may sign in on this device
- [x] T2 — PIN sign-in with lockout

## Assumptions
- Listed and allowed: active, verified, non-Owner members with a PIN and any level at the device's location — no role name is checked; Waiter and Kitchen presets qualify
- The list shows first name and last-name initial only, with the user ID needed to sign in — enough to pick a name on a shared screen
- Lockout: 5 wrong PINs for a member lock that member's PIN sign-in for 15 minutes on every device; 20 wrong PINs on one device within 60 minutes lock the device for 15 minutes; no email — mirrors the verification lock and blocks trying every member
- Unknown member, member without a PIN, wrong PIN, locked member or device: one 401 `auth.invalid_pin`; unknown or revoked device token: 401 `device.invalid`
- Rate limit: the `PinSignIn` policy (60 per minute per IP (Internet Protocol) address) on both endpoints
