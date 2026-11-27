# Plan: Sessions limited to one location

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 7 (part 2 of 5)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — auth change in the Shared access guard used by every module
**Kind:** Feature — adds an access rule: a location-bound token acts at its location only

## Summary
4 tasks in 3 batches. A token may carry a `loc_id` claim. With it, the access guard narrows the
member's grid to that location (levels elsewhere count as None, the Owner flag counts as false),
and the location header defaults to that location and refuses any other. Nothing issues such
tokens yet: PIN (Personal Identification Number) sessions come in slice
`2026-11-26-pin-session-tokens`. Depends on no other slice. Not offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Location claim narrows the access guard and the location header | B1 | P1 | — | #7 |
| 2 | T2 | The host reads the location claim | B2 | P1 | T1 | #7 |
| 3 | T3 | Identity's own access rules honour the bound location | B3 | P1 | T2 | #7 |
| 4 | T4 | A malformed location claim answers like a forged token | B3 | P2 | T2 | #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Auth change: new claim changes every access decision that carries it |
| T2 | — | — | Auth change: claim read from the signed token only |
| T3 | — | — | Auth change: member access, invitation, role and PIN rules narrowed by the claim |
| T4 | — | — | Auth change: uniform 401 body for every rejected token |

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Location claim narrows the access guard and the location header
- [x] T2 — The host reads the location claim
- [x] T3 — Identity's own access rules honour the bound location
- [ ] T4 — A malformed location claim answers like a forged token

## Assumptions
- A location-bound token never counts as the Owner — Owner-only actions (organization edit, location create or close) stay on password sessions
- Actions across locations ("every location", "at every location involved") are refused unless the only location involved is the bound one — the grid elsewhere is None
- No `X-Location-Id` header means the bound location; a different header answers 403 `location.access_denied`, the existing code
- Tokens without the claim behave exactly as today — every existing test stays green unchanged
- T3 and T4 were added after the first review (review.md, Fix first 1 and Watch out 1), Decision 1 option A, taken by the main session under the user's end-to-end authorization
