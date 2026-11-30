# Plan: Public invitation preview

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 4   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new public endpoint that shows invitation data
**Kind:** Feature — the accept-invitation screen shows who invites whom, where and until when

## Summary
1 task in 1 batch. `POST api/v1/invitations/preview` takes the invitation token in the body and
answers the organization name, the inviter's name, the invited email, each location with its
role names, and the expiry. Only an open invitation answers; every other token gets the same
refusal as accepting. Read-only: nothing is claimed, changed or audited. Depends on no other
slice. Invitations are not offline data (online sign-up flow): no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Invitation preview by token | B1 | P1 | — | #4 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New public endpoint; reads an invitation across organizations by token fingerprint |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Invitation preview by token

## Assumptions
- POST with the token in the body instead of the suggested `GET ?token=` — keeps the one-time token out of addresses, server logs and browser history
- Unknown, expired, used, replaced and cancelled tokens all answer 400 `invitation.link_invalid`, the same as accepting (T69) — the answer never tells which case it was
- Rate limit: the existing verify policy (10 per 10 minutes per IP (Internet Protocol) address), shared with accept — the 32-byte random token already makes guessing hopeless
- The answer carries no IDs (invitation, organization, user, location) — the screen needs names only, and IDs would help nobody but a prober
- Location names are read through `IOrganizationLookup` inside the invitation's tenant scope — the existing Identity-to-Organization relation, no new contract
