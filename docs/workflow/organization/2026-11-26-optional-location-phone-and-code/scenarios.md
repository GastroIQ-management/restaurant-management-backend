# Scenarios: Optional location phone number and code

**Plan:** docs/workflow/organization/2026-11-26-optional-location-phone-and-code/plan.md
**Coverage:** 14 scenarios — 6 happy · 4 edge · 2 failure · 2 security · 0 guard (no spec: Outcome #1 is the request's item 1)

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Security | A member who is not the Owner (even with Locations Manage) creates a location without a code: refused with 403, nothing generated or stored | `CreateLocation_NonOwnerWithLocationsManageSendsNoCode_ReturnsForbiddenAndStoresNothing` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 2 | T1 | Failure | A phone number that is not a phone, or is over 20 characters, is refused on the phone field (create and edit); the two "ramal" rows over 20 characters are length guards that already pass, the "telefone da loja" rows prove the new phone-format rule | `Validate_PhoneNumberSentInBadFormat_ReturnsErrorOnPhoneNumber` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 3 | T1 | Happy | A create or edit with no phone number and no code is accepted as valid | `Validate_PhoneNumberAndCodeOmitted_IsValid` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 4 | T1 | Happy | Creating without phone and code answers 200 with a null phone and code LOC1; the next one gets LOC2 (proves the database accepts no phone) | `CreateLocation_NoPhoneNumberAndNoCode_ReturnsOkWithNullPhoneAndNextLocCode` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 5 | T1 | Edge | With LOC1 and a hand-typed LOC3 taken, a create without a code gets LOC2 | `CreateLocationAsync_LocCodesTakenWithAGap_GetsLowestFreeLocCode` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 6 | T1 | Security | Another organization holding LOC1 does not move this organization off LOC1, and its locations are never listed | `CreateLocationAsync_AnotherOrganizationHoldsLoc1_StillGetsLoc1` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 7 | T1 | Happy | Editing without a code keeps the stored code; editing without a phone clears it | `EditLocationAsync_CodeAndPhoneOmitted_KeepsStoredCodeAndClearsPhone` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 8 | T1 | Edge | Five creates without a code at the same moment all succeed (no 500, no code error) with five different codes | `CreateLocation_SeveralCreatesWithoutCodeAtOnce_AllSucceedWithDistinctCodes` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 9 | T2 | Happy | A create without a code sent twice with one idempotency key stores one location and both answers carry the same code | `CreateLocation_NoCodeSameKeyTwice_StoresOneLocationAndBothAnswersCarryTheSameCode` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 10 | T2 | Failure | A retry with the same ID and no code answers 409 `id.already_used` (never a code error) and uses up no second code | `CreateLocation_RetriedWithTheSameIdAndNoCode_ReturnsIdConflictAndUsesUpNoSecondCode` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 11 | T2 | Happy | An edit that only drops the phone number clears it and gives the location a new version | `EditLocation_OnlyDropsThePhoneNumber_ReturnsNewVersionAndNullPhone` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 12 | T2 | Happy | The locations changes feed returns a location created without a code with its generated code and a null phone | `GetLocationChanges_LocationCreatedWithoutCode_ReturnsGeneratedCodeAndNullPhone` | `tests/RestaurantManagement.Web.Tests/Organization/LocationOptionalFieldsEndpointTests.cs` |
| 13 | T1 | Edge | A blank or whitespace phone number counts as no phone number (null) and is valid, on create and edit | `PhoneNumber_BlankOrWhitespace_BecomesNullOnCreateAndEdit` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |
| 14 | T1 | Edge | A create with a blank or whitespace code counts as no code and gets the generated LOC code | `CreateLocationAsync_CodeBlank_IsTreatedAsOmittedAndGetsLocCode` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationOptionalFieldsTests.cs` |

## Existing tests updated
- `LocationFieldsTests.Validate_LocationFieldMissingOrInvalid_ReturnsErrorForThatField`: two rows removed (create with a missing code, create with an empty code). A code is now optional, so they are no longer errors. The test keeps passing.

## Spec Outcome coverage
| Outcome | Scenarios |
|---|---|
| #1 Creating or editing a location needs no phone number and no code; a missing code on create is generated (request item 1, plan T1 and T2) | 1–14 |

## Read closely before approving
- Scenario 8: concurrent creates without a code. It is the only proof of the retry on the unique index (OR28), and it runs on PostgreSQL only. It checks 5 successes and 5 distinct codes, not that they are LOC1 to LOC5.
- Scenario 10: a retry with the same ID and no code must answer 409 `id.already_used` and use up no code. The check is that the next create gets LOC2.
- Scenario 4: the only proof the phone column is nullable in PostgreSQL. It also fixes the LOC1 then LOC2 format.

## Assumptions
- A phone number sent in a bad format is tested at the validation level (scenario 2) with the registration phone rule (`Phone` attribute plus 20 characters); the translated 400 text reuses the existing `PhoneAttribute_ValidationError` message, so no separate endpoint test.
- A blank phone number is treated like an omitted one (null), as registration does. Tested in scenario 13. A blank or whitespace code on create is treated like an omitted code, tested in scenario 14 (decision taken at the test-reviewer's request, recommended option, so the implementer has no choice to make). On edit a blank code is also treated as omitted (keeps the stored code); not tested separately.
- Scenario 11 (edit that drops the phone gets a new version) and scenario 1 (non-Owner) got new matrix rows OR85 and OR84; OR26, OR27, OR28, OR59, OR74 and OR79 were extended and set back to ❌ until their new tests pass.
- No stubs were needed: the new tests compile against the current code (the request models keep `string` for the phone; the nullable change is part of T1).
- The unit tests assign null to a non-nullable phone property (a compiler warning today); T1 makes the property nullable and the warning disappears.
