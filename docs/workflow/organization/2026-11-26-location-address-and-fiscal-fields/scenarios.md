# Scenarios: Location address details and Brazilian fiscal data

**Plan:** docs/workflow/organization/2026-11-26-location-address-and-fiscal-fields/plan.md
**Coverage:** 25 scenarios — 9 happy · 3 edge · 7 failure · 0 security · 6 guard

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | Creating a location with street number, address line 2 and district stores, returns and lists them | `CreateLocationAsync_AddressDetailsSent_ReturnsThemAndListsThem` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 2 | T1 | Happy | Editing a location replaces its street number, address line 2 and district | `EditLocationAsync_AddressDetailsChanged_ReplacesThem` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 3 | T1 | Edge | An edit that leaves all the new fields out clears them | `EditLocationAsync_AddressDetailsOmitted_ClearsThem` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 4 | T1, T2 | Edge | Blank or spaces-only new fields count as not sent (stored empty), on create and edit | `NewFields_BlankOrWhitespace_BecomeNullOnCreateAndEdit` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 5 | T1 | Failure | Street number over 20, address line 2 or district over 100 characters is refused on that field | `Validate_StreetNumberOver20AddressLine2Over100OrDistrictOver100_ReturnsErrorOnThatField` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 6 | T2 | Failure | Legal name over 150 characters is refused on that field | `Validate_LegalNameOver150Characters_ReturnsErrorOnLegalName` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 7 | T1, T2 | Guard | Values exactly at every limit (20, 100, 100, 150) are accepted (passes now and must keep passing) | `Validate_NewFieldsExactlyAtTheirLimits_IsValid` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 8 | T1 | Guard | A location with none of the new fields is still valid (passes now) | `Validate_NewFieldsOmitted_IsValid` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 9 | T1 | Happy | Over the API, a Curitiba and a Toronto location keep and return the address details (response, list, database) | `CreateLocation_AddressDetailsSent_ReturnsListsAndStoresThem` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 10 | T1 | Guard | Over the API, creating with none of the new fields returns them empty (passes now) | `CreateLocation_NoNewFieldsSent_ReturnsNullForEachOfThem` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 11 | T1, T2 | Failure | A district over 100 or a legal name over 150 characters answers 400 in Portuguese and stores nothing | `CreateLocation_DistrictOrLegalNameOverItsLimit_ReturnsTranslatedLimitErrorAndStoresNothing` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 12 | T1, T2 | Guard | Guard: the 404 for editing another organization's location with the new fields already holds and must keep holding; the data-unchanged check only proves something once T1 maps the columns | `EditLocation_LocationOfAnotherOrganizationWithNewFields_ReturnsNotFoundAndKeepsItsData` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 13 | T1, T2 | Guard | Guard: the 403 for a member with Locations Read only editing with the new fields already holds; the data-unchanged check only proves something once T1 maps the columns | `EditLocation_MemberWithLocationsReadOnly_ReturnsForbiddenAndKeepsTheFieldsUnchanged` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 14 | T2 | Happy | CNPJ with matching check digits is valid, masked or digits only (two real CNPJs) | `IsValid_FourteenDigitsWithMatchingCheckDigits_MaskedOrNot_ReturnsTrue` | `tests/RestaurantManagement.Modules.Organization.Tests/CnpjAttributeTests.cs` |
| 15 | T2 | Edge | No CNPJ at all is valid | `IsValid_NoCnpjSent_ReturnsTrue` | `tests/RestaurantManagement.Modules.Organization.Tests/CnpjAttributeTests.cs` |
| 16 | T2 | Failure | CNPJ with a bad check digit, 13 or 15 digits, letters, repeated digits or all zeros is invalid | `IsValid_WrongLengthLettersAllEqualDigitsOrBadCheckDigit_ReturnsFalse` | `tests/RestaurantManagement.Modules.Organization.Tests/CnpjAttributeTests.cs` |
| 17 | T2 | Happy | Creating with a masked CNPJ and a legal name returns 14 digits and the name | `CreateLocationAsync_CnpjWithMask_ReturnsFourteenDigitsAndLegalName` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 18 | T2 | Happy | Editing with a masked CNPJ returns 14 digits | `EditLocationAsync_CnpjWithMask_ReturnsFourteenDigits` | `tests/RestaurantManagement.Modules.Organization.Tests/LocationAddressDetailsTests.cs` |
| 19 | T2 | Happy | Over the API, a masked CNPJ and legal name are stored and returned as 14 digits and the name | `CreateLocation_CnpjWithMaskAndLegalName_StoresAndReturnsFourteenDigits` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 20 | T2 | Guard | Two locations of one organization may share the same CNPJ (passes now) | `CreateLocation_SameCnpjOnTwoLocations_BothAreAccepted` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 21 | T2 | Failure | Over the API, an invalid CNPJ (four shapes) answers 400 on cnpj and stores nothing | `CreateLocation_InvalidCnpj_ReturnsBadRequestOnCnpjAndStoresNothing` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 22 | T2 | Failure | The invalid-CNPJ message comes back in English, Portuguese and French | `CreateLocation_InvalidCnpj_ReturnsTheMessageInTheLanguageAsked` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressEndpointTests.cs` |
| 23 | T3 | Happy | Changing only the district, or only the CNPJ, gives the location a new version and returns the new value | `EditLocation_OnlyDistrictOrCnpjChanges_ReturnsNewVersionAndTheNewValue` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressSyncEndpointTests.cs` |
| 24 | T3 | Failure | An edit with an old version answers 409 and the body carries the new fields under current | `EditLocation_StaleVersionAfterAddressChange_ReturnsConflictCarryingTheNewFields` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressSyncEndpointTests.cs` |
| 25 | T3 | Happy | A device catching up through the locations feed receives all five new fields | `GetLocationChanges_AddressAndFiscalFieldsEdited_FeedReturnsAllFiveFields` | `tests/RestaurantManagement.Web.Tests/Organization/LocationAddressSyncEndpointTests.cs` |

No spec.md exists: the Outcome is plan Outcome #2 (frontend onboarding gaps, item 2).

## Spec Outcome coverage
| Outcome | Scenarios |
|---|---|
| #2 A location stores and returns street number, address line 2, district, CNPJ and legal name (T1, T2) | 1-5, 9, 10, 11, 14-22 |
| #2 Access and tenancy are unchanged for the new fields | 12, 13 |
| #2 A device catching up sees the new fields (T3) | 23, 24, 25 |

## Existing tests updated
None. No existing test is forced to change.

## Read closely before approving
- #4 (blank values become null) and #3 (an edit that omits the fields clears them): they set "replace" semantics for every optional field; a client sending a partial PUT silently loses data.
- #16, #21 and #22 (CNPJ validation): check the shapes counted as invalid and the exact pt and fr message texts.
- #24 (409 body carries the new fields under `current`) and #23: the offline contract; they depend on `MapToResponse` being the only mapper.

## Assumptions
- Stubs: the five properties exist on the request, response and `Location` models; on `Location` they are `[NotMapped]` so existing tests keep running until the T1 migration adds the columns. `CnpjAttribute.IsValid` throws `NotImplementedException` and is not yet attached to any property.
- Tests that pass now (marked in the Scenario column): #7, #8, #10 are Guards; #12, #13 and #20 (typed Guard) pass because the 404, the 403 and "no unique CNPJ" already hold, and they must keep passing.
- Decisions taken (recommended options): CNPJ error message key `Cnpj_ValidationError` with exact texts en `Cnpj must be a valid CNPJ.`, pt `O campo Cnpj deve ser um CNPJ válido.`, fr `Le champ Cnpj doit être un CNPJ valide.` (field name is the property name, like the existing messages).
- Edit replaces the new fields like it does the phone number: leaving one out clears it (follows the phone rule in the previous slice).
- The "stored as 14 digits" rule is tested at service and endpoint level, not in the request setter, so the implementer may normalize in either place.
- New matrix rows OR86-OR92 are written as red (OR92 in section 7); no existing row is changed. No audit entry is expected for fiscal data (plan assumption); no test asserts the absence.
- Dotnet is at /usr/local/share/dotnet, which is not on the PATH of this shell; the scripts need it added.
- No 403 test for creating with the new fields: the create policy (Owner only) is unchanged and already tested (OR36, OR84).
- Mechanical fix after Gate 2: tests for scenarios 11 and 22 read field errors under the property names (`Cnpj`, `District`, `LegalName`), as the API reports them; assertions unchanged.
- (Superseded) Matrix rows OR88, OR90, OR91 stay red: their guard part passes now but they turn green only once the columns exist and the data checks mean something.
