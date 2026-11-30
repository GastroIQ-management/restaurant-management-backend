# Scenarios: Public invitation preview

**Plan:** docs/workflow/identity/2026-11-26-invitation-preview/plan.md
**Coverage:** 11 scenarios — 2 happy · 2 edge · 4 failure · 3 security · 0 guard

| # | Task | Type | Scenario (plain words) | Test name | Test file |
|---|---|---|---|---|---|
| 1 | T1 | Happy | An open invitation with two locations shows organization, inviter, email, expiry (7 days) and roles per location, sorted by location name | `PreviewAsync_OpenInvitationForTwoLocations_ShowsOrganizationInviterEmailExpiryAndRolesSortedByLocationName` | `tests/RestaurantManagement.Modules.Identity.Tests/InvitationPreviewTests.cs` |
| 2 | T1 | Edge | A location granted only levels (no role) is listed with no role names | `PreviewAsync_LocationGrantedOnlyLevels_ListsTheLocationWithNoRoles` | `tests/RestaurantManagement.Modules.Identity.Tests/InvitationPreviewTests.cs` |
| 3 | T1 | Failure | Expired, used, replaced, cancelled and unknown links are all refused with the same generic 400 as accepting | `PreviewAsync_LinkExpiredUsedReplacedCancelledOrUnknown_RefusesWithTheSameGeneric400` | `tests/RestaurantManagement.Modules.Identity.Tests/InvitationPreviewTests.cs` |
| 4 | T1 | Edge | A preview changes nothing: invitation stays open, no audit entry, no email, and the link still works afterwards | `PreviewAsync_OpenInvitation_ChangesNothingAuditsNothingAndTheLinkStillWorks` | `tests/RestaurantManagement.Modules.Identity.Tests/InvitationPreviewTests.cs` |
| 5 | T1 | Happy | A caller with no sign-in previews an open invitation and gets 200 with the names | `Preview_OpenInvitationAndNoAccessToken_Returns200WithTheNamesTheAcceptScreenShows` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewEndpointTests.cs` |
| 6 | T1 | Failure | Over HTTP, expired, used, replaced, cancelled and unknown links give 400 `invitation.link_invalid` with the same body (trace ID aside) | `Preview_LinkExpiredUsedReplacedCancelledOrUnknown_Returns400WithTheSameBodyAsAnUnknownToken` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewEndpointTests.cs` |
| 7 | T1 | Security | The answer holds only the named fields: no invitation, organization, user or location ID, and never the token | `Preview_OpenInvitation_BodyHoldsOnlyTheNamedFieldsAndNoIdOrToken` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewEndpointTests.cs` |
| 8 | T1 | Security | With invitations in two organizations, each token shows only its own organization, inviter and locations | `Preview_InvitationsInTwoOrganizations_EachTokenShowsOnlyItsOwnOrganizationInviterAndLocations` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewEndpointTests.cs` |
| 9 | T1 | Security | A signed-in member of another organization gets the same status and body as an anonymous caller, for an open and an invalid link | `Preview_SignedInMemberOfAnotherOrganization_GetsTheSameAnswerAsAnAnonymousCaller` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewEndpointTests.cs` |
| 10 | T1 | Failure | A missing, empty or over 200 character token is refused with 400 on `token` | `Preview_TokenMissingEmptyOrOver200Characters_ReturnsBadRequestOnToken` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewLimitsEndpointTests.cs` |
| 11 | T1 | Failure | More requests than the verify limit get 429 | `Preview_MoreRequestsThanTheVerifyLimit_ReturnsTooManyRequests` | `tests/RestaurantManagement.Web.Tests/Identity/InvitationPreviewLimitsEndpointTests.cs` |

Matrix rows: T175 (#1, #2, #5), T176 (#3, #6), T177 (#7), T178 (#8), T179 (#9), T180 (#4), T181 (#10), T182 (#11) in `docs/security/identity-matrix.md`; W4 in `docs/security/web-matrix.md` also names #5. All ❌ until built.

## Spec Outcome coverage
No spec.md; the plan's Outcome and the task DoD are the source.
| Outcome | Scenarios |
|---|---|
| #4 The accept screen shows the invitation (organization, inviter, email, locations with roles, expiry) | 1, 2, 5 |
| #4 Probing tokens learns nothing (same refusal for every bad token, no IDs, same answer for any caller, other organizations never leak) | 3, 6, 7, 8, 9 |
| DoD: read-only (nothing claimed, changed or audited) | 4 |
| DoD: token missing or over 200 characters; rate limit 429 | 10, 11 |
| DoD: public-endpoint test (T3, W4) covers the new route | 5 (carries W4); the existing list-based tests are updated, see below |

## Existing tests updated
- `tests/RestaurantManagement.Web.Tests/Web/IdempotencyKeyWiringTests.cs` and `.../ClientTimeHeadersOpenApiTests.cs`: `/api/v1/invitations/preview` added to their `PublicWrites` list. Once the route exists these tests would treat it as a signed-in write and demand the idempotency and device-time headers. Both classes pass now and must pass after.

## Read closely before approving
- Scenario #9 — a signed-in member of another organization must get exactly the anonymous answer. This is the leak risk on a public endpoint.
- Scenarios #6 and #3 — all five bad tokens must give an identical body. #6 compares each to an unknown token and ignores `traceId`; confirm that is the meaning of "byte-identical" you want.
- Scenario #7 — checks the exact field set and that no ID or token appears in the raw body; the main guard against a prober learning internals.

## Assumptions
- Inviter name is "FirstName LastName", trimmed, as in the invitation email (Ana Souza / Ana Silva in the two test worlds).
- Roles inside a location are asserted without order; only locations are asserted sorted by name (the plan sorts locations only).
- Byte-identical error bodies exclude `traceId` (a per-request value).
- Controller stub throws `NotImplementedException` and has no `[AllowAnonymous]` or rate-limit attribute yet; the implementer adds them (so the anonymous and 429 tests fail now for the right reason).
- Request model has no validation attributes yet; the implementer adds `[Required]` and `[MaxLength(200)]` like `AcceptInvitationRequest`.
- Token length and rate limit are tested once at HTTP level (Web.Tests, no database), not in the service.
- Cross-tenant is tested only in Web.Tests with the real Organization module; the unit harness fakes `IOrganizationLookup`.

## Decisions taken
- Matrix IDs T175-T182 (next free after T174), inserted after T89 in the invitations part of section 10.
- W4 row set to ❌ and names scenario #5 until the preview is built.
