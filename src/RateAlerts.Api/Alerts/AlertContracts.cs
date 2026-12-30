namespace RateAlerts.Api.Alerts;

public sealed record CreateAlertRequest(string? BorrowerEmail, string? LoanProduct, decimal? TargetRate);

public sealed record AlertResponse(
    Guid Id,
    string BorrowerEmail,
    string LoanProduct,
    decimal TargetRate,
    string Status,
    DateTime CreatedAt)
{
    public static AlertResponse From(Alert alert) =>
        new(alert.Id, alert.BorrowerEmail, alert.LoanProduct, alert.TargetRate, alert.Status, alert.CreatedAt);
}
