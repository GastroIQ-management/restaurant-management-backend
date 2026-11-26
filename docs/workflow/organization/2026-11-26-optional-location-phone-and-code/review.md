# Review: Optional location phone number and code

**Verdict:** Ready to merge
**Build:** pass (0 errors, 6 warnings in existing test files)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Scope reviewed: this plan's commits only (`git diff 49d4274..HEAD`): ff8a151 (baseline tests), 977e347 (T1),
496bbfa (T2), d922169 (fix round: code numbering moved to its own class) and 5833fbd (T2 Files row).
No spec exists. The source is the plain-language request, `plan.md`, `batches/` and `scenarios.md`.

Second review, after one fix round. The earlier Fix first is solved:
- The five blank lines deleted outside the task are back. `LocationService.cs` now differs from
  49d4274 only in the create, retry and edit-code lines.
- The code-numbering rule now lives in `Services/LocationCodeGenerator.cs` (26 lines, one job).
  `LocationService.cs` is 295 lines.
- The new file is in the T2 "Files" row of `batches/B2.md`, and the Delivered note records the change.
- The generator is an `internal sealed` helper created in the `LocationService` constructor, not
  registered in DI (dependency injection). Read-only tests build `LocationService` with a fixed
  constructor, so this is the only option. The module already does this for helpers, for example
  `SessionService` with `LoginLockout` and `OrganizationMembership` in Identity.

Other checks:
- Tests: `git diff ff8a151..HEAD -- tests/` is empty. No test was edited, deleted, skipped or
  weakened after the baseline.
- Security matrices: `python3 .claude/scripts/check-security-matrices.py` passes (Organization: 151 named tests).
- Scope: no new package, public endpoint or Shared contract. The only migration is the flagged
  `MakeLocationPhoneOptional`.
- Commits: Conventional Commits. Scenario numbers are in each body. No commit was amended or combined.
- Secrets: none in the diff.
- Backlog: no backlog file added.

The fix round fixed none of the three earlier Watch outs, so they are dropped and not listed again.
Watch out 3 (10 lost races) is now an item in the pull request description below.

## Check before merging
- `LocationService.SaveWithGeneratedCodeAsync` (lines 95–111): on a clash, the retry detaches the
  failed entity and asks `LocationCodeGenerator.NextFreeAsync` for a new code. Only scenario 8
  proves this (5 creates at once, PostgreSQL only). Check that test in CI.
- Edit is a full update. A `PUT` without `phoneNumber` clears the stored phone (line 129). A `PUT`
  without `code` keeps the stored code (lines 133–134). A client that sends only some fields loses
  the phone number, so the frontend must always send the phone it has.
- Migration `20261126230155_MakeLocationPhoneOptional` only makes `phone_number` nullable, and no
  data exists yet. Its `Down` puts back `NOT NULL` with default `""`.

## Decisions for you
None

## Pull request description
**Location phone number and code are now optional (onboarding request, item 1)**

The onboarding location step never asks for a phone number or a location code. You can now create
or edit a location without either one.

**Organization module**
- `POST api/v1/locations` without `code` gets the lowest free `LOC<n>` code in the organization
  (LOC1, LOC2, …). It skips hand-typed codes and ignores other organizations' codes. A blank code
  counts as omitted. A sent code follows the same rules as before: 10 letters and digits at most,
  unique, stored in upper case.
- Creates without a code at the same moment all succeed with different codes. If a generated code
  clashes on the unique index, a new one is generated, up to 10 tries. The numbering lives in its
  own class, `LocationCodeGenerator`.
- After 10 lost races, a create without a code answers `location.code_already_used`. This is very
  unlikely at restaurant scale. The frontend should show a plain "try again" message for it.
- `PUT api/v1/locations/{id}` without `code` keeps the stored code. Without `phoneNumber` it clears
  the phone (full update).
- `phoneNumber` is optional and nullable in requests and responses. A blank phone becomes null.
  A sent phone must be a phone number (same rule as registration), 20 characters at most.
- Migration `MakeLocationPhoneOptional`: `locations.phone_number` becomes nullable.
- Offline: an idempotent replay returns the same generated code. A retry with the same ID gets
  409 `id.already_used` and uses up no code. The changes feed returns the generated code and a
  null phone.
- Security matrix: rows OR26, OR27, OR28, OR59, OR74 and OR79 extended, OR84 and OR85 added,
  all ✅.

**Outcomes delivered:** #1 — a location can be created and edited with no phone number and no code.

**Risk:** High (schema change: `phone_number` becomes nullable; no live data). Flags: none.
The API change is additive inside v1: required fields became optional, and the response
`phoneNumber` may now be null.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
