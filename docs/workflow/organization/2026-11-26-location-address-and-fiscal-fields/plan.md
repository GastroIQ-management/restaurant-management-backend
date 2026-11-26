# Plan: Location address details and Brazilian fiscal data

**Source:** Request: frontend onboarding gaps of 2026-11-26, item 2   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — schema change: five new location columns
**Kind:** Feature — locations gain new address and fiscal fields in requests and responses

## Summary
3 tasks in 2 batches. Locations gain optional `streetNumber`, `addressLine2` (Complemento) and
`district` (bairro), plus optional Brazilian fiscal data: `cnpj` (CNPJ, Cadastro Nacional da
Pessoa Jurídica: the Brazilian company tax ID) and `legalName` (Razão social). `postalCode` and
`state` already exist and stay required. Canada and USA (United States of America) get the
address fields only. Depends on slice `2026-11-26-optional-location-phone-and-code` (same files).

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Street number, address line 2 and district | B1 | P1 | — | #2 |
| 2 | T2 | CNPJ and legal name with check-digit validation | B1 | P1 | T1 | #2 |
| 3 | T3 | Make the new location fields offline-capable | B2 | P2 | T1, T2 | #2 |

## Flags
None

## Overall Definition of Done
- [ ] All tasks done, tests passing
- [ ] All Outcomes met (the request items this plan covers)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Street number, address line 2 and district
- [ ] T2 — CNPJ and legal name with check-digit validation
- [ ] T3 — Make the new location fields offline-capable

## Assumptions
- `district` (bairro) is added although the request does not list it — the CEP (Código de Endereçamento Postal: Brazilian postal code) lookup returns it and Brazilian invoices need it
- CNPJ is accepted for any location and validated by its two check digits, not tied to `country` — `country` is free text today; the app shows the fields only for Brazil
- CNPJ is stored as 14 digits (dots, slash and dash removed) and returned unformatted; it is not unique, since branches may share or change one
- Fiscal data follows the location edit rule (Locations Manage at that location, OR37) and writes no audit entry — it is not money, roles, permissions, settings or status
- Limits: street number 20, address line 2 100, district 100, legal name 150 characters
