# Scenarios: Record when the Owner finishes onboarding

**Plan:** docs/workflow/organization/2026-11-26-onboarding-completed/plan.md
**Coverage:** 12 scenarios — 3 happy · 4 edge · 1 failure · 3 security · 1 guard
(No `spec.md` exists for this plan; the Outcome is #6 of the plan's source request.)

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | The Owner finishes onboarding: the server time is stored on the organization and returned | `CompleteOnboardingAsync_OwnerFirstTime_StoresServerTimeAndReturnsIt` | `tests/RestaurantManagement.Modules.Organization.Tests/OnboardingServiceTests.cs` |
| 2 | T1 | Happy | The first completion writes one audit entry (before empty, after the time) | `CompleteOnboardingAsync_OwnerFirstTime_RecordsOneOnboardingCompletedEntry` | `tests/RestaurantManagement.Modules.Organization.Tests/OnboardingServiceTests.cs` |
| 3 | T1 | Edge | Completing again keeps the first time and writes no new audit entry | `CompleteOnboardingAsync_AlreadyCompleted_KeepsFirstTimeAndRecordsNothing` | `tests/RestaurantManagement.Modules.Organization.Tests/OnboardingServiceTests.cs` |
| 4 | T1 | Security | An Admin (Locations Manage at every location) or a token with no organization is refused with 403; nothing is set or audited | `CompleteOnboardingAsync_NotTheOwnerOrNoOrganizationInToken_IsRefusedAndSetsNothing` | `tests/RestaurantManagement.Modules.Organization.Tests/OnboardingServiceTests.cs` |
| 5 | T1 | Failure | If the audit entry cannot be written, the completion is kept and the error is logged | `CompleteOnboardingAsync_RecordingFails_KeepsCompletionAndLogsError` | `tests/RestaurantManagement.Modules.Organization.Tests/OnboardingServiceTests.cs` |
| 6 | T1 | Happy | Through the API the Owner gets 200 with the server time, the list shows it, one audit entry exists | `CompleteOnboarding_OwnerFirstTime_Returns200WithServerTimeAndOneAuditEntry` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 7 | T1 | Edge | Through the API a second call answers 200 with the first time and still one audit entry | `CompleteOnboarding_CalledTwice_Returns200WithTheFirstTimeAndOneAuditEntry` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 8 | T1 | Security | Through the API an Admin with Locations Manage at every location gets 403; nothing is set, nothing audited | `CompleteOnboarding_AdminWithLocationsManageAtEveryLocation_Returns403AndSetsNothing` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 9 | T1 | Security | An Owner of two organizations completes only the one in the token; the other keeps null and no audit entry | `CompleteOnboarding_OwnerOfTwoOrganizations_CompletesOnlyTheTokenOrganization` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 10 | T1 | Guard | The organization list and the create answer carry `onboardingCompletedAt` as null for an organization that has not finished | `OrganizationResponses_ListAndCreate_CarryOnboardingCompletedAtAsNull` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 11 | T1 | Edge | After completion, an organization edit answers with the same completion time (never erased or moved) | `EditOrganization_AfterOnboardingCompleted_AnswerKeepsTheCompletionTime` | `tests/RestaurantManagement.Web.Tests/Organization/OrganizationOnboardingEndpointTests.cs` |
| 12 | T1 | Edge | The audit log's fixed list of actions contains `organization.onboarding_completed`, so it can be filtered | `All_FixedListOfAuditedActions_ContainsOrganizationOnboardingCompleted` | `tests/RestaurantManagement.Shared.Tests/Auth/AuditActionsOnboardingTests.cs` |

## Existing tests updated
- `OrganizationTenantEndpointTests.OrganizationEndpoints_NoOrganizationInToken_ReturnsForbiddenOrganizationRequired` (Web.Tests/Organization): new `InlineData` row for `POST /api/v1/organizations/onboarding/complete` (no organization in the token gives 403 `organization.required`, matrix OR12 and OR104). It fails until T1 is built, like a new test (1 case).
- No other existing test changes. `OrganizationService` keeps its constructor (completion lives in the new `OnboardingService`), and no test asserts the exact field list of `OrganizationResponse`. `VersionOpenApiTests` and the idempotency wiring tests cover the new endpoint with no change (the Organization module already has a key store).

## Spec Outcome coverage
| Outcome | Scenarios |
|---|---|
| #6 — the app can tell whether Team and Done were finished (field on every organization response, set once by the Owner, audited) | 1–11 |

## Read closely before approving
- Scenario #4 and the updated OR12 case. A token with no organization must give 403 organization.required, and an Admin with Locations Manage must give 403. These are the role and tenant gates.
- Scenario #9 (OR106). The Owner of two organizations completes only the token organization. The test also checks the other organization's list entry and audit count.
- Scenarios #3 and #7, the repeat call. They must keep the first time and write no second audit entry. Together with scenario #11 they stop an implementation that always overwrites the time.

## Assumptions
- A new class `OnboardingService` with `TimeProvider` as its last constructor argument gives a testable server time — the plan names no clock; `TimeProvider.System` is already registered in `Program.cs`.
- The Owner check comes after the organization-required check (403 both ways), so scenario #4 holds in one test — mirrors `EditOrganizationAsync`.
- Audit payload: `EntityType` "Organization", `EntityId` the organization ID, `Before` null, `After` JSON with an `onboardingCompletedAt` property — the plan says "before: null, after: the time" without a shape.
- The audit entry's actor is not asserted: `AuditEntryDto` carries no user (it comes from the token) — reviewer point 3 dropped.
- Scenario #12 (new, Shared matrix SH159) proves the `AuditActions.All` step of the guide.
- No scenario for an unauthenticated call (401): the global sign-in rule is covered in the Web matrix.
- No migration test: the column is proven by scenarios #6 and #10 running on migrated PostgreSQL.
- Stubs touch `src/` beyond the new service: `[NotMapped] OnboardingCompletedAt` on the entity (so existing Postgres tests do not break before the migration exists), the response property, the `AuditActions.OrganizationOnboardingCompleted` constant, the controller action and the DI registration.
