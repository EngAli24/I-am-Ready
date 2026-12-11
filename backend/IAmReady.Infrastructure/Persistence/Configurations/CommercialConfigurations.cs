using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IAmReady.Infrastructure.Persistence.Configurations;

public sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.Tier).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.PriceInEgp).HasPrecision(10, 2);

        builder.HasIndex(p => p.Name).IsUnique();

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Plans_Tier", "[Tier] IN ('Free', 'Premium')");
            t.HasCheckConstraint("CK_Plans_Price", "[PriceInEgp] >= 0");
            t.HasCheckConstraint("CK_Plans_DailyAttempts", "[DailyPracticeAttempts] >= 0");
            t.HasCheckConstraint("CK_Plans_Duration", "[DurationDays] > 0");
        });
    }
}

public sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasIndex(s => s.PlanId);
        builder.HasIndex(s => s.StudentId)
            .IsUnique()
            .HasFilter("[Status] = 'Active'")
            .HasDatabaseName("UX_Subscriptions_OneActivePerStudent");

        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Plan)
            .WithMany(p => p.Subscriptions)
            .HasForeignKey(s => s.PlanId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Subscriptions_Status", "[Status] IN ('PendingPayment', 'Active', 'Cancelled', 'Expired')");
            t.HasCheckConstraint("CK_Subscriptions_Dates", "[EndDateUtc] > [StartDateUtc]");
        });
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Provider).HasMaxLength(50).IsRequired();
        builder.Property(p => p.ProviderTransactionRef).HasMaxLength(150);
        builder.Property(p => p.Amount).HasPrecision(10, 2);
        builder.Property(p => p.Currency).HasMaxLength(10).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.ReceiptNumber).HasMaxLength(60);
        builder.Property(p => p.IdempotencyKey).HasMaxLength(128);
        builder.Property(p => p.RowVersion).IsRowVersion();

        builder.HasIndex(p => p.SubscriptionId);
        builder.HasIndex(p => p.ProviderTransactionRef)
            .IsUnique()
            .HasFilter("[ProviderTransactionRef] IS NOT NULL");
        builder.HasIndex(p => p.IdempotencyKey)
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_Payments_IdempotencyKey");

        builder.HasOne(p => p.Subscription)
            .WithMany(s => s.Payments)
            .HasForeignKey(p => p.SubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] >= 0");
            t.HasCheckConstraint("CK_Payments_Status", "[Status] IN ('Pending', 'Paid', 'Failed', 'Refunded', 'Cancelled')");
        });
    }
}
