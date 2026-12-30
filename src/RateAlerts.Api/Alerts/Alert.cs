namespace RateAlerts.Api.Alerts;

public sealed class Alert
{
    public required Guid Id { get; init; }
    public required string BorrowerEmail { get; init; }
    public required string LoanProduct { get; init; }
    public required decimal TargetRate { get; init; }
    public required string Status { get; init; }
    public required DateTime CreatedAt { get; init; }
}

public static class AlertStatus
{
    public const string Active = "active";
}
