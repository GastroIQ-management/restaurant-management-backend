# Plan: Member PIN for shared tablets

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 7 (part 1 of 5)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new sign-in credential and schema change on memberships
**Kind:** Feature — staff get a 4-digit PIN (Personal Identification Number) to sign in on a location's tablet

## Summary
2 tasks in 1 batch. Each membership may hold a 4-digit PIN, stored only as a keyed fingerprint.
A member sets their own PIN (`PUT api/v1/members/me/pin`, current password required); a manager
sets or clears a staff member's PIN (`PUT`/`DELETE api/v1/members/{userId}/pin`) under the
existing delegation rules. Signing in with it is slice `2026-11-26-pin-sign-in`; the setup
checklist reads it in `2026-11-26-setup-progress-steps`. Depends on no other slice. Credentials
are never offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | PIN on the membership and the member's own PIN | B1 | P1 | — | #7 |
| 2 | T2 | A manager sets or clears a staff member's PIN | B1 | P1 | T1 | #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New credential (PIN), auth change |
| T2 | — | — | Someone sets another person's credential; delegation rules apply |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — PIN on the membership and the member's own PIN
- [x] T2 — A manager sets or clears a staff member's PIN

## Assumptions
- Decision (review fix round): only the Owner may set or clear the PIN of a member who works at no location; anyone else gets 403 `access.denied`, PIN unchanged — the delegation rules have no location to check for such a member
- PIN per membership (per organization), never per account — a person working for two restaurants has two PINs
- The Owner cannot hold a PIN — a 4-digit code must never unlock unrestricted access; the request names Waiter and Kitchen, and no code checks a role name
- Who may set another member's PIN: whoever may change that member's access (Members Manage at every location the member works at, never the Owner as target, never oneself), the existing delegation rules (T-rows for access edits)
- Refused PINs: not exactly 4 digits, all digits equal (0000), straight runs (1234, 4321) — the most guessed codes
- Stored as a keyed fingerprint with the verification-code key, salted by the membership — with 10,000 possible PINs a slow hash adds nothing if the database leaks, a server-held key does
