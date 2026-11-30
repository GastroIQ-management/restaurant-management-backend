# Plan: Accepting an invitation signs the person in

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 5   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — auth change: a public endpoint starts sessions
**Kind:** Feature — the new member is signed in after accepting, and gives a phone number

## Summary
2 tasks in 1 batch. `POST api/v1/auth/accept-invitation` takes an optional `phoneNumber` (same
rules as registration) and answers 200 with a session exactly like login (access token for the
invitation's organization; refresh token in the cookie for the web, in the body for native apps)
instead of 204. A shared `StartSessionAsync` in the session service issues it, reused by slice
`2026-11-26-verify-returns-session`. Depends on no other slice. Accounts are not offline data:
no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Session start shared by sign-in flows | B1 | P1 | — | #5 |
| 2 | T2 | Accept with a new account: phone number and session | B1 | P1 | T1 | #5 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Auth change: sessions issued outside login |
| T2 | — | — | Auth change: public endpoint now answers with tokens |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Session start shared by sign-in flows
- [x] T2 — Accept with a new account: phone number and session

## Assumptions
- Phone number stays optional, as at registration — the design asks for it, but a missing number must not block joining
- The session's organization is the invitation's organization, set explicitly, not chosen by membership count
- The answer changes from 204 to 200 inside v1 — allowed before launch (root `CLAUDE.md`)
- The signed-in `POST api/v1/invitations/accept` keeps its 204: that person already has a session
