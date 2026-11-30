# Scenarios: Postal-code lookup endpoint (Brazil)

**Plan:** docs/workflow/organization/2026-11-26-postal-code-lookup-endpoint/plan.md
**Coverage:** 16 scenarios — 1 happy · 2 edge · 2 failure · 3 security · 8 guard

Test cases (Theory rows counted): 14 client + 4 service + 13 endpoint. 16 of them fail now (`NotImplementedException` or a 500); the 14 client cases and the 401 case pass now (Guards).

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Guard | A CEP (Brazilian postal code) that is not 8 digits (7 digits, a letter, 9 digits, empty) is Invalid and ViaCEP is not called | `FindAsync_CepNotEightDigits_IsInvalidAndNothingIsSent` | `tests/RestaurantManagement.Shared.Tests/PostalCodes/ViaCepPostalCodeLookupTests.cs` |
| 2 | T1 | Guard | `80010-000` and `80010000` (country BR, also `br`) call ViaCEP once with the 8 digits and map street, district, city, state | `FindAsync_ValidCep_CallsViaCepOnceAndMapsTheAddress` | same |
| 3 | T1 | Guard | ViaCEP answering `erro` (true, or the text "true") means NotFound | `FindAsync_ViaCepSaysErro_IsNotFound` | same |
| 4 | T1 | Guard | ViaCEP timing out is Unavailable, not a crash | `FindAsync_ViaCepTimesOut_IsUnavailable` | same |
| 5 | T1 | Guard | ViaCEP answering 500 or unreadable JSON is Unavailable | `FindAsync_ViaCepErrorOrBadJson_IsUnavailable` | same |
| 6 | T1 | Guard | When ViaCEP fails, the log holds no part of its answer | `FindAsync_ViaCepFails_LogsNoResponseBody` | same |
| 7 | T1 | Guard | Country CA is NotSupported and ViaCEP is not called | `FindAsync_CountryOtherThanBrazil_IsNotSupportedAndNothingIsSent` | same |
| 8 | T2 | Guard | No token: 401 and nothing is looked up (the global sign-in rule already holds) | `GetPostalCode_NoToken_Returns401AndLooksNothingUp` | `tests/RestaurantManagement.Web.Tests/Organization/PostalCodeLookupEndpointTests.cs` |
| 9 | T2 | Security | A pass with no organization selected: 403 organization required, nothing looked up | `GetPostalCode_TokenWithNoOrganization_Returns403OrganizationRequired` | same |
| 10 | T2 | Security | A member given nothing yet: 403, nothing looked up | `GetPostalCode_MemberWithNothingGranted_Returns403AndLooksNothingUp` | same |
| 11 | T2 | Edge | The Owner, a member with only Menus Read, and a member with Locations Read may all look up (any access is enough) | `GetPostalCodeAsync_OwnerOrMemberWithAnyAccess_ReturnsTheAddress` | `tests/RestaurantManagement.Modules.Organization.Tests/PostalCodeLookupServiceTests.cs` |
| 12 | T2 | Failure | Invalid CEP 400, unknown CEP 404, country other than BR 400, ViaCEP down or slow 503, each with its own stable code | `GetPostalCode_LookupCannotAnswer_ReturnsTheStatusAndCodeOfThatCase` | `.../Organization/PostalCodeLookupEndpointTests.cs` |
| 13 | T2 | Failure | The four refusals read in real text in English, Portuguese and French, each language different | `GetPostalCode_LookupCannotAnswer_MessageIsTranslatedToPortugueseAndFrench` | same |
| 14 | T2 | Security | The third lookup from one address over a limit of 2 is 429 with `Retry-After`, and the lookup is not called | `GetPostalCode_OverTheLimitFromOneAddress_Returns429WithRetryAfterAndLooksNothingUp` | same |
| 15 | T2 | Edge | Country and code are handed to the lookup exactly as sent (`br`, no hyphen) | `GetPostalCodeAsync_CountryAndCodeAsSent_AreHandedToTheLookupUnchanged` | `.../PostalCodeLookupServiceTests.cs` |
| 16 | T2 | Happy | A found CEP answers 200 with `postalCode` `80010-000`, street, district, city, state and country BR | `GetPostalCode_CepFound_Returns200WithTheAddress` | `.../Organization/PostalCodeLookupEndpointTests.cs` |

## Spec Outcome coverage
There is no `spec.md`; the Outcomes are the plan's single Outcome.
| Outcome | Scenarios |
|---|---|
| #3 The app fills a Brazilian address from its CEP (client answers correctly, endpoint answers, errors, access, limit) | 1–16 |

## Existing tests updated
None. `LocationService` gets a new optional last constructor parameter, so no existing test breaks.

## Read closely before approving
- #9 and #10: they prove the access check runs before any ViaCEP call, which is what stops the server being an open proxy.
- #14 (429): it relies on the `AuthRateLimit:PostalCodeLookup:PermitLimit` and `WindowSeconds` keys and a fake IP header. It asserts `Received(2)`, so the refused third request is shown not to reach the lookup.
- #12 and #13: the status and code table (400, 404, 400, 503) is the public contract the app depends on.

## Assumptions
- Decision taken: `LocationService` receives `IPostalCodeLookup` as an optional last constructor parameter (`postalCodeLookup = null`, like `changeReader`), so no existing test is forced to change. The implementer may make it required only together with updating those tests.
- Decision taken at review: the unit tests now target `PostalCodeService` (required `IPostalCodeLookup`), not `LocationService`; only `CreateSut` and `using` lines changed, no assertion.
- Decision taken: the service method is `GetPostalCodeAsync(string country, string code, CancellationToken)` returning `PostalCodeResponse` (stubs created). The service formats the 8 digits as `NNNNN-NNN`.
- Decision taken: translations are not pinned to literal text (the resource keys are the implementer's choice); the tests check code, real text and difference between languages.
- Decision taken: unit tests cover only service-only rules (any access suffices, arguments forwarded as sent); status codes, codes, messages, 401/403 and 429 are tested once, over HTTP.
- Decision taken: cross-tenant test not applicable (no organization data is read), stated in the matrix section 9.
- The 401 test already passes (a global sign-in rule protects the controller), so it is a Guard; the stub controller has no attributes and the implementer must keep it signed-in only.
- The OpenAPI error list test (`ErrorCodesOpenApiTests`) reads the catalogs, so new codes in `OrganizationErrorCodes` appear there with no new test.
- T1 tests describe an already working client, so all pass now; the plan allows changing the client only if a test shows a gap, and none did.
- Matrix rows: Shared SH153–SH158 (✅), Organization OR93–OR101 (OR96 ✅ Guard, the rest ❌).
- Decision taken: scenario #13 pins no wording (the test-reviewer's Watch out 2); accepted as is, so placeholder text identical in the three languages would fail it but a poor translation would not.
- Decision taken: the "nothing granted gives 403" rule is tested only over HTTP (#10); accepted, as #10 also asserts the lookup is not called.
