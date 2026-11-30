# Plan: Short sessions bound to a device's location

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 7 (part 4 of 5)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — auth change: new session kind, schema change on refresh tokens
**Kind:** Feature — PIN (Personal Identification Number) sessions are short, location-bound and end when their device or PIN changes

## Summary
2 tasks in 1 batch. The session service can start a PIN session: an access token with `org_id`
and `loc_id` (the device's location) and a refresh token that remembers the device and location,
ends 30 minutes after its last use and 12 hours after sign-in, and keeps `loc_id` on every
refresh. Moving or revoking a device, or changing or clearing a member's PIN, ends the PIN
sessions concerned. Nothing calls it from outside yet: slice `2026-11-26-pin-sign-in` does.
Depends on slices `2026-11-26-accept-invitation-returns-session`, `2026-11-26-member-pin`,
`2026-11-26-location-scoped-sessions` and `2026-11-26-device-enrollment`. Sessions are never
offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Issue and refresh a location-bound PIN session | B1 | P1 | — | #7 |
| 2 | T2 | End PIN sessions when the device or the PIN changes | B1 | P1 | T1 | #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Auth change: new session kind and claim |
| T2 | — | — | Auth change: session revocation triggers |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Issue and refresh a location-bound PIN session
- [x] T2 — End PIN sessions when the device or the PIN changes

## Assumptions
- PIN session: access token 15 minutes (as today), refresh ends after 30 minutes without use and 12 hours after sign-in — one shift on a shared tablet, versus 7 and 30 days for password sessions
- The limits are options with these defaults (`SecurityOptions`), not new shipped settings — same pattern as the other session limits
- A refresh of a PIN session is refused (and the new token revoked) when the device is revoked or moved, or the member no longer has the PIN the session started with
- Choosing another organization is refused for a PIN session (`select-organization` answers 401 invalid session) — the device belongs to one organization
