using Microsoft.EntityFrameworkCore;
using RateAlerts.Api.Alerts;

namespace RateAlerts.Api.Data;

public sealed class AlertsDbContext(DbContextOptions<AlertsDbContext> options) : DbContext(options)
{
    public const string ActiveAlertUniqueIndex = "ux_alerts_active_email_product_rate";

    public DbSet<Alert> Alerts => Set<Alert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Alert>(alert =>
        {
            alert.ToTable("alerts");
            alert.HasKey(a => a.Id).HasName("pk_alerts");
            alert.Property(a => a.Id).HasColumnName("id").ValueGeneratedNever();
            alert.Property(a => a.BorrowerEmail).HasColumnName("borrower_email").HasMaxLength(254);
            alert.Property(a => a.LoanProduct).HasColumnName("loan_product");
            alert.Property(a => a.TargetRate).HasColumnName("target_rate").HasPrecision(5, 3);
            alert.Property(a => a.Status).HasColumnName("status");
            alert.Property(a => a.CreatedAt).HasColumnName("created_at");

            alert.HasIndex(a => new { a.BorrowerEmail, a.LoanProduct, a.TargetRate })
                .IsUnique()
                .HasFilter($"status = '{AlertStatus.Active}'")
                .HasDatabaseName(ActiveAlertUniqueIndex);
        });
    }
}
