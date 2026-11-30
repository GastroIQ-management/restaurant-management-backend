# Review: Location address details and Brazilian fiscal data

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 warnings, none in this plan's files)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Second and final review, after the fix round. Scope: commits 7ab8139 (baseline tests), 0390236, b90194b, 64f947a,
1eb6ebb and e3ebb94 (fix round), range `6fe4583..HEAD`, on the shared branch `feat/2026-11-26-onboarding-backend`.
There is no `spec.md`: the plan was made from a request. `python3 .claude/scripts/check-security-matrices.py` passes.
The unstaged `IdempotencyKey*Tests.cs` whitespace changes are outside this plan and were not reviewed.

First review: Fix first 1 is fixed in e3ebb94. `NormalizeCode` and `EnsureCodeIsFreeAsync` now live in
`LocationCodeGenerator` as `Normalize` and `EnsureFreeAsync`, with the same query, error code and message.
`LocationService.cs` is back to 300 lines, the limit. Watch out 3 is fixed: OR89 now says "400 on `Cnpj`".
Watch outs 1, 2 and 4 were dropped in the fix pass. No test file changed in e3ebb94. Since the baseline,
only 1eb6ebb touched tests, and that change was already judged mechanical.

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Organization/Services/LocationService.cs:239 | The comment says "A concurrent request can pass the check above", but that check moved to `LocationCodeGenerator.EnsureFreeAsync` in e3ebb94. Nothing above it in this file checks codes now | Reword it on the same line, for example "A concurrent request can pass the code check (`EnsureFreeAsync`); the unique index then rejects the second one." The file stays at 300 lines |

## Check before merging
- **e3ebb94, the fix-round refactor.** The moved code is unchanged. `LocationCodeGenerator` now takes the
  localizer, and `LocationService` (line 48) is the only place that creates it. `LocationService.cs` is at
  exactly 300 lines. The next change that adds a line to this file will be blocked by the structure hook,
  so the next location feature must first split the service.
- **CNPJ validation and normalisation** (`Models/CnpjAttribute.cs`). The raw value is validated first. `Normalize`
  only strips `.`, `/` and `-` from a value that is already valid, and an invalid value is passed through
  unchanged. Letters and non-ASCII digits are refused. Check the shapes in `CnpjAttributeTests` against real CNPJs.
- **Edit replaces every new field.** A PUT (full update request) that leaves out a field clears it (scenario 3).
  A client that sends only part of the location will silently erase the street number, district, CNPJ (Brazilian
  company tax ID) or legal name.

## Decisions for you
None

## Pull request description
**Locations: address details and Brazilian fiscal data (Organization)**

Locations now accept and return five optional fields: `streetNumber`, `addressLine2` (Complemento), `district` (bairro), `cnpj` (Brazilian company tax ID) and `legalName` (Razão social). The frontend shows the fiscal fields only for Brazil. Canada and the USA use the address fields only.

- Organization:
  - Five nullable columns on `locations`, added in one migration: `AddLocationAddressAndFiscalFields`.
  - Create and edit accept the fields. Blank values are stored as null, and an edit that leaves a field out clears it.
  - Length limits are 20, 100, 100 and 150 characters. A value over its limit gets a translated 400.
  - New `CnpjAttribute` checks both check digits, with or without the mask. The CNPJ is stored and returned as 14 digits. It is not unique and not tied to `country`.
  - The list, create, edit, 409 conflict body and changes feed all carry the new fields through `MapToResponse`. Versions change when any of them is edited.
  - Location code normalisation and the code-free check moved from `LocationService` into `LocationCodeGenerator`, with no behaviour change, to keep the service within the 300-line limit.
- Shared: the `Cnpj_ValidationError` message in English, Portuguese and French.
- Security matrix: rows OR86 to OR92 added, all ✅.

Outcome delivered: request item #2 (frontend onboarding gaps of 2026-11-26).
Risk: High — schema change (five new location columns; no data exists yet). Flags: none.
Fiscal data follows the location edit rule (Locations Manage, OR37) and writes no audit entry.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
