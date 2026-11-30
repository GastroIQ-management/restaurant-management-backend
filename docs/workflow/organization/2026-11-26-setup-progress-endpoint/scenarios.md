# Scenarios: Setup progress for the Done-screen checklist

**Plan:** docs/workflow/organization/2026-11-26-setup-progress-endpoint/plan.md
**Coverage:** 17 scenarios — 5 happy · 3 edge · 4 failure · 5 security · 0 guard

Test projects: `Org` = `tests/RestaurantManagement.Modules.Organization.Tests/`, `Menu` = `tests/RestaurantManagement.Modules.Menu.Tests/`, `Web` = `tests/RestaurantManagement.Web.Tests/`.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Security | An Admin, or a token with no organization, is refused (403) and no step source is asked | `GetSetupProgressAsync_NotTheOwnerOrNoOrganizationInToken_IsRefusedAndAsksNoSource` | `Org/SetupProgressServiceTests.cs` |
| 2 | T1 | Happy | Sources registered out of order come back one step each, sorted by order, with their own done flag | `GetSetupProgressAsync_SourcesRegisteredOutOfOrder_ReturnsOneStepPerSourceSortedByOrder` | `Org/SetupProgressServiceTests.cs` |
| 3 | T1 | Edge | No source registered gives an empty step list and the completion time | `GetSetupProgressAsync_NoSourceRegistered_ReturnsEmptyStepsAndTheCompletionTime` | `Org/SetupProgressServiceTests.cs` |
| 4 | T1 | Security | An Owner of two organizations gets the token organization's time and sources are asked about it only | `GetSetupProgressAsync_OwnerOfTwoOrganizations_AsksSourcesAboutAndReturnsTheTokenOrganizationOnly` | `Org/SetupProgressServiceTests.cs` |
| 5 | T1 | Edge | An organization that has not finished onboarding shows a null completion time | `GetSetupProgressAsync_OnboardingNotCompleted_ReturnsNullCompletionTime` | `Org/SetupProgressServiceTests.cs` |
| 6 | T2 | Failure | With no menu the menu step is not done | `IsDoneAsync_OrganizationHasNoMenu_ReturnsFalse` | `Menu/MenuSetupStepTests.cs` |
| 7 | T2 | Happy | With one menu the menu step is done | `IsDoneAsync_OrganizationHasOneMenu_ReturnsTrue` | `Menu/MenuSetupStepTests.cs` |
| 8 | T2 | Security | Another organization's menu never makes this organization's step done | `IsDoneAsync_OnlyAnotherOrganizationHasAMenu_ReturnsFalse` | `Menu/MenuSetupStepTests.cs` |
| 9 | T2 | Happy | The step is called `menu` and comes first | `KeyAndOrder_MenuStep_AreMenuAndFirst` | `Menu/MenuSetupStepTests.cs` |
| 10 | T1 | Security | An Admin with Manage everywhere gets 403 over HTTP | `GetSetupProgress_AdminWithManageAtEveryLocation_Returns403` | `Web/Organization/OrganizationSetupProgressEndpointTests.cs` |
| 11 | T1 | Failure | A token with no organization gets 403 organization required over HTTP | `GetSetupProgress_TokenWithNoOrganization_Returns403OrganizationRequired` | `Web/Organization/OrganizationSetupProgressEndpointTests.cs` |
| 12 | T1 | Happy | The Owner gets 200 with a null completion time and a list of steps | `GetSetupProgress_OwnerBeforeOnboardingCompleted_Returns200WithNullTimeAndAStepList` | `Web/Organization/OrganizationSetupProgressEndpointTests.cs` |
| 13 | T1 | Security | Owner of two organizations, one completed: each token sees only its own completion time | `GetSetupProgress_OwnerOfTwoOrganizationsOneCompleted_ReturnsTheTokenOrganizationsTimeOnly` | `Web/Organization/OrganizationSetupProgressEndpointTests.cs` |
| 14 | T2 | Failure | Through the endpoint, an organization with no menu lists the menu step as not done | `GetSetupProgress_OrganizationWithNoMenu_ListsTheMenuStepNotDone` | `Web/Menu/MenuSetupStepEndpointTests.cs` |
| 15 | T2 | Happy | Through the endpoint, an organization with a menu lists the menu step as done | `GetSetupProgress_OrganizationWithAMenu_ListsTheMenuStepDone` | `Web/Menu/MenuSetupStepEndpointTests.cs` |
| 16 | T2 | Security | Through the endpoint, a menu of the Owner's other organization leaves the step not done | `GetSetupProgress_OnlyTheOwnersOtherOrganizationHasAMenu_ListsTheMenuStepNotDone` | `Web/Menu/MenuSetupStepEndpointTests.cs` |
| 17 | T1 | Failure | A token organization with no stored row is refused as not found (404) and no step source is asked | `GetSetupProgressAsync_TokenOrganizationHasNoRow_ThrowsNotFoundAndAsksNoSource` | `Org/SetupProgressServiceTests.cs` |

## Spec Outcome coverage
There is no spec file; the Outcome is request item #8 of the plan.

| Outcome | Scenarios |
|---|---|
| #8 The checklist reads one answer: completion time and ordered steps, Owner only, token organization only | 1-5, 10-13, 17 |
| #8 The "menu" step shows done once a menu exists | 6-9, 14-16 |

## Existing tests updated
None. No existing test builds a service whose constructor changes (logic lives in a new `SetupProgressService`), no test counts registrations, and no host test lists endpoints. The Web.Tests files `IdempotencyKeyEndpointTests.cs` and `IdempotencyKeyPostgresTests.cs` are the user's own changes and were not touched.

## Read closely before approving
- Scenarios 1, 10 and 11: the Owner-only rule and the 403 for no organization (OR108). Sources must not be asked before the Owner check.
- Scenarios 4 and 13: the Owner of two organizations gets only the token organization's time (OR110).
- Scenarios 8 and 16: another organization's menu never makes the step done (M96). The unit test depends on the Menu query filter.

## Assumptions
- Logic goes in a new `SetupProgressService` / `ISetupProgressService` in `Services/Organizations/` instead of `OrganizationService`, because organization services now live in subfolders and a new service leaves existing constructors and tests unchanged. Recommended option taken.
- Paths in the plan are stale (`Services/IOrganizationService.cs` etc.); the current layout is followed.
- Matrix IDs: OR108-OR111 (Organization, new section 11) and M95-M96 (Menu, new section 8), all ❌ until built. The context-map `Through` row `Organization -> Menu: ISetupStepSource` was added now.
- Step ordering and completion time are checked in unit tests; Web tests do not assert the exact step list of T1 because T2 adds `menu`.
- The endpoint is not stubbed: until T1 is built, endpoint tests fail with 404 (a failed assertion) rather than a 500.
- Unit scenario 1 fails now because the stub throws `NotImplementedException` instead of a 403 `BusinessException`.
- No spec.md exists; Outcomes come from the plan.
- The "no token" 401 case is not added: the global fallback authorization policy already covers it for every endpoint.
