using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RateAlerts.Api.Data;

namespace RateAlerts.Api.Alerts;

public static class AlertEndpoints
{
    public static void MapAlertEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/alerts", CreateAsync);
        app.MapGet("/alerts/{id:guid}", GetAsync);
    }

    private static async Task<Results<Created<AlertResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateAlertRequest request, AlertsDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var errors = CreateAlertValidator.Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var alert = new Alert
        {
            Id = Guid.CreateVersion7(),
            BorrowerEmail = request.BorrowerEmail!.Trim().ToLowerInvariant(),
            LoanProduct = request.LoanProduct!,
            TargetRate = ToStoredScale(request.TargetRate!.Value),
            Status = AlertStatus.Active,
            CreatedAt = ToStoredPrecision(clock.GetUtcNow().UtcDateTime),
        };

        db.Alerts.Add(alert);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateActiveAlert(ex))
        {
            return await DuplicateProblemAsync(alert, db, cancellationToken);
        }

        return TypedResults.Created($"/alerts/{alert.Id}", AlertResponse.From(alert));
    }

    private static async Task<Results<Ok<AlertResponse>, ProblemHttpResult>> GetAsync(
        Guid id, AlertsDbContext db, CancellationToken cancellationToken)
    {
        var alert = await db.Alerts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

        return alert is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, detail: $"Alert {id} was not found.")
            : TypedResults.Ok(AlertResponse.From(alert));
    }

    // The unique index, not a prior query, decides what is a duplicate, so simultaneous requests cannot both succeed.
    private static bool IsDuplicateActiveAlert(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AlertsDbContext.ActiveAlertUniqueIndex,
        };

    private static async Task<ProblemHttpResult> DuplicateProblemAsync(
        Alert alert, AlertsDbContext db, CancellationToken cancellationToken)
    {
        var existingId = await db.Alerts
            .Where(a => a.BorrowerEmail == alert.BorrowerEmail
                && a.LoanProduct == alert.LoanProduct
                && a.TargetRate == alert.TargetRate
                && a.Status == AlertStatus.Active)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            detail: "An active alert with the same borrowerEmail, loanProduct and targetRate already exists.",
            extensions: new Dictionary<string, object?> { ["existingAlertId"] = existingId });
    }

    // POST answers from memory and GET from Postgres, so values are put in their stored form before saving.

    /// <summary>Gives a validated rate the three decimals of numeric(5,3): 6.5 becomes 6.500.</summary>
    private static decimal ToStoredScale(decimal rate) => Math.Round(rate, 3) + 0.000m;

    /// <summary>Drops the sub-microsecond ticks that timestamptz cannot hold.</summary>
    private static DateTime ToStoredPrecision(DateTime utc) =>
        utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond));
}
