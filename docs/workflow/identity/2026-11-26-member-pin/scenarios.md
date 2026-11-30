# Scenarios: Member PIN for shared tablets

**Plan:** docs/workflow/identity/2026-11-26-member-pin/plan.md (from a request: no spec.md; the plan's Expected result and DoD (Definition of Done: the checks a task must pass to count as finished) are the source)
**Coverage:** 29 scenarios (26-29 added by the review fix round) — 7 happy · 1 edge · 7 failure · 9 security · 1 guard

Tests marked "unit" run on SQLite in `tests/RestaurantManagement.Modules.Identity.Tests/`; "endpoint" tests run on PostgreSQL in `tests/RestaurantManagement.Web.Tests/Identity/`. Matrix rows are in `docs/security/identity-matrix.md` (T194-T196 and T198-T215) and `docs/security/shared-matrix.md` (SH160), all ❌ except T205.

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Failure | A PIN that is not 4 digits, is one digit repeated, or is a straight run up or down is refused by the PIN rule | `Validate_MalformedOrGuessablePin_IsRefused` | `PinRulesAttributeTests.cs` (unit) |
| 2 | T1 | Happy | Any other 4 digits (4821, 1243) pass the PIN rule | `Validate_FourDigitsThatAreNotGuessable_IsAccepted` | `PinRulesAttributeTests.cs` (unit) |
| 3 | T1 | Happy | A member's own PIN is stored only as a keyed fingerprint salted by the membership, with the time it was set | `SetOwnAsync_ValidPin_StoresAKeyedFingerprintSaltedByTheMembershipAndNeverThePin` | `MemberPinOwnServiceTests.cs` (unit) |
| 4 | T1 | Edge | The same PIN in two organizations of one person gives two different fingerprints | `SetOwnAsync_SamePinInTwoOrganizations_StoresADifferentFingerprintForEachMembership` | `MemberPinOwnServiceTests.cs` (unit) |
| 5 | T1 | Security | Setting a PIN writes one `member.pin_changed` audit entry naming the member, never the PIN | `SetOwnAsync_ValidPin_RecordsOneAuditEntryNamingTheMemberAndNeverThePin` | `MemberPinOwnServiceTests.cs` (unit) |
| 6 | T1 | Security | `member.pin_changed` is one of the fixed audited actions, so the audit log can filter on it | `All_FixedListOfAuditedActions_ContainsMemberPinChanged` | `tests/RestaurantManagement.Shared.Tests/Auth/AuditActionsMemberPinTests.cs` |
| 7 | T1 | Failure | A wrong current password answers 401 and leaves the PIN as it was | `SetOwnPin_WrongCurrentPassword_ReturnsUnauthorizedAndKeepsThePin` | `MemberPinEndpointTests.cs` |
| 8 | T1 | Security | The Owner cannot hold a PIN: 403 with `pin.not_allowed_for_owner`, nothing stored | `SetOwnPin_Owner_ReturnsForbiddenWithTheOwnerCodeAndStoresNothing` | `MemberPinEndpointTests.cs` |
| 9 | T1 | Failure | No organization in the token: 403, nothing stored | `SetOwnPin_NoOrganizationInTheToken_ReturnsForbiddenAndStoresNothing` | `MemberPinEndpointTests.cs` |
| 10 | T1 | Failure | A missing, repeated, run or malformed PIN answers 400 on `Pin` and keeps the stored PIN (5 cases) | `SetOwnPin_WeakOrMalformedPin_ReturnsBadRequestOnPinAndKeepsThePin` | `MemberPinEndpointTests.cs` |
| 11 | T1 | Failure | The PIN error is translated (Portuguese differs from English) | `SetOwnPin_WeakPinInPortugueseAndEnglish_AnswersInTheRequestedLanguage` | `MemberPinEndpointTests.cs` |
| 12 | T1 | Happy | A valid PIN and the right password answer 200 `{ userId, hasPin, pinSetAt }` for the caller and store a fingerprint | `SetOwnPin_ValidPinAndPassword_Returns200WithHasPinAndTimeAndStoresTheFingerprint` | `MemberPinEndpointTests.cs` |
| 13 | T1 | Security | The readable PIN is never in the answer, the database or the audit entry | `SetOwnPin_ValidPin_ReadablePinIsNeverInTheAnswerTheDatabaseOrTheAuditLog` | `MemberPinEndpointTests.cs` |
| 14 | T1 | Guard | Without an access token all three PIN routes answer 401 (passes today: the controller already requires sign-in) | `PinRoutes_NoAccessToken_ReturnUnauthorized` | `MemberPinEndpointTests.cs` |
| 15 | T2 | Happy | A manager's set stores the fingerprint after asking the delegation rules about the member and every location they work at | `SetAsync_MemberWorksAtTwoLocations_AsksTheRulesAboutBothAndStoresTheFingerprint` | `MemberPinManageServiceTests.cs` (unit) |
| 16 | T2 | Failure | When the delegation rules refuse, nothing is stored and no audit entry is written | `SetAsync_RulesRefuse_StoresNothingAndWritesNoAuditEntry` | `MemberPinManageServiceTests.cs` (unit) |
| 17 | T2 | Happy | The Owner sets a Waiter's PIN: 200, fingerprint stored, one audit entry naming the Waiter | `SetPin_OwnerSetsAWaitersPin_Returns200StoresTheFingerprintAndWritesOneAuditEntry` | `MemberPinManageEndpointTests.cs` |
| 18 | T2 | Happy | An Admin with Members Manage at every location the member works at sets the PIN | `SetPin_AdminWithMembersManageAtTheOnlyLocationOfTheMember_Returns200` | `MemberPinManageEndpointTests.cs` |
| 19 | T2 | Happy | The Owner clears a Waiter's PIN: 200 with no PIN, fingerprint and time removed, one audit entry | `ClearPin_OwnerClearsAWaitersPin_Returns200WithNoPinAndWritesOneAuditEntry` | `MemberPinManageEndpointTests.cs` |
| 20 | T2 | Failure | A weak PIN through the manager route answers 400 and keeps the stored PIN | `SetPin_StraightRunPin_ReturnsBadRequestOnPinAndKeepsThePin` | `MemberPinManageEndpointTests.cs` |
| 21 | T2 | Security | A Manager, Cashier, Waiter or Kitchen caller (no Members Manage) is refused 403 on set and on clear, PIN unchanged (8 cases) | `Pin_CallerWithoutMembersManage_ReturnsForbiddenAndKeepsThePin` | `MemberPinManageEndpointTests.cs` |
| 22 | T2 | Security | An Admin lacking Members Manage at one of the member's locations is refused 403 on set and clear | `Pin_AdminLacksMembersManageAtOneOfTheMembersLocations_ReturnsForbiddenAndKeepsThePin` | `MemberPinManageEndpointTests.cs` |
| 23 | T2 | Security | Targeting the Owner (set or clear) is refused 403 | `Pin_TargetIsTheOwner_ReturnsForbiddenAndStoresNothing` | `MemberPinManageEndpointTests.cs` |
| 24 | T2 | Security | A manager targeting herself through the manager route is refused 403 (use `/me`) | `Pin_ManagerTargetsHerself_ReturnsForbiddenAndKeepsThePin` | `MemberPinManageEndpointTests.cs` |
| 25 | T2 | Security | A member of another organization answers 404 with the same code as a missing user; their PIN is kept | `Pin_MemberOfAnotherOrganization_AnswersLikeAMissingUserAndKeepsTheirPin` | `MemberPinManageEndpointTests.cs` |
| 26 | T2 | Security | A caller who is not the Owner cannot set or clear the PIN of a member who works at no location: 403 `access.denied`, PIN unchanged (Waiter and Admin with Members Manage, set and clear) | `Pin_MemberWorksAtNoLocationAndCallerIsNotTheOwner_ReturnsForbiddenAndKeepsThePin` | `MemberPinHardeningEndpointTests.cs` |
| 27 | T2 | Happy | The Owner may clear the PIN of a member who works at no location | `Pin_MemberWorksAtNoLocationAndCallerIsTheOwner_ClearsThePin` | `MemberPinHardeningEndpointTests.cs` |
| 28 | T1 | Security | `PUT me/pin` carries the same per-IP rate limit as change-password | `SetOwnPin_CheckingThePassword_SharesTheChangePasswordRateLimit` | `MemberPinHardeningEndpointTests.cs` |
| 29 | T1, T2 | Security | A PIN request sent with an `Idempotency-Key` stores no idempotency row (own PIN, set, clear) | `Pin_RequestWithAnIdempotencyKey_StoresNoIdempotencyRow` | `MemberPinHardeningEndpointTests.cs` |

Scenarios 1, 2, 10, 14 and 21-25 each run several parameterized cases; a case is not a separate scenario.

## Spec Outcome coverage
There is no spec.md; the plan's Outcome #7 is split in two by its tasks.
| Outcome | Scenarios |
|---|---|
| #7 (T1) a member can create their tablet PIN | 1-14 |
| #7 (T2) the Owner or a manager sets and clears staff PINs during setup | 15-25 |

## Existing tests updated
One existing test is affected and now passes with the stub as written: `MessageCatalogCompletenessTests.RequestModels_ValidationAttributes_UseCatalogKeys` requires every validation attribute to carry a catalog key, so the stub `PinRulesAttribute` sets `PinRules_ValidationError` and the key with its English, Portuguese and French texts was added to the three `SharedResource*.resx` files (the implementer may reword the texts). No other existing request or expectation changes: `MemberAccessEndpointTests` and the schema tests keep passing because the new membership columns are `[NotMapped]` in the stubs (see Assumptions).

## Read closely before approving
- Scenarios 21-25 — delegation, Owner, self, "every location" and cross-tenant cases for setting someone else's credential. Detail: they are the delegation rules of a new credential; the Owner, self, other-organization and "every location" cases decide who can unlock a tablet as someone else.
- Scenario 13 and the logging gap — the readable PIN must never reach the answer, the database or the audit entry. The DoD line "never in a log" is NOT covered by a test (no matrix row): it is checked at review.
- Scenario 3 — the salt is the membership ID (`IVerificationCodeHasher.ComputeHash(member.Id, pin)`); the test fixes this choice.

## Assumptions
- Not tested, accepted: clearing a member who has no PIN, an unknown user ID inside the token organization (only the other-organization case, scenario 25, runs against a missing-user control), and the "never in a log" DoD line.
- Plan size is M (2 tasks, 25 scenarios at the limit). The edge "replacing a PIN" was left out for the budget: replacing is the same write as setting.
- Clearing a PIN writes the same `member.pin_changed` action as setting it — the plan names one audit action and "one audit entry each".
- Clearing a member who has no PIN, and an unknown or non-member target inside the token organization, are not tested (the plan states 404 only for a non-member of the token organization, covered by scenario 25 through another organization's member) — keeps within the scenario budget.
- A PIN of digits from another script (for example Arabic-Indic) is refused: "4-digit" means 0-9 only — recorded in the PIN rule test.
- Wrong current password: 401 `auth.unauthorized`, not the 400 `password.current_incorrect` of the change-password route — the plan says 401.
- The validation error is reported under the field name `Pin` (the existing models report property names, as `Id`, `TermsVersion`) — the plan writes it as `pin`.
- The new membership columns `PinHash` and `PinSetAt` are `[NotMapped]` in the stub so the database and every existing test stay unchanged until the implementer adds the migration. Tests that seed a stored PIN therefore only prove their assertions after that step.
- No new fixture or test project; two support classes were added (`MemberPinTestSupport.cs` unit, `MemberPinWebSupport.cs` web) that build on the existing `MemberAccessTestSupport` and `InvitationWebSupport`.
- Path differences from the batch file: the PIN rule is its own file `Models/Pins/PinRulesAttribute.cs` (the plan lists only `PinModels.cs`); `MembersController` and `Program.cs` already carry the stub wiring.
