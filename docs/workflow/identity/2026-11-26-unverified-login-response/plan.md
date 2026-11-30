# Plan: Tell an unverified account to verify, once its password is proven

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 6a   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — reverses a security rule (L5, L38: unverified folded into the generic 401)
**Kind:** Feature — an unverified owner who signs in is sent back to the verify step

## Summary
1 task in 1 batch. Login answers 403 `auth.email_not_verified` only when the account exists, is
active, is not locked and the password is correct, but the email is not verified; it still issues
no token. Every other failure keeps the one generic 401. Only someone who knows the password
learns the account exists, so enumeration stays closed. Depends on no other slice. Not offline
data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Distinct answer for an unverified account with the right password | B1 | P1 | — | #6 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Auth change: reverses matrix rows L5 and L38 and the Identity `CLAUDE.md` rule |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Distinct answer for an unverified account with the right password

## Assumptions
- 403 with code `auth.email_not_verified` and a translated message — the request is understood but not allowed yet, distinct from bad credentials
- A deactivated account with the right password keeps the generic 401 — only verification is something the person can fix
- No email is sent by login; the app moves to the verify step and calls `resend-verification` — login keeps doing the same work in every case
- The correct password neither counts as a failure nor clears the address count — the sign-in did not succeed
