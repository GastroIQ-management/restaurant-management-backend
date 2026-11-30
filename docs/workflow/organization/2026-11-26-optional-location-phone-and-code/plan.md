# Plan: Optional location phone number and code

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 1   **Date:** 2026-11-26   **Status:** Done
**Risk:** High — schema change: the locations phone column becomes nullable
**Kind:** Feature — creating a location no longer needs a phone number or a code

## Summary
2 tasks in 2 batches. The onboarding location step never asks for a phone number or a code, so
`phoneNumber` becomes optional on create and edit, and a create without `code` gets the next free
`LOC<n>` code from the server (an edit without `code` keeps the stored one). First slice of the
onboarding request; depends on no other slice. Outcome numbers are the request's item numbers.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Optional phone number and server-generated code | B1 | P1 | — | #1 |
| 2 | T2 | Make optional phone and code offline-capable | B2 | P2 | T1 | #1 |

## Flags
None

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [x] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Optional phone number and server-generated code
- [x] T2 — Make optional phone and code offline-capable

## Assumptions
- Generated code is `LOC` plus the lowest free number in the organization (LOC1, LOC2, …) — short, readable, fits the 10 letters-and-digits rule
- A generated code that loses a race on the unique index is generated again (up to 10 tries, raised from 3 so five creates at once all finish) instead of answering `location.code_already_used`, because the caller never sent a code
- An edit without `code` keeps the stored code; an edit without `phoneNumber` clears it — the code identifies the location, the phone is plain data replaced by the PUT (full update)
- A sent phone number keeps the 20-character limit and gains the registration phone format rule — one phone rule across the API (Application Programming Interface)
