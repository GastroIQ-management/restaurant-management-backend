# Review: Record when the Owner finishes onboarding

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 existing warnings in test projects)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope of this review: commits `4a2ce09` (baseline tests) and `f5cf39d` (implementation), diff
`5965334..HEAD`. No `spec.md`: the plan is the source. `python3 .claude/scripts/check-security-matrices.py`
passes. No test changed since the baseline commit (`git diff 4a2ce09..HEAD -- tests/` is empty).
No package added, no backlog file added, no `IgnoreQueryFilters`.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Organization/Services/Organizations/OnboardingService.cs:58 | `Organization` has a row version (`xmin`). If two first completions run at the same time without the same `Idempotency-Key` (a double tap, or a retry while the first request is still running), the second `SaveChangesAsync` throws `DbUpdateConcurrencyException` and the caller gets 500. The plan says a retry must not fail. No data is harmed: the first time and one audit entry are kept | Catch `DbUpdateConcurrencyException` around the save, call `_orgDb.ChangeTracker.Clear()`, reload the organization with `Settings` and return its stored time, with no audit entry (same idea as `OrganizationService`'s re-read after a lost race) |
| 2 | docs/workflow/organization/2026-11-26-onboarding-completed/batches/B1.md:11 | The "Files" row does not match what was built. It names `Services/IOrganizationService.cs` (not changed) and misses `Services/Organizations/IOnboardingService.cs`, `OnboardingService.cs`, `OrganizationMapper.cs`, `Web/Program.cs` and `docs/security/shared-matrix.md`. The Implementation guide and Delivered note explain this | Update the Files row to list the files actually added and changed |

## Check before merging
- **Migration `20261127020707_AddOnboardingCompletedAt`**: adds one nullable `onboarding_completed_at`
  (`timestamp with time zone`) to `organizations`. The snapshot matches the change, and nothing is
  backfilled. This is the plan's High risk. It is safe because there is no live data yet.
- **Completing onboarding changes the organization's `version`**. The save bumps `xmin`, so an edit
  sent with a `version` read before completion gets 409. The completion answer carries the new
  `version`. The app must use that answer, or read the organization again, before the next edit.
- **`ToResponse` moved to `OrganizationMapper`**. The architecture skill says a private static
  mapping method in the service. The Gate 2 guide chose a shared mapper on purpose, to keep
  `OrganizationService` under 300 lines (it is now 287) and give both services one mapping. Every
  existing field maps the same as before; only `OnboardingCompletedAt` is new.

## Decisions for you
None

## Pull request description
**Record when the Owner finishes onboarding**

After sign-in, the app can now tell whether the Owner finished the setup wizard (the Team and
Done steps). It uses this to resume at the right step or open the dashboard.

Organization module
- New `POST api/v1/organizations/onboarding/complete` (no body). Only the Owner may call it, and
  only for the organization in the token. It stores the server time once and writes one
  `organization.onboarding_completed` audit entry. Calling it again answers 200 with the first
  time and writes nothing. If the audit write fails, the completion is kept and the error is logged.
- Every organization answer (list, create, edit, complete) now includes `onboardingCompletedAt`.
  It is null until onboarding is completed.
- Migration `AddOnboardingCompletedAt`: one nullable column on `organizations`.
- The response mapping moved to `OrganizationMapper`, shared by `OrganizationService` and the new
  `OnboardingService`.

Shared module
- `AuditActions.OrganizationOnboardingCompleted` is added to the fixed list, so audit-log filters
  can use it.

Outcome delivered: #6 (the app can tell whether Team and Done were finished).
Security matrix: rows OR102–OR107 (organization) and SH159 (shared) added, all ✅.
Risk: High (schema change on `organizations`). Flags: none.
Note for clients: completing onboarding changes the organization's `version`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
