# Rate alerts

Rate-drop alert service. .NET 10 minimal API + xUnit. Practice repo for agent workflows.

## Commands
- Build: `dotnet build`
- Test: `dotnet test`
- Format: `dotnet format`

## Layout
- src/RateAlerts.Api: endpoints, domain, data access
- tests/RateAlerts.Tests: Integration tests (WebApplicationFactory)
- specs/: one markdown spec per feature; implement only what the spec says

## Rules
- Write or update a test before changing behavior. Done = `dotnet test` passes.
- Keep diffs small: one spec per branch
- Use async/await for all I/O; no `.Result` or `.Wait()`
- Validate request input at the endpoint; return ProblemDetails on errors.

## Never
- Never add packages without saying why in the plan.
- Never touch .env or secrets; never commit credentials.
- Never run `git push` or delete files outside src/ and tests/.
