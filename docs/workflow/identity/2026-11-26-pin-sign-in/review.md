# Review: PIN sign-in on an enrolled tablet

**Verdict:** Fix first — the new PIN length cap changes what the login endpoint answers, but no matrix row or test covers it
**Build:** pass (0 errors, 6 existing warnings)   **Tests:** full suite runs in CI (Continuous Integration) — merge only when it is green

Second review, after one fix round. Scope: `git diff bfddfa6..HEAD`, that is 2a79c4f (baseline tests), c45374e (T1 and T2), 6103dc2 (matrix and DoD (Definition of Done: the checks that must pass to count as finished)) and 1fc22ac (review fixes). `python3 .claude/scripts/check-security-matrices.py` passes. Since the baseline, the only test change is the mechanical `async`/`await` fix in `PinSignInWebSupport.StoredRefreshTokenCountAsync`, reported in the T1 Delivered note. No package, backlog file or secret was added.

Earlier findings:
- Fix first 1 (parallel wrong PINs counted once): fixed. `PinFailureWriter` increments from the stored column and sets the lock in the same `UPDATE`. PostgreSQL runs concurrent updates of one row one after the other, and each one reads the latest count, so every wrong PIN is counted.
- Fix first 2 (no maximum length on `Pin`): fixed in code, but see Fix first 1 below.
- Fix first 3 (context map): fixed. The Identity to Organization row names the location-name lookup.
- Watch out 1 (PIN lock keys in `appsettings.json`): fixed. The keys are removed, so the tested `SecurityOptions` defaults ship.
- Watch out 2 and 3 (shared commit, two unlisted files): dropped, as recommended. `PinFailureWriter.cs` is a third unlisted file. It sits in an allowed folder, and the T2 Delivered note names it.

## Fix first
| # | File:line | Problem | Change |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Models/Pins/PinModels.cs:58, docs/security/identity-matrix.md:485 | `[StringLength(PinRulesAttribute.Length)]` is new behaviour. A PIN over 4 characters now gets 400 and is not counted, where before it got 401 `auth.invalid_pin` and was counted. The identity matrix has no row for this, and no test checks it. Row T296 covers only an empty or missing PIN. The attribute also has no `ErrorMessage`, so the 400 message is English only. Every other length cap in Identity uses `MaxLength(..., ErrorMessage = "MaxLengthAttribute_ValidationError")` (for example `VerifyEmailRequest.cs:20`) | Change it to `[MaxLength(PinRulesAttribute.Length, ErrorMessage = "MaxLengthAttribute_ValidationError")]`. Add row T297: "`POST api/v1/auth/pin/login` with a PIN over 4 characters: 400, translated message, not counted as a wrong PIN". Add a new test for the row, for example `PinLoginEndpointTests.Login_PinOverFourCharacters_Returns400AndIsNotCounted` in a new method or class. Do not edit the existing tests. Run `check-security-matrices.py --fix-tags` |

## Watch out
| # | File:line | Problem | Suggestion |
|---|---|---|---|
| 1 | src/RestaurantManagement.Modules.Identity/Services/Pins/PinSignInService.cs:84-92 | Counting is now atomic, but the lock is still checked against a row read before the PIN check. Wrong PINs sent in one burst all pass the check before the first count lands, so each of them is checked against the hash. A burst therefore gets about as many guesses as its size (up to 60 per IP (Internet Protocol) address per minute) before the lock holds. In-flight failures that land after the lock also start a new count. Password login has the same check-then-count pattern, and an attacker needs an enrolled tablet's token | To close the gap, reserve the attempt before checking the PIN. Use one conditional `UPDATE ... WHERE PinLockedUntil IS NULL OR PinLockedUntil <= now`, and refuse when it changes 0 rows. Otherwise drop this finding |
| 2 | src/RestaurantManagement.Modules.Identity/Services/Pins/PinLockRules.cs:3 | `using RestaurantManagement.Shared.Options;` is unused now that the options moved to `PinFailureWriter` | Remove the line |

## Check before merging
- **The lock-counting `UPDATE` in `PinFailureWriter.RecordDeviceFailureAsync`.** One `CASE` expression decides the window reset, the count and the lock. No test sends requests in parallel, so CI will not catch a regression. T286, T289 and T293 do cover the sequential window logic.
- **Writes with `ExecuteUpdateAsync` on a caller with no token.** These writes skip the audit and tenancy save checks. Each one is scoped by hand to the row ID and `OrganizationId`, and the members query filters by the device's organization (T277 and T294 prove this). Any later edit to these queries must keep that scoping.
- **The public members list shows staff first names and last-name initials to anyone holding a tablet token.** The plan flags this, and it is limited to the device's location.

## Decisions for you
None

## Pull request description
**PIN sign-in on an enrolled tablet (Identity)**

Staff can now sign in on a shared, enrolled tablet. The tablet sends its device token in the `X-Device-Token` header, shows who may sign in at its location, and signs a member in with their 4-digit PIN (Personal Identification Number). The result is a short PIN session bound to the tablet's location.

What changed
- Identity: `GET api/v1/auth/pin/members` lists active, verified, non-Owner members who have a PIN and any access level at the tablet's location. Each entry shows only `userId` and a display name such as "Ana S.". The call also updates the tablet's last seen time.
- Identity: `POST api/v1/auth/pin/login` checks the PIN and starts a PIN session. The access token carries `org_id` and `loc_id`. The refresh token goes in the cookie or, for native apps, in the body. A PIN over 4 characters is refused with 400.
- Identity: lockout. 5 wrong PINs lock that member on every tablet for 15 minutes. 20 wrong PINs on one tablet within 60 minutes lock that tablet for 15 minutes. Attempts during a lock are not counted. Wrong PINs are counted in one SQL update, so parallel attempts all count.
- Identity: every PIN refusal answers the same 401 `auth.invalid_pin` (unknown member, no PIN, wrong PIN, Owner, locked member or tablet). A missing, unknown or revoked tablet token answers 401 `device.invalid`. Both endpoints use the `PinSignIn` rate limit (60 per minute per IP address).
- Migration `AddPinLockout`: lock columns on `organization_members` and `devices`. It adds columns only and needs no backfill.
- Shared: four new `SecurityOptions` lock settings (code defaults, not in `appsettings.json`), plus messages in English, Portuguese and French.
- Context map: Identity to Organization now names the location-name lookup.
- Security matrices: identity rows T273-T297 and F34, and web row W4.

Outcome delivered: request item 7 (part 5 of 5), PIN sign-in with a short location session and lockout.

Risk and flags (from plan.md): High. These are new public endpoints, protected only by a device token and a 4-digit secret. The members endpoint lists staff names. Sign-in is never offline.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

## Fix round 2
Fixed after this review, with no new review run. Password login is unchanged.
- Fix first 1 (PIN length): `PinLoginRequest.Pin` now uses `MaxLength` with the translated message; row T297 and scenario 30 added. Commit 84d9ab6.
- Watch out 1 (burst of parallel wrong PINs): the attempt is now reserved with one conditional atomic update before the PIN is checked, for the member limit and the tablet limit. Row T298 and scenario 31 (`PinSignInBurstTests`, member limit) added. Watch out 2 (unused `using`) fixed in the same commit. Commit 80d1fa0.
