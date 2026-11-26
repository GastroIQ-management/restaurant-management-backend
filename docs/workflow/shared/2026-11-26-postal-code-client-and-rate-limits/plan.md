# Plan: Postal-code lookup client and new rate-limit policies

**Source:** Request: frontend onboarding gaps of 2026-11-26, items 3 and 7 (foundations)   **Date:** 2026-11-26   **Status:** In progress
**Risk:** High — new Shared contract and a new external integration
**Kind:** Setup — client and wiring only, no endpoint yet; skips `/test`

## Summary
2 tasks in 2 batches. Adds a Shared contract `IPostalCodeLookup` with a ViaCEP client (a free
public Brazilian CEP service; CEP: Código de Endereçamento Postal, the Brazilian postal code),
registered in the Web host with a timeout, and two rate-limit policies used later: postal-code
lookup and PIN (Personal Identification Number) sign-in. Follows the `Shared/Services/Email`
precedent for an external service. Used by slices `2026-11-26-postal-code-lookup-endpoint` and
`2026-11-26-pin-sign-in`; depends on no other slice.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Shared postal-code lookup contract and ViaCEP client | B1 | P1 | — | #3 |
| 2 | T2 | Register the client and the two rate-limit policies | B2 | P1 | T1 | #3, #7 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | ViaCEP (`https://viacep.com.br`), public HTTP (HyperText Transfer Protocol) service, no key | — (built-in `HttpClient` factory) | Outbound call carries only the 8 CEP digits, HTTPS (secure HTTP) only |
| T2 | — | — | New rate limits per IP (Internet Protocol) address |

## Overall Definition of Done
- [ ] All tasks done; build passes; affected existing tests pass
- [ ] All Outcomes met (the request items this plan covers, as foundations)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [x] T1 — Shared postal-code lookup contract and ViaCEP client
- [ ] T2 — Register the client and the two rate-limit policies

## Assumptions
- ViaCEP is called directly with a 3-second timeout and no retry — the lookup is a convenience; on failure the person types the address
- The contract takes a country and answers "not supported" for anything but BR (Brazil) — Canada and the USA type their address (user's answer), and other providers can be added later
- Postal-code lookup limit: 30 per minute per IP address; PIN sign-in limit: 60 per minute per IP address — a busy restaurant shares one address across its tablets, while each PIN is also locked after 5 wrong tries (slice `2026-11-26-pin-sign-in`)
- No caching of answers — CEP data rarely changes but onboarding calls are few
