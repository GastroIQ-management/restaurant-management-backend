# Review: Postal-code lookup client and new rate-limit policies

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 existing warnings in test projects)   **Tests:** full suite runs in CI — merge only when it is green

Terms: CEP (Código de Endereçamento Postal: the Brazilian postal code). DoD (Definition of Done: the checks a task must pass to count as finished). DTO (Data Transfer Object: a plain request or response shape). IP (Internet Protocol) address: the caller's network address. Setup plan: a plan with no behaviour a user or client sees, so it has no `scenarios.md` and no baseline commit.

Scope: only this plan's commits after `aaaa5fb`: `ee4f15c` (T1), `c4bcc03` (T2) and the fix commit `228ca3b`. This is the second and final review. The two uncommitted test files under `tests/RestaurantManagement.Web.Tests/Shared/` are the user's and were not reviewed.

Checked and clean:
- Completeness: T1 and T2 are ticked, and both Delivered notes are written. The unticked Overall DoD line is the CI (Continuous Integration) run, which cannot be ticked before the pull request.
- Tests (Setup rule): `git diff aaaa5fb..HEAD -- tests/` is empty. No test was added, edited, deleted or skipped.
- Scope: no endpoint, migration, package or `[AllowAnonymous]` was added. The two policies are registered, but no endpoint uses them yet. The new Shared contract `IPostalCodeLookup` is flagged as High risk in `plan.md`.
- Security: the outbound call carries only the 8 CEP digits, after they are checked. The base address must be absolute HTTPS (`PostalCodeLookupOptionsValidator`). Failures log only the exception type or the status code, never the body or the CEP. Caller cancellation is re-thrown, and the 3-second timeout gives Unavailable.
- Security matrices: `check-security-matrices.py` passes. No matrix row is needed yet, because no endpoint uses this code.
- Module relations: no module uses the contract yet. Shared platform services are not listed in `context-map.md`.
- Secrets: none. `https://viacep.com.br` is a public address with no key.
- Commits: one per task, Conventional Commits, and no scenario numbers (correct for Setup).
- Backlog: no new backlog file.

## Second review (after the fix round)
- Fix first 1 of the first review is solved by `228ca3b`. `PostalCodeLookupOptions.cs` and `PostalCodeLookupOptionsValidator.cs` now sit in `src/RestaurantManagement.Shared/Services/PostalCodes/` (7 files), namespace `RestaurantManagement.Shared.Services.PostalCodes`. `Shared/Options/` is back to its 10 files. The unused `using RestaurantManagement.Shared.Options;` is removed, and no other file refers to the old namespace for these classes.
- The B1 Delivered note records the move and the validator that is not in the Files row.
- `228ca3b` is a pure move: one commit, Conventional Commits, no behaviour change, no test touched.
- Build passes (0 errors, the same 6 warnings in test projects). `check-security-matrices.py` passes.
- The two Watch outs of the first review (CEP dash handling, response buffer size) were not taken in the fix pass, so they are dropped.

## Check before merging
- **Startup now depends on `PostalCodeLookup:BaseAddress`** (`ValidateOnStart`). Any deployed configuration that replaces `appsettings.json` must keep this key as an absolute HTTPS address, or the app will not start.
- **New Shared contract `IPostalCodeLookup`** (High risk, flagged). The statuses Found, NotFound, Invalid, NotSupported and Unavailable are now the contract that the lookup endpoint slice turns into HTTP answers. Confirm the shape before that slice builds on it.
- **New limits are not guarded yet.** 30 per minute (postal-code lookup) and 60 per minute (PIN sign-in) per IP address are not in the identity matrix T18 header or in `ShippedLimitsTests`. The slices that use them must add those rows. The implementer ran only 4 test classes, so a green CI is the real check.

## Decisions for you
None

## Pull request description
**Postal-code lookup client and two new rate-limit policies (setup, no endpoint yet)**

Adds the groundwork for the onboarding address lookup and PIN (Personal Identification Number) sign-in. No endpoint changes in this pull request.

- **Shared:** new contract `IPostalCodeLookup.FindAsync(country, code)` with a ViaCEP client (a free public Brazilian CEP service). It supports only Brazil and answers NotSupported for Canada and the USA. It accepts a CEP with or without the dash, and rejects anything that is not 8 digits without calling ViaCEP. A timeout, an error status or bad JSON gives Unavailable and is logged without the response body. Options: `PostalCodeLookup:BaseAddress` (HTTPS only, checked at startup) and `TimeoutSeconds` (3). New rate-limit names `postal-code-lookup` and `pin-sign-in`, with checked defaults.
- **Web:** registers the client as a typed `HttpClient` and adds the two per-IP policies: 30 per minute for postal-code lookup and 60 per minute for PIN sign-in.
- **Outcomes:** foundations for request items #3 (postal-code lookup) and #7 (PIN sign-in).
- **Risk and flags:** High, because this is a new Shared contract and a new external integration (ViaCEP, public, no key). No new package. The outbound call sends only the 8 CEP digits, over HTTPS.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
