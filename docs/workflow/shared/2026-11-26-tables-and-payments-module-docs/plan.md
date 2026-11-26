# Plan: Register the Tables and Payments modules in the docs

**Source:** Request: frontend onboarding gaps of 2026-11-26, Done-screen checklist (tables, payment methods)   **Date:** 2026-11-26   **Status:** Approved
**Risk:** High — two new modules (root rules, matrices, context map)
**Kind:** Setup — documentation and tooling only; skips `/test`

## Summary
2 tasks in 2 batches. Before any code, the two new modules get their rules on paper: a module
`CLAUDE.md` each, an empty security matrix each (row IDs TB/TBD for Tables, PM/PMD for
Payments) registered in the matrix check, the root `CLAUDE.md` tables and commit scopes, the
context map and the domain skill. First slice of the Tables and Payments work; slices
`2026-11-26-tables-module-setup` and `2026-11-26-payments-module-setup` follow. Depends on no
other slice.

## Tasks
| Order | ID | Task | Batch | Priority | Depends on | Outcome |
|---|---|---|---|---|---|---|
| 1 | T1 | Module notes, matrices and matrix check | B1 | P1 | — | #8 |
| 2 | T2 | Root rules, commit scopes, context map and domain skill | B2 | P1 | T1 | #8 |

## Flags
| Task | New integration | New library | Security |
|---|---|---|---|
| T1 | — | — | New module (two): new security matrices |
| T2 | — | — | New module (two): new relations in the context map |

## Overall Definition of Done
- [ ] All tasks done; build passes; affected existing tests pass
- [ ] All Outcomes met (the request items this plan covers, as foundations)
- [ ] Affected tests green after the last batch; full suite green in CI (Continuous Integration)
- [ ] No out-of-scope changes

## Checklist
- [ ] T1 — Module notes, matrices and matrix check
- [ ] T2 — Root rules, commit scopes, context map and domain skill

## Assumptions
- No module brief is written (`/module` step 0 skipped, as the user asked); scope stays at what the onboarding checklist needs, and the modules get briefs before they grow
- The module is named Tables, as asked; the domain skill's proposed "Floor" module (dining room and its tables, marked [confirm]) becomes Tables
- Payments is a module of its own now (accepted payment methods), the start of the later point of sale with Pix (Brazilian instant payment), card or cash
- Commit scopes `tables` and `payments`
