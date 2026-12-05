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
