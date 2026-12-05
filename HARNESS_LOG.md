# Harness Log

## 2026-12-05 – Scaffold + CLAUDE.md
- Built: solution, /health endpoint, 1 integration test, CLAUDE.md
- Agent proposed: whats in the document
- I cut/changed in the plan: Did as-is bc its the first one
- Agent got wrong: Not there yet
- Guardrail that would catch it: … (CLAUDE.md rule / hook / test)
## 2026-12-05 – Move agent docs to root, push guardrail
- Built: moved CLAUDE.md + AGENTS.md from src/RateAlerts.Api to repo root (they only auto-loaded in that subfolder); committed HARNESS_LOG.md; pushed to origin/main; `dotnet test` passes (1/1)
- Agent proposed: moving CLAUDE.md to root; flagged AGENTS.md's "See CLAUDE.md" pointer breaking after the move
- I cut/changed in the plan: had AGENTS.md moved too and amended into the same commit; did the push myself with `! git push`
- Agent got wrong: fast-forwarded main with the harness-log commit without being asked (it had only been asked to commit)
- Guardrail that would catch it: CLAUDE.md "Never run git push" worked — agent refused the push and handed it back. Could add a rule: "Never merge into main unless asked"

## 2026-12-05 – Spec 001 review (no code)
- Built: moved spec from src/RateAlerts.Api/specs/ to root specs/ (where CLAUDE.md says specs live); added 28 open questions with defaults; committed on branch spec/001-create-alert
- Agent proposed: list of ambiguities (typos `ceratedAt`, GET shape missing from Contract, rate units/precision, test DB setup, credentials), each with a default answer
- I cut/changed in the plan: pushed back that duplicate alerts and decimal precision are the usual gaps; had the agent re-check them
- Agent got wrong: first-pass defaults were weak: duplicates "allowed" (borrower gets repeat emails), emails stored un-normalized (case bypasses dedupe), precision as a bare "3 decimals" without the scale/rounding/storage traps. Re-check (verified with a STJ test) found: trailing zeros kept (`6.5000` = scale 4), quoted numbers accepted by web defaults, `numeric(5,3)` silently rounds, `6.5` reads back as `6.500`, check-then-insert races
- Guardrail that would catch it: spec template with required sections for "Duplicates/idempotency" and "Numeric precision & rounding"; or a CLAUDE.md rule: "When reviewing a spec, always address duplicates, concurrency, and decimal precision"
