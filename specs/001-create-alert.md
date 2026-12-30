# 001 - Create rate alert

## Goal 
A loan officer registers an alert so a borrower is notified when rates drop to a target

## Contract
POST /alerts
Request: { "borrowerEmail: string, "loanProduct": "30yr_fixed" | "15yr_fixed", "targetRate" : decimal }
201 Created -> { "id": guid, "status": "active", "ceratedAt" : utc } + Location header
400 -> ProblemDetails with field errors

### Acceptance criteria
1. Given a valid request, when POSTed, then 201 and the row exists in Postgres with status "active"
2. Given a invalid email, then 400 naming borrowerEmail.
3. Given targetRate <=0 or >15, then 400 naming targetRate
4. Given an unknown loanProduct, then 400.
5. Given a created alert, when GET /alerts/{id}, then 200 witht he same data; unknown id -> 404

## Techical notes
EF core + Npgsql, Connection string from appsettings (not hardcoded). Tests use the rate_alerts_test DB.

## Out of Scope
Auth, list/paging, notifications, queues, UI.


## Open questions
_Default in italics is what will be implemented unless answered otherwise._

### Contract
1. `ceratedAt` is a typo for `createdAt`? _Yes, `createdAt`._
2. GET /alerts/{id} response shape isn't in the Contract. Does "same data" include the request fields? _Return id, borrowerEmail, loanProduct, targetRate, status, createdAt._
3. Does the 201 body echo the request fields too? _Yes, same shape as GET._
4. Location header relative or absolute? _Relative: `/alerts/{id}`._
5. targetRate units: percent (6.5) or fraction (0.065)? _Percent._
6. targetRate precision:
   - a. Max decimals? 3 covers eighths (6.125, 6.375); sixteenths (6.0625) need 4. _3._
   - b. Too many decimals: reject or round? _Reject with 400 naming targetRate. Never round silently: a target of 6.1249 rounded to 6.125 changes when the alert fires._
   - c. Check the value, not the JSON scale: `6.5000` has scale 4 but is a valid 3-decimal rate. _Valid iff `value == Math.Round(value, 3)`; `6.5000` accepted, `6.1234` rejected._
   - d. Storage must match validation, or Postgres rounds anything validation lets through. _`numeric(5,3)`, set explicitly with `HasPrecision(5, 3)`._
   - e. Response scale: System.Text.Json keeps trailing zeros, so POST `6.5` reads back from `numeric(5,3)` as `6.500`. Is `6.5` → `6.500` acceptable? _Yes: 201 and GET both return 3 decimals (`6.500`) so they always match; tests compare numerically._
   - f. Quoted numbers: ASP.NET's web JSON defaults accept `"targetRate": "6.5"`. _Reject; the contract says decimal (requires turning off `AllowReadingFromString`)._
7. Boundaries: 15 valid, 0.001 valid, per `<=0 or >15`? _Yes._
8. Email validity rule, max length, trim, lowercase? _Decided: exactly one plain email address with a dot in the domain (`name@example.com`); anything else is a 400 naming borrowerEmail, including two addresses, a display name (`Bob <a@b.com>`), spaces or quotes, an IP address as the domain, or a domain with a leading, trailing or doubled dot. Trim surrounding whitespace, max 254 chars, store lowercased so duplicate checks (Q18) can't be bypassed by case._
9. loanProduct case-sensitive? _Yes, exact match only._
10. AC4: should the 400 name `loanProduct` like AC2/AC3? _Yes._
11. createdAt format and source? _ISO 8601 UTC with `Z`, set by the app via `TimeProvider`._
12. status: only "active" for now? _Yes; stored as string so values can be added later._

### Edge cases
13. Missing/null fields → 400 naming the field? _Yes._
14. Malformed JSON, empty body, wrong types → 400 ProblemDetails? _Yes; field errors where the field can be identified._
15. Multiple invalid fields: all errors or first? _All._
16. Error key casing? _camelCase, matching JSON (`borrowerEmail`)._
17. Unknown extra fields in request? _Ignored._
18. Duplicate alerts: each one sends the borrower another identical notification.
   - a. Exact duplicate (same email + product + targetRate, existing alert active): allow, reject, or return the existing one? _409 Conflict, ProblemDetails including the existing alert's id._
   - b. Same email + product, different targetRate: two active alerts, or replace the old one? _Allowed as separate alerts (e.g. a 6.0 and a 5.5 tier); confirm._
   - c. What makes two alerts "the same"? _Email trimmed and lowercased; targetRate compared numerically (6.5 == 6.500)._
   - d. Concurrency: an app-level "check then insert" lets two simultaneous POSTs both succeed. _Enforce with a unique partial index on (borrower_email, loan_product, target_rate) WHERE status = 'active'; map the unique violation to 409._
   - e. Client retries (double-click, timeout) are covered by (a)'s 409; an `Idempotency-Key` header is out of scope. _Agreed?_
   - f. New acceptance criterion: "Given an active alert, when the same email/product/rate is POSTed (in any email case), then 409 and no new row."
19. GET with non-guid id? _404 (route constraint)._
20. Non-JSON Content-Type? _415 (framework default)._
21. Record which loan officer created it? _No, out of scope with auth._

### Technical
22. Migrations: committed, and how applied? _Commit EF migrations; tests apply via `Migrate()`; no auto-migrate on app startup._
23. Naming: table/columns? _`alerts`, snake_case columns._
24. Test DB: who creates `rate_alerts_test`, where's its connection string, how is data isolated? _Local Postgres assumed; connection string from config/env var `ConnectionStrings__RateAlerts`; tests clean the table between runs._
25. Credentials: dev password in appsettings vs user-secrets/env var? _Placeholder-free connection string in `appsettings.Development.json` with no password; password via user-secrets or env var._
26. Should /health require the DB? _No; health test stays DB-free._
27. Packages: EF Core, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design` (migrations) — approved? _Assumed approved; required by Technical notes._
28. ID generation: Guid v4 or v7, app or DB? _`Guid.CreateVersion7()` in the app._
