# Plan: Postal-code lookup endpoint (Brazil)

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 3   **Date:** 2026-11-26   **Status:** In progress
**Risk:** Medium — new endpoint on a Shared contract and an external service; no data change
**Kind:** Feature — the app fills a Brazilian address from its CEP

## Summary
2 tasks in 2 batches. `GET api/v1/postal-codes/{country}/{code}` answers the street, district,
city and state of a Brazilian CEP (Código de Endereçamento Postal: the Brazilian postal code)
through the ViaCEP client; other countries answer "not supported". The client gets its first
tests here (its slice was Setup). Depends on slice `2026-11-26-postal-code-client-and-rate-limits`.
Postal-code answers are not offline data (online lookup only): no offline task.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Tests for the ViaCEP client answers | B1 | P1 | — | #3 |
| 2 | T2 | Postal-code lookup endpoint | B2 | P1 | T1 | #3 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T2 | ViaCEP, through `IPostalCodeLookup` | — | Signed-in only, rate-limited per IP (Internet Protocol) address, so the server is no open proxy |

## Overall Definition of Done
- [x] All tasks done, tests passing
- [x] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [x] No out-of-scope changes

## Checklist
- [x] T1 — Tests for the ViaCEP client answers
- [x] T2 — Postal-code lookup endpoint

## Assumptions
- Any signed-in member with an organization in the token and any access may look up (the Owner during onboarding included) — it reads no organization data
- The country is in the route (`BR` only, any casing) — the platform never assumes a country default
- Answers: invalid CEP 400 `postal_code.invalid`; unknown CEP 404 `postal_code.not_found`; other country 400 `postal_code.country_not_supported`; ViaCEP down or slow 503 `postal_code.lookup_unavailable`, so the app lets the person type
- The endpoint sits in Organization (addresses belong to locations). Decision taken at review: option A, postal-code lookup moved to `PostalCodeService` and `Services/` split into feature subfolders; tests changed only mechanically (supersedes the earlier assumption that `LocationService` serves it and `Services/` stays at 9 files)
