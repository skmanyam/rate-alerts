using System.Net.Mail;

namespace RateAlerts.Api.Alerts;

public static class CreateAlertValidator
{
    public const string BorrowerEmailField = "borrowerEmail";
    public const string LoanProductField = "loanProduct";
    public const string TargetRateField = "targetRate";

    private const int MaxEmailLength = 254;
    private const decimal MaxTargetRate = 15m;
    private const int TargetRateDecimals = 3;

    private static readonly string[] LoanProducts = ["30yr_fixed", "15yr_fixed"];

    /// <summary>Returns one entry per invalid field; empty when the request is valid.</summary>
    public static Dictionary<string, string[]> Validate(CreateAlertRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var email = request.BorrowerEmail?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            errors[BorrowerEmailField] = ["borrowerEmail is required."];
        }
        else if (email.Length > MaxEmailLength)
        {
            errors[BorrowerEmailField] = [$"borrowerEmail must be at most {MaxEmailLength} characters."];
        }
        else if (!MailAddress.TryCreate(email, out _))
        {
            errors[BorrowerEmailField] = ["borrowerEmail must be a valid email address."];
        }

        if (!LoanProducts.Contains(request.LoanProduct, StringComparer.Ordinal))
        {
            errors[LoanProductField] = [$"loanProduct must be one of: {string.Join(", ", LoanProducts)}."];
        }

        if (request.TargetRate is not { } rate)
        {
            errors[TargetRateField] = ["targetRate is required."];
        }
        else if (rate is <= 0 or > MaxTargetRate)
        {
            errors[TargetRateField] = [$"targetRate must be greater than 0 and at most {MaxTargetRate}."];
        }
        else if (rate != Math.Round(rate, TargetRateDecimals))
        {
            errors[TargetRateField] = [$"targetRate must have at most {TargetRateDecimals} decimal places."];
        }

        return errors;
    }
}
