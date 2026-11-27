# Review: Setup progress for the Done-screen checklist

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 warnings, none in this plan's files)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope of this review: commits 060ec7d (baseline tests), c6e73b4 (T1), f2bdaac (T2), 27fcf02 (matrices and DoD (Definition of Done: the checks that must pass to count as finished)), via `git diff e8e26aa..HEAD`.

Checked and clean:
- Completeness: T1 and T2 ticked, both Delivered notes written, DoD ticked except the affected/full suite line (unticked by design). Outcome #8 delivered for the contract, the endpoint and the `menu` step.
- Tests: `git diff 060ec7d..HEAD -- tests/` is empty. No test edited, deleted, skipped or weakened.
- Scope and structure: every new file is in a task's "Files" row. `SetupProgressService` in `Services/Organizations/` is the accepted deviation. `Shared/Services/Setup/` is a new feature subfolder in an already grouped folder, as the plan names it. `Menu/Services/` stays flat at 9 files. No migration, no package, no amended commits.
- Architecture: Organization never touches Menu data. Menu implements the Shared contract and Web registers it (`IOrganizationLookup` pattern). No `IgnoreQueryFilters`.
- Security: the organization comes only from the token (`ITenantContext`). The Owner check runs before any source is asked. Admin and no-organization rejections have tests. Cross-tenant tests exist at unit and endpoint level. No secrets or personal data.
- Security matrices: `check-security-matrices.py` passes. OR108-OR111 and M95-M96 say what the code does, and each ✅ names an existing test that checks its Expected result.
- Module relations: `docs/workflow/context-map.md` has the `Organization -> Menu: ISetupStepSource` row.
- Commits: one per task, Conventional Commits, scenario numbers in each body.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Menu/Services/MenuSetupStep.cs:21-22 | `IsDoneAsync` ignores its `organizationId` parameter and relies only on the token's query filter. A future caller that passes another id (or runs without a token) gets a silent wrong answer, and the contract reads as if the id is honoured. | Use `_menuDb.Menus.AnyAsync(m => m.OrganizationId == organizationId, cancellationToken)`. The query filter stays as a second guard, and the existing tests still hold. |

## Check before merging
- `src/RestaurantManagement.Shared/Services/Setup/ISetupStepSource.cs`: this is a new Shared contract (high risk in the plan). The slice `2026-11-26-setup-progress-steps` (Tables, Payments, Identity) builds on its shape (`Key`, `Order`, `IsDoneAsync`), so later changes ripple across modules.
- `src/RestaurantManagement.Modules.Organization/Services/Organizations/SetupProgressService.cs:37-46`: the order of the checks is the rule. Organization required, then not found, then `RequireOwnerAsync`, then the sources. A reorder would let a non-Owner trigger other modules' queries.
- `src/RestaurantManagement.Web/Program.cs:335`: each step exists only if it is registered here. A missing registration drops the step from the answer without an error.

## Decisions for you
None

## Pull request description
**Setup progress for the Done-screen checklist**

The Owner's dashboard can now ask one endpoint which next setup steps are done.
`GET api/v1/organizations/setup-progress` returns `onboardingCompletedAt` and an ordered list
of steps, each `{ key, done }`. This slice ships the first step, `menu`. It is done once the
organization has at least one menu.

What changed per module:
- **Shared:** new cross-module contract `ISetupStepSource` (`Key`, `Order`, `IsDoneAsync`). Each module reports its own step, so Organization never reads another module's data.
- **Organization:** new `SetupProgressService` and the `GET setup-progress` action on `OrganizationController`. Owner only. Uses the token organization only.
- **Menu:** `MenuSetupStep` (key `menu`, order 1) answers through the Menu tenant filters.
- **Web:** registers `ISetupProgressService` and `MenuSetupStep`.
- **Docs:** Organization matrix section 11 (OR108-OR111), Menu matrix section 8 (M95-M96), and the context-map row Organization -> Menu.

Outcome delivered: request item #8. The checklist reads one answer, and the "menu" step shows done once a menu exists.

Risk and flags (from `plan.md`):
- High risk: new Shared contract read across modules.
- Rejections: an Admin with Manage everywhere gets 403. A token with no organization gets 403 `organization.required`.
- Tenancy: an Owner of two organizations sees only the token organization's completion time and steps.
- Read-only and online: no offline work.

Not in this slice: the `tables`, `paymentMethods` and `staffPins` steps come in `2026-11-26-setup-progress-steps`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
