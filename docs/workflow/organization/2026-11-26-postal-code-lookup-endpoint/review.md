# Review: Postal-code lookup endpoint (Brazil)

**Verdict:** Ready to merge
**Build:** pass   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Second (final) review. Scope: `git diff 70b675e..HEAD`, that is commits fb8620c (baseline tests), 9124567 (B1),
e2f28f3 and 1f97eba (B2), and 056d9c8 (fix round).

- Build: `dotnet build RestaurantManagement.sln` gives 0 errors and 6 warnings, all in existing test files.
- `python3 .claude/scripts/check-security-matrices.py` passes. Organization OR93–OR101 and Shared SH153–SH158 are ✅, and each names a test that exists.
- No package was added, so `dotnet list package --vulnerable` was not run.
- DoD (Definition of Done: the checks that must pass to count as finished) item 3 is unticked on purpose. The affected-tests run was skipped by user instruction, so this is not a finding.

First review's Fix first 1 is resolved with option A:
- `PostalCodeService` and `IPostalCodeService` are new in `Services/PostalCodes/`. `IPostalCodeLookup` is a required constructor parameter.
- The order of checks is kept: organization, then any access, then `FindAsync` (`PostalCodeService.cs:33-39`). The mapper is a private static `MapToResponse`.
- `Services/` is split into `Locations/`, `Organizations/`, `BusinessDays/` and `PostalCodes/`. Namespaces match the folders, no file is loose, and every subfolder is under 10 files.
- `LocationService.cs` is back to 300 lines. Apart from its namespace and one `using` line, it is the same as at 70b675e. The optional `postalCodeLookup` parameter is gone.
- `OrganizationService.cs` has 307 lines, as it already had at 70b675e. This plan changed only its namespace, so its size is not this plan's finding.
- No string or path still uses the old `Modules.Organization.Services` namespace, in `src/`, `tests/` or `.claude/`.

Test changes since the baseline (`git diff fb8620c..HEAD -- tests/`) are mechanical only, in 23 files:
- 22 files change only their `using` line, to the new namespaces.
- `PostalCodeLookupServiceTests` changes its `CreateSut` (it now builds `PostalCodeService`), one `using` line and its class summary.
- No assertion, test name, `[Trait]` or `InlineData` row changed.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | docs/workflow/organization/2026-11-26-postal-code-lookup-endpoint/batches/B2.md:8,11 | The Files row still names `Services/ILocationService.cs`, `Services/LocationService.cs` and `Services/OrganizationErrorCodes.cs`. It does not name the new `Services/PostalCodes/IPostalCodeService.cs` and `PostalCodeService.cs`, the `Program.cs` registration, or the moved files. The Expected context row cites the old error-codes path. The Delivered note and the plan Assumptions record the move, but the Files row is what the Structure check reads. | Rewrite the Files row to match the delivered files: `add` the two `Services/PostalCodes/` files, `change` `Services/Organizations/OrganizationErrorCodes.cs` and `src/RestaurantManagement.Web/Program.cs`, and `move` the ten `Services/` files into their subfolders. Update the path in Expected context. |
| 2 | docs/workflow/organization/2026-11-26-postal-code-lookup-endpoint/scenarios.md:34,42 | "Existing tests updated: None" is no longer true: 22 existing test files changed their `using` line in 056d9c8. The assumption at line 42 (optional parameter on `LocationService`) is replaced by the one at line 43, but it still reads as current. | Line 34: list the 22 namespace-only `using` changes and say that no assertion changed. Line 42: mark it as replaced by the decision taken at review. |

## Check before merging
- `PostalCodeService.cs:33-39`: the organization check and the any-access check run before `IPostalCodeLookup.FindAsync`. This order stops the server from being an open proxy to ViaCEP, and scenarios #9 and #10 prove it over HTTP (Hypertext Transfer Protocol). Any later edit must keep it.
- The 429 limit is counted per IP (Internet Protocol) address (`AuthRateLimitPolicies.PostalCodeLookup`). It is only as good as the client IP the host sees: behind a proxy without trusted forwarded headers, every user shares one bucket. This setup comes from slice `2026-11-26-postal-code-client-and-rate-limits`. Confirm it for the deployment.
- The `Services/` split moves the files under three plans that are approved but not yet built on this branch. Their batch files still name the old paths:
  - `organization/2026-11-26-setup-progress-endpoint/batches/B1.md` names `Services/IOrganizationService.cs`
  - `organization/2026-11-26-onboarding-completed/batches/B1.md` names `Services/IOrganizationService.cs`
  - `payments/2026-11-26-payments-module-setup/batches/B3.md` names `Services/OrganizationLookup.cs`

  Their tester and implementer must use the new subfolders (`Services/Organizations/`). Note also that `OrganizationService.cs`, already at 307 lines, is over the hook limit for those plans.

## Decisions for you
None

## Pull request description
**Postal-code lookup endpoint (Brazil)**

The app can now fill in a Brazilian address from its CEP (Código de Endereçamento Postal: the Brazilian postal code), during onboarding and location setup.

- **Organization:** new `GET api/v1/postal-codes/{country}/{code}`. It answers 200 with `postalCode` (written `NNNNN-NNN`), `street`, `district`, `city`, `state` and `country`.
  - Only `BR` is supported, in any casing.
  - Other answers:
    - invalid CEP: 400 `postal_code.invalid`
    - unknown CEP: 404 `postal_code.not_found`
    - other country: 400 `postal_code.country_not_supported`
    - ViaCEP down or slow: 503 `postal_code.lookup_unavailable`, and the app then lets the person type the address
  - Messages are in English, Portuguese and French.
  - Who may use it: a signed-in member with an organization in the token and any access, the Owner included. The access check runs before any call to ViaCEP.
  - It is rate-limited per IP address with the `PostalCodeLookup` policy (429 with `Retry-After`).
  - It reads no organization data, so there is no cross-tenant case.
  - The lookup lives in a new `PostalCodeService`. The module's `Services/` folder is split into feature subfolders (`Locations/`, `Organizations/`, `BusinessDays/`, `PostalCodes/`) with matching namespaces. Existing tests changed only their `using` lines.
- **Shared:** first tests for the ViaCEP client. They cover invalid codes, mapping, `erro`, timeout, 500, bad JSON, no response body in logs and an unsupported country. No production change.
- **Security matrices:** Organization OR93–OR101 and Shared SH153–SH158, all ✅.
- **Outcome delivered:** #3, the app fills in a Brazilian address from its CEP.
- **Risk:** Medium. A new endpoint on a Shared contract (`IPostalCodeLookup`) and an external service (ViaCEP). No data change, no migration, no new package.
- **Flags:** T2 is a new integration (ViaCEP, through `IPostalCodeLookup`). Security: signed-in only and rate-limited per IP, so the server is no open proxy.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
