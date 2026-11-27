# Plan: Record consent to the Terms of use and Privacy policy

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 9   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new table holding personal data (consent proof with IP address)
**Kind:** Feature — creating an account now requires accepting the current documents

## Summary
2 tasks in 1 batch. Registration and accepting an invitation with a new account require
`termsVersion` and `privacyPolicyVersion`; each creates two consent rows (document, version,
server time, IP (Internet Protocol) address) in the same transaction as the account, as proof
for the LGPD (Lei Geral de Proteção de Dados: Brazil's data protection law). Depends on slice
`2026-11-26-accept-invitation-returns-session` (same request model and accept code). Consent
is account data, never offline: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Consent table and consent at registration | B1 | P1 | — | #9 |
| 2 | T2 | Consent when accepting with a new account | B1 | P1 | T1 | #9 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | Stores personal data (IP address) as proof of consent |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Consent table and consent at registration
- [x] T2 — Consent when accepting with a new account

## Assumptions
- The client sends the versions it showed (free text, required, 20 characters max); the server does not keep a list of current versions — the documents are published by the app, and the proof records what the person saw
- Sending the two versions is the acceptance; a missing or blank version answers 400 and creates no account
- One row per document (terms, privacy policy) in a `user_consents` table, never updated, so a later re-consent adds rows and history is kept
- The IP address (45 characters max, as for sessions) and server time are stored with each row — stronger proof than a timestamp alone
