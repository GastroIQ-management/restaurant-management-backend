# Scenarios: Record consent to the Terms of use and Privacy policy

**Plan:** docs/workflow/identity/2026-11-26-terms-consent/plan.md
**Coverage:** 15 scenarios — 3 happy · 2 edge · 6 failure · 1 security · 3 guard

Paths: `Identity.Tests` = `tests/RestaurantManagement.Modules.Identity.Tests/`, `Web.Tests` = `tests/RestaurantManagement.Web.Tests/Identity/`. Matrix rows: R18–R21 and T190–T193 in `docs/security/identity-matrix.md` (all ❌ until built).

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Failure | Registering with an email that already exists stores no consent row | `RegisterAsync_EmailAlreadyRegistered_StoresNoConsentRow` | `Identity.Tests/RegistrationConsentTests.cs` |
| 2 | T1 | Happy | A valid registration stores one consent row for the terms and one for the privacy policy, with the version sent, the connection's IP address and the server time | `RegisterAsync_ValidRequest_StoresOneConsentRowPerDocumentWithVersionAddressAndServerTime` | `Identity.Tests/RegistrationConsentTests.cs` |
| 3 | T1 | Edge | When the IP address is unknown the rows are still stored, with no address | `RegisterAsync_RequestWithoutAnAddress_StoresTheConsentRowsWithNoAddress` | `Identity.Tests/RegistrationConsentTests.cs` |
| 4 | T1 | Failure | A terms or privacy policy version that is missing, blank or over 20 characters is refused on that field (7 cases) | `Validate_RegistrationVersionMissingBlankOrOver20Characters_ReturnsErrorOnThatField` | `Identity.Tests/ConsentVersionValidationTests.cs` |
| 5 | T1 | Guard | Versions of exactly 20 characters are accepted (the longest allowed) | `Validate_RegistrationVersionsOfExactly20Characters_ReturnsNoError` | `Identity.Tests/ConsentVersionValidationTests.cs` |
| 6 | T1 | Failure | Over HTTP, registering with a missing, blank or 21-character version answers 400 naming the field, creates no user and sends no email | `Register_VersionMissingBlankOrOver20Characters_Returns400AndCreatesNoUserAndSendsNoEmail` | `Web.Tests/RegisterConsentEndpointTests.cs` |
| 7 | T1 | Security | Time, IP address or user ID sent in the body are ignored: the rows hold the server's time, the connection's address and the new user's ID | `Register_BodyCarriesTimeAndAddressFields_StoresTheServersTimeAndTheConnectionsAddress` | `Web.Tests/RegisterConsentEndpointTests.cs` |
| 8 | T2 | Guard | Accepting with an email that already has an account is refused and stores no consent row | `AcceptWithNewAccountAsync_InvitedEmailAlreadyHasAnAccount_StoresNoConsentRow` | `Identity.Tests/InvitationAcceptConsentTests.cs` |
| 9 | T2 | Failure | Using a link a second time is refused and stores no second pair of consent rows | `AcceptWithNewAccountAsync_LinkAlreadyUsed_StoresNoSecondPairOfConsentRows` | `Identity.Tests/InvitationAcceptConsentTests.cs` |
| 10 | T2 | Happy | Accepting with a new account stores the two consent rows for the new user with versions, IP address and server time | `AcceptWithNewAccountAsync_ValidLink_StoresOneConsentRowPerDocumentForTheNewUser` | `Identity.Tests/InvitationAcceptConsentTests.cs` |
| 11 | T2 | Failure | When accepting, a version that is missing, blank or over 20 characters is refused on that field (6 cases) | `Validate_AcceptanceVersionMissingBlankOrOver20Characters_ReturnsErrorOnThatField` | `Identity.Tests/ConsentVersionValidationTests.cs` |
| 12 | T2 | Guard | When accepting, versions of exactly 20 characters are accepted | `Validate_AcceptanceVersionsOfExactly20Characters_ReturnsNoError` | `Identity.Tests/ConsentVersionValidationTests.cs` |
| 13 | T2 | Failure | Over HTTP, accepting with a missing, blank or 21-character version answers 400, creates no account or consent, and the link still works afterwards | `AcceptWithNewAccount_VersionMissingBlankOrOver20Characters_Returns400CreatesNothingAndKeepsTheLinkUsable` | `Web.Tests/InvitationAcceptConsentEndpointTests.cs` |
| 14 | T2 | Happy | Over HTTP on PostgreSQL, accepting stores the two consent rows for the new user with the connection's address | `AcceptWithNewAccount_ValidLink_StoresTheConsentRowsForTheNewUserWithTheConnectionsAddress` | `Web.Tests/InvitationAcceptConsentEndpointTests.cs` |
| 15 | T2 | Edge | The same link used twice at the same moment stores one set of two consent rows | `AcceptWithNewAccount_SameLinkTwiceAtTheSameMoment_StoresOneSetOfConsentRows` | `Web.Tests/InvitationAcceptConsentEndpointTests.cs` |

## Spec Outcome coverage
There is no `spec.md`; the Outcome is the plan's #9 (request item 9 of the frontend onboarding gaps).
| Outcome | Scenarios |
|---|---|
| #9 Every new account (registration or invitation with a new account) has its consent proof, and creating an account without accepting both documents is refused | 1–15 |

## Existing tests updated
Only because the request models and service signatures change (the request must now carry `termsVersion` and `privacyPolicyVersion`; `RegisterAsync` and `AcceptWithNewAccountAsync` take a `ClientInfo`). No assertion changed.
- Unit, signature only (`new ClientInfo()` added): `RegistrationServiceTests`, `RegistrationEmailLanguageTests`, `UniqueEmailIndexTests`, `PendingMigrationTests`, `VerificationEmailFailureLogPrivacyTests`, `InvitationAcceptTests` (all in `Identity.Tests`)
- Endpoint request bodies now carry both versions: `Web.Tests/Identity/` `RegisterEndpointTests` (guard for R2, R15), `InvitationAcceptEndpointTests`, `InvitationAcceptSessionEndpointTests`, `InvitationAuthEndpointTests`, `InvitationSizeLimitEndpointTests`, `IdentityMessagesEndpointTests`, `AuthRateLimitingTests`; `Web.Tests/Web/` `CorsRetryAfterTests`, `PrivateByDefaultTests`, `ValidationTitleEndpointTests`
- Service stubs: `AuthRateLimitingTests` and `CorsRetryAfterTests` now stub `RegisterAsync(Arg.Any<RegisterRequest>(), Arg.Any<ClientInfo>())`
- All of these pass now (108 endpoint + 27 unit tests re-run green). Unit tests that call the service directly do not send versions: the service does not validate them.

## Read closely before approving
- #10 and #14, T2: the consent rows must be saved inside the join transaction, and the refusals (#8, #9, #15) must leave no rows. #10 checks AcceptedAt against the invitation clock. #14 does not check the time.
- #7, R21: the consent time, IP address and user ID come from the server, never the body. It carries the main security claim, and the test sends hostile body fields.
- #15, T193: a concurrency race over real PostgreSQL. It could be flaky, but it asserts exactly 2 rows.

## Assumptions
- Stubs that already exist: the `UserConsent` entity, its configuration, the `UserConsents` set, and the generated migration `AddUserConsents` (schema only). They are needed so the model matches the database: without the migration every PostgreSQL test in the suite fails with the pending-model-changes error. The implementer does not regenerate the migration (see T1's guide).
- Service signatures: `RegisterAsync(RegisterRequest request, ClientInfo client)` and `AcceptWithNewAccountAsync(AcceptInvitationWithAccountRequest request, ClientInfo client)`. `ClientInfo` already carries the IP address and is what the controller already passes to the session service. The stubs accept the parameter and do nothing with it.
- The request properties `TermsVersion` and `PrivacyPolicyVersion` exist on both request models as plain properties, with no validation yet.
- No scenario checks that consent rows carry no organization: the entity has no organization property, which is checked in review.
- Translated validation messages are not retested: the field errors use the existing Required and MaxLength messages already covered by the localisation tests.
- The IP address longer than 45 characters cannot occur (it is a parsed address), so no scenario for it.
- Decision 1 (taken: A) — the stub migration `AddUserConsents` and the entity configuration are kept; the implementer does not regenerate them.
- Matrix row T191 stays ❌ although scenario #8 (a Guard) already passes: the row turns ✅ with the implementer's work on #9. Versions are stored as sent (no trimming test).
