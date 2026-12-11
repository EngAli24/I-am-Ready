using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Commercial;

public sealed record PlanDto(
    Guid Id,
    string Name,
    string? Description,
    PlanTier Tier,
    decimal PriceInEgp,
    int DailyPracticeAttempts,
    bool IsUnlimitedPractice,
    int DurationDays,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record UpsertPlanRequest(
    string Name,
    string? Description,
    PlanTier Tier,
    decimal PriceInEgp,
    int DailyPracticeAttempts,
    bool IsUnlimitedPractice,
    int DurationDays);

public sealed record SubscriptionDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid PlanId,
    string PlanName,
    PlanTier PlanTier,
    decimal PlanPriceInEgp,
    int DailyPracticeAttempts,
    bool IsUnlimitedPractice,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    SubscriptionStatus Status,
    bool CancelAtPeriodEnd,
    DateTime? CancelledAtUtc,
    DateTime CreatedAtUtc);

public sealed record SubscribeRequest(Guid PlanId, string Provider = "SandboxSimulator");
public sealed record RenewSubscriptionRequest(string Provider = "SandboxSimulator");
public sealed record AdminUpdateSubscriptionStatusRequest(SubscriptionStatus Status, DateTime? EndDateUtc = null);

public sealed record PaymentDto(
    Guid Id,
    Guid SubscriptionId,
    Guid StudentId,
    string PlanName,
    string Provider,
    string? ProviderTransactionRef,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string? ReceiptNumber,
    DateTime? PaidDateUtc,
    DateTime CreatedAtUtc);

public sealed record PaymentDetailDto(
    Guid Id,
    Guid SubscriptionId,
    Guid StudentId,
    string StudentName,
    string PlanName,
    string Provider,
    string? ProviderTransactionRef,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string? ReceiptNumber,
    DateTime? PaidDateUtc,
    DateTime CreatedAtUtc);

public sealed record PaymentReceiptDto(
    string ReceiptNumber,
    Guid PaymentId,
    Guid SubscriptionId,
    string StudentName,
    string StudentEmail,
    string PlanName,
    decimal Amount,
    string Currency,
    string Provider,
    string? ProviderTransactionRef,
    DateTime PaidDateUtc);

public sealed record CheckoutActionDto(
    string Mode,
    string Provider,
    string Instructions,
    bool RequiresExplicitConfirmation);

public sealed record SubscriptionCheckoutDto(
    SubscriptionDto Subscription,
    PaymentDetailDto Payment,
    CheckoutActionDto CheckoutAction);

public sealed record SandboxConfirmPaymentRequest(PaymentStatus Outcome);
public sealed record RefundPaymentRequest(string Reason);

public sealed record SubscriptionAccessSnapshot(
    bool HasActivePremium,
    string PlanName,
    PlanTier Tier,
    int DailyPracticeAttempts,
    bool IsUnlimitedPractice,
    DateTime? EndDateUtc);

public sealed record PaymentProviderCheckoutResult(
    string ProviderTransactionRef,
    string Mode,
    string Instructions);

public sealed record PaymentProviderRefundResult(
    bool Succeeded,
    string? ProviderRefundRef,
    string? FailureReason = null);

public interface IPaymentProviderStrategy
{
    string ProviderKey { get; }
    bool IsSandbox { get; }
    Task<PaymentProviderCheckoutResult> InitiateCheckoutAsync(Guid paymentId, decimal amount, string currency, CancellationToken ct = default);
    Task<bool> VerifyConfirmationAsync(string? providerRef, PaymentStatus requestedOutcome, CancellationToken ct = default);
    Task<PaymentProviderRefundResult> RefundAsync(string? providerRef, decimal amount, string currency, string reason, CancellationToken ct = default);
}

public interface IPaymentProviderFactory
{
    IPaymentProviderStrategy Resolve(string providerKey);
    IReadOnlyCollection<string> SupportedProviders { get; }
}

public interface ISubscriptionAccessService
{
    Task<SubscriptionAccessSnapshot> GetStudentAccessSnapshotAsync(Guid studentId, CancellationToken ct = default);
    Task<int> GetRemainingDailyPracticeAttemptsAsync(Guid studentId, CancellationToken ct = default);
}

public interface ICommercialService
{
    Task<IReadOnlyList<PlanDto>> GetPlansAsync(bool includeInactive, CancellationToken ct = default);
    Task<PlanDto> CreatePlanAsync(UpsertPlanRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<PlanDto> UpdatePlanAsync(Guid planId, UpsertPlanRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<PlanDto> SetPlanActiveAsync(Guid planId, bool isActive, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task DeletePlanAsync(Guid planId, Guid actorUserId, string? ipAddress, CancellationToken ct = default);

    Task<SubscriptionDto?> GetCurrentSubscriptionAsync(Guid studentId, CancellationToken ct = default);
    Task<PagedResult<SubscriptionDto>> GetStudentSubscriptionHistoryAsync(Guid studentId, PagedQuery query, CancellationToken ct = default);
    Task<PagedResult<SubscriptionDto>> GetAllSubscriptionsAsync(SubscriptionStatus? status, Guid? studentId, PagedQuery query, CancellationToken ct = default);
    Task<SubscriptionCheckoutDto> SubscribeAsync(Guid studentId, SubscribeRequest request, string? idempotencyKey = null, CancellationToken ct = default);
    Task<SubscriptionCheckoutDto> UpgradeAsync(Guid studentId, SubscribeRequest request, string? idempotencyKey = null, CancellationToken ct = default);
    Task<SubscriptionCheckoutDto> RenewAsync(Guid studentId, RenewSubscriptionRequest request, string? idempotencyKey = null, CancellationToken ct = default);
    Task<SubscriptionDto> CancelSubscriptionAsync(Guid studentId, CancellationToken ct = default);
    Task<SubscriptionDto> AdminUpdateSubscriptionStatusAsync(Guid subscriptionId, AdminUpdateSubscriptionStatusRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);

    Task<PagedResult<PaymentDto>> GetStudentPaymentsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default);
    Task<PagedResult<PaymentDto>> GetAllPaymentsAsync(PaymentStatus? status, string? provider, PagedQuery query, CancellationToken ct = default);
    Task<PaymentDetailDto> GetPaymentByIdAsync(Guid paymentId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<PaymentReceiptDto> GetReceiptAsync(Guid paymentId, Guid actorUserId, string actorRole, CancellationToken ct = default);
    Task<PaymentDetailDto> ConfirmSandboxPaymentAsync(Guid paymentId, Guid studentId, SandboxConfirmPaymentRequest request, CancellationToken ct = default);
    Task<PaymentDetailDto> RefundPaymentAsync(Guid paymentId, RefundPaymentRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
}

public sealed class UpsertPlanRequestValidator : AbstractValidator<UpsertPlanRequest>
{
    public UpsertPlanRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Tier).IsInEnum();
        RuleFor(x => x.PriceInEgp).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DailyPracticeAttempts).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DurationDays).GreaterThan(0);
    }
}

public sealed class RefundPaymentRequestValidator : AbstractValidator<RefundPaymentRequest>
{
    public RefundPaymentRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
