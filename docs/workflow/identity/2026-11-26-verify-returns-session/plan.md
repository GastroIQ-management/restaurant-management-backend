# Plan: Verifying the email signs the owner in

**Source:** Request: frontend onboarding gaps of 2026-11-26, nice to have 1 (numbered #10)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — auth change: a public endpoint starts sessions
**Kind:** Feature — after the code, the owner goes straight to creating the organization

## Summary
1 task in 1 batch. A correct code on `POST api/v1/auth/verify` answers a session like login
(access token, refresh token in the cookie for the web or in the body for native apps; no
organization yet) instead of a message. Every refusal keeps today's one 401 and issues nothing.
Depends on slice `2026-11-26-accept-invitation-returns-session` (`StartSessionAsync`). Not
offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Session on successful verification | B1 | P3 | — | #10 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Auth change: verification code becomes a sign-in factor |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Session on successful verification

## Assumptions
- Safe enough: the code is single-use, 6 digits, expires in 10 minutes and locks after 5 wrong tries (V2–V6), and the password was set at registration minutes before
- A deactivated account with a correct code is verified but gets no session (generic 401) — same gate as login
- The success message moves out of the body; the answer is the login shape
- The rate limit stays the verify policy (10 per 10 minutes per IP (Internet Protocol) address)
