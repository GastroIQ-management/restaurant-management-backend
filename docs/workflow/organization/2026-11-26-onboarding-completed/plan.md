# Plan: Record when the Owner finishes onboarding

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 6b   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — schema change on organizations
**Kind:** Feature — the app resumes onboarding at the right step after sign-in

## Summary
1 task in 1 batch. Organizations gain `onboardingCompletedAt`, null until the Owner finishes the
wizard (Team and Done steps). `POST api/v1/organizations/onboarding/complete` sets it once and
writes an audit entry; every organization response carries it, so after sign-in the app knows
whether to resume (no locations: step 4; locations but not completed: step 5) or open the
dashboard. The next-steps checklist is slice `2026-11-26-setup-progress-endpoint`. Depends on no
other slice. The wizard runs online and the flag is not offline data: no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Onboarding completion on the organization | B1 | P1 | — | #6 |

## Flags
None

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Onboarding completion on the organization

## Assumptions
- Stored on the organization, not the user — onboarding sets up the business; invited members never see the wizard
- Only the Owner may complete onboarding, like editing the organization (OR36)
- Completing again keeps the first time and answers 200 with no new audit entry — a retry from a flaky connection must not fail or move the date
- No `version` is required: it is a one-way, set-once action, so a lost update cannot happen
- One audit entry `organization.onboarding_completed` (before: null, after: the time) — a status change per the domain rules
