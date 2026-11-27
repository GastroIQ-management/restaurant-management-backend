# Plan: Check a password-reset code before the new password

**Source:** Request: frontend onboarding gaps of 2026-11-26, nice to have 2 (numbered #11)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new public endpoint that tests a secret code
**Kind:** Feature — the reset screen checks the code on its own step

## Summary
1 task in 1 batch. `POST api/v1/auth/reset-password/check` with `{ email, code }` answers 200
when the code would reset the password, without using it; otherwise the same 401 as a failed
reset. Each wrong check counts toward the same 5-try reset lock, so checking never gives extra
guesses. Depends on no other slice. Not offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Reset-code check | B1 | P3 | — | #11 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New public endpoint testing a secret code |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Reset-code check

## Assumptions
- The check shares the reset failure counter and lock (5 wrong in total lock for 15 minutes) — two endpoints must not double the guesses
- A correct check does not reset the counter; only a completed reset does — otherwise check-then-guess would reset the lock
- Same rate-limit policy as reset (10 per 10 minutes per IP (Internet Protocol) address), shared with it
- Unknown email, wrong, expired or used code, locked or deactivated account: one 401 `InvalidEmailOrResetCode`, as for reset
