using IAmReady.Domain.Common;
using IAmReady.Domain.Enums;

namespace IAmReady.Domain.Entities.Commercial;

public class Plan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public PlanTier Tier { get; set; }
    public decimal PriceInEgp { get; set; }
    public int DailyPracticeAttempts { get; set; }
    public bool IsUnlimitedPractice { get; set; }
    public int DurationDays { get; set; } = 30;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();

    public void Validate()
    {
        if (PriceInEgp < 0)
            throw new DomainValidationException("Plan price in EGP cannot be negative.");
        if (DailyPracticeAttempts < 0)
            throw new DomainValidationException("Daily practice attempts cannot be negative.");
        if (DurationDays <= 0)
            throw new DomainValidationException("Plan duration days must be greater than zero.");
    }
}

public class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid PlanId { get; set; }
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.PendingPayment;
    public bool CancelAtPeriodEnd { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public Plan Plan { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public void ValidateDates()
    {
        if (EndDateUtc <= StartDateUtc)
            throw new DomainValidationException("Subscription EndDateUtc must be after StartDateUtc.");
    }

    public void Activate()
    {
        if (Status != SubscriptionStatus.PendingPayment)
            throw new ConflictException($"Cannot activate subscription from status {Status}.");
        Status = SubscriptionStatus.Active;
        CancelAtPeriodEnd = false;
        CancelledAtUtc = null;
    }

    public void AdminReactivate()
    {
        Status = SubscriptionStatus.Active;
        CancelAtPeriodEnd = false;
        CancelledAtUtc = null;
    }

    public void Cancel(DateTime utcNow, bool cancelAtPeriodEnd)
    {
        if (Status != SubscriptionStatus.Active && Status != SubscriptionStatus.PendingPayment)
            throw new ConflictException($"Cannot cancel subscription from status {Status}.");

        CancelledAtUtc = utcNow;
        if (Status == SubscriptionStatus.PendingPayment || !cancelAtPeriodEnd)
        {
            Status = SubscriptionStatus.Cancelled;
            CancelAtPeriodEnd = false;
        }
        else
        {
            CancelAtPeriodEnd = true;
        }
    }

    public void Expire()
    {
        if (Status != SubscriptionStatus.Active)
            throw new ConflictException($"Cannot expire subscription from status {Status}.");
        Status = SubscriptionStatus.Expired;
    }

    public bool IsCurrentlyActive(DateTime utcNow) =>
        Status == SubscriptionStatus.Active && EndDateUtc > utcNow;
}

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubscriptionId { get; set; }
    public string Provider { get; set; } = "SandboxSimulator";
    public string? ProviderTransactionRef { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? ReceiptNumber { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTime? PaidDateUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];

    public Subscription Subscription { get; set; } = null!;

    public void MarkPaid(string providerRef, string receiptNumber, DateTime paidDateUtc)
    {
        if (Status != PaymentStatus.Pending)
            throw new ConflictException($"Cannot confirm payment from status {Status}.");
        Status = PaymentStatus.Paid;
        ProviderTransactionRef = providerRef;
        ReceiptNumber = receiptNumber;
        PaidDateUtc = paidDateUtc;
    }

    public void MarkFailed()
    {
        if (Status != PaymentStatus.Pending)
            throw new ConflictException($"Cannot fail payment from status {Status}.");
        Status = PaymentStatus.Failed;
    }

    public void MarkCancelled()
    {
        if (Status != PaymentStatus.Pending)
            throw new ConflictException($"Cannot cancel payment from status {Status}.");
        Status = PaymentStatus.Cancelled;
    }

    public void MarkRefunded()
    {
        if (Status != PaymentStatus.Paid)
            throw new ConflictException($"Only Paid payments can be refunded; current status is {Status}.");
        Status = PaymentStatus.Refunded;
    }
}
