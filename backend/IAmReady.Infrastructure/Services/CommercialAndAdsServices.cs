using System.Data;
using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Advertisements;
using IAmReady.Application.Features.Commercial;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Enums;
using IAmReady.Domain.Events;
using IAmReady.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Services;

public sealed class SandboxPaymentSimulatorStrategy : IPaymentProviderStrategy
{
    private readonly PaymentOptions _options;

    public SandboxPaymentSimulatorStrategy(IOptions<PaymentOptions> options)
    {
        _options = options.Value;
    }

    public string ProviderKey => "SandboxSimulator";
    public bool IsSandbox => true;

    public Task<PaymentProviderCheckoutResult> InitiateCheckoutAsync(
        Guid paymentId,
        decimal amount,
        string currency,
        CancellationToken ct = default)
    {
        if (!_options.SandboxEnabled)
            throw new ForbiddenException("Sandbox payment simulator is disabled in this environment.");

        var txRef = $"SBX-{DateTime.UtcNow:yyyyMMdd}-{paymentId.ToString("N")[..10].ToUpperInvariant()}";
        var instructions = $"Sandbox payment awaiting explicit confirmation for {amount:F2} {currency}.";
        return Task.FromResult(new PaymentProviderCheckoutResult(txRef, "SandboxSimulator", instructions));
    }

    public Task<bool> VerifyConfirmationAsync(
        string? providerRef,
        PaymentStatus requestedOutcome,
        CancellationToken ct = default)
    {
        if (!_options.SandboxEnabled)
            throw new ForbiddenException("Sandbox payment simulator is disabled in this environment.");

        var valid = requestedOutcome is PaymentStatus.Paid or PaymentStatus.Failed or PaymentStatus.Cancelled;
        return Task.FromResult(valid);
    }

    public Task<PaymentProviderRefundResult> RefundAsync(
        string? providerRef,
        decimal amount,
        string currency,
        string reason,
        CancellationToken ct = default)
    {
        if (!_options.SandboxEnabled)
            throw new ForbiddenException("Sandbox payment simulator is disabled in this environment.");

        var refundRef = $"SBX-RFD-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        return Task.FromResult(new PaymentProviderRefundResult(true, refundRef));
    }
}

public sealed class PaymentProviderFactory : IPaymentProviderFactory
{
    private readonly Dictionary<string, IPaymentProviderStrategy> _strategies;

    public PaymentProviderFactory(IEnumerable<IPaymentProviderStrategy> strategies)
    {
        _strategies = strategies.ToDictionary(s => s.ProviderKey, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<string> SupportedProviders => _strategies.Keys;

    public IPaymentProviderStrategy Resolve(string providerKey)
    {
        var key = string.IsNullOrWhiteSpace(providerKey) ? "SandboxSimulator" : providerKey.Trim();
        if (!_strategies.TryGetValue(key, out var strategy))
            throw new DomainValidationException($"Unsupported payment provider '{providerKey}'.");
        return strategy;
    }
}

public sealed class SubscriptionAccessService : ISubscriptionAccessService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public SubscriptionAccessService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<SubscriptionAccessSnapshot> GetStudentAccessSnapshotAsync(Guid studentId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var activeSub = await _db.Subscriptions.AsNoTracking()
            .Include(s => s.Plan)
            .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active && s.EndDateUtc > now)
            .FirstOrDefaultAsync(ct);

        if (activeSub is null)
        {
            var freePlan = await _db.Plans.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Tier == PlanTier.Free && p.IsActive, ct);
            return new SubscriptionAccessSnapshot(
                false,
                freePlan?.Name ?? "Free",
                PlanTier.Free,
                freePlan?.DailyPracticeAttempts ?? 3,
                freePlan?.IsUnlimitedPractice ?? false,
                null);
        }

        return new SubscriptionAccessSnapshot(
            activeSub.Plan.Tier == PlanTier.Premium,
            activeSub.Plan.Name,
            activeSub.Plan.Tier,
            activeSub.Plan.DailyPracticeAttempts,
            activeSub.Plan.IsUnlimitedPractice,
            activeSub.EndDateUtc);
    }

    public async Task<int> GetRemainingDailyPracticeAttemptsAsync(Guid studentId, CancellationToken ct = default)
    {
        var snapshot = await GetStudentAccessSnapshotAsync(studentId, ct);
        if (snapshot.IsUnlimitedPractice)
            return int.MaxValue;

        var startOfDayUtc = _clock.UtcNow.Date;
        var endOfDayUtc = startOfDayUtc.AddDays(1);
        var usedToday = await _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz)
            .CountAsync(a =>
                a.StudentId == studentId &&
                a.StartTimeUtc >= startOfDayUtc &&
                a.StartTimeUtc < endOfDayUtc &&
                a.Quiz.Kind == QuizKind.Practice, ct);

        return Math.Max(0, snapshot.DailyPracticeAttempts - usedToday);
    }
}

public sealed class CommercialService : ICommercialService
{
    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IPaymentProviderFactory _providerFactory;
    private readonly IDomainEventDispatcher _events;
    private readonly IValidator<UpsertPlanRequest> _planValidator;
    private readonly IValidator<RefundPaymentRequest> _refundValidator;

    public CommercialService(
        AppDbContext db,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IPaymentProviderFactory providerFactory,
        IDomainEventDispatcher events,
        IValidator<UpsertPlanRequest> planValidator,
        IValidator<RefundPaymentRequest> refundValidator)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _providerFactory = providerFactory;
        _events = events;
        _planValidator = planValidator;
        _refundValidator = refundValidator;
    }

    public async Task<IReadOnlyList<PlanDto>> GetPlansAsync(bool includeInactive, CancellationToken ct = default)
    {
        var q = _db.Plans.AsNoTracking();
        if (!includeInactive) q = q.Where(p => p.IsActive);

        return await q.OrderBy(p => p.PriceInEgp)
            .Select(p => new PlanDto(
                p.Id, p.Name, p.Description, p.Tier, p.PriceInEgp,
                p.DailyPracticeAttempts, p.IsUnlimitedPractice, p.DurationDays, p.IsActive, p.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<PlanDto> CreatePlanAsync(UpsertPlanRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _planValidator.ValidateAndThrowAsync(request, ct);
        if (await _db.Plans.AnyAsync(p => p.Name == request.Name.Trim(), ct))
            throw new ConflictException($"Plan '{request.Name}' already exists.");

        var plan = new Plan
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Tier = request.Tier,
            PriceInEgp = request.PriceInEgp,
            DailyPracticeAttempts = request.DailyPracticeAttempts,
            IsUnlimitedPractice = request.IsUnlimitedPractice,
            DurationDays = request.DurationDays,
            IsActive = true,
            CreatedAtUtc = _clock.UtcNow
        };
        plan.Validate();

        _db.Plans.Add(plan);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "PlanCreated", "Plan", plan.Id.ToString(), new { plan.Name, plan.PriceInEgp }, ipAddress, ct);
        return MapPlan(plan);
    }

    public async Task<PlanDto> UpdatePlanAsync(Guid planId, UpsertPlanRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _planValidator.ValidateAndThrowAsync(request, ct);
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
                   ?? throw new NotFoundException("Plan", planId);

        if (await _db.Plans.AnyAsync(p => p.Id != planId && p.Name == request.Name.Trim(), ct))
            throw new ConflictException($"Plan '{request.Name}' already exists.");

        plan.Name = request.Name.Trim();
        plan.Description = request.Description?.Trim();
        plan.Tier = request.Tier;
        plan.PriceInEgp = request.PriceInEgp;
        plan.DailyPracticeAttempts = request.DailyPracticeAttempts;
        plan.IsUnlimitedPractice = request.IsUnlimitedPractice;
        plan.DurationDays = request.DurationDays;
        plan.Validate();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "PlanUpdated", "Plan", plan.Id.ToString(), new { plan.Name, plan.PriceInEgp }, ipAddress, ct);
        return MapPlan(plan);
    }

    public async Task<PlanDto> SetPlanActiveAsync(Guid planId, bool isActive, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
                   ?? throw new NotFoundException("Plan", planId);
        plan.IsActive = isActive;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, isActive ? "PlanActivated" : "PlanDeactivated", "Plan", plan.Id.ToString(), null, ipAddress, ct);
        return MapPlan(plan);
    }

    public async Task DeletePlanAsync(Guid planId, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var plan = await _db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct)
                   ?? throw new NotFoundException("Plan", planId);
        if (await _db.Subscriptions.AnyAsync(s => s.PlanId == planId, ct))
            throw new ConflictException("Cannot delete a plan that has existing subscriptions. Deactivate it instead.");

        _db.Plans.Remove(plan);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "PlanDeleted", "Plan", planId.ToString(), null, ipAddress, ct);
    }

    public async Task<SubscriptionDto?> GetCurrentSubscriptionAsync(Guid studentId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var overdueActives = await _db.Subscriptions
            .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active && s.EndDateUtc <= now)
            .ToListAsync(ct);
        if (overdueActives.Count > 0)
        {
            foreach (var overdue in overdueActives)
                overdue.Expire();
            await _db.SaveChangesAsync(ct);
        }

        var sub = await _db.Subscriptions.AsNoTracking()
            .Include(s => s.Plan)
            .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active && s.EndDateUtc > now)
            .FirstOrDefaultAsync(ct);

        if (sub is null) return null;
        var studentName = await GetUserFullNameAsync(studentId, ct);
        return MapSubscription(sub, studentName);
    }

    public async Task<PagedResult<SubscriptionDto>> GetStudentSubscriptionHistoryAsync(Guid studentId, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.StudentId == studentId);
        var total = await q.CountAsync(ct);
        var studentName = await GetUserFullNameAsync(studentId, ct);
        var items = await q.OrderByDescending(s => s.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SubscriptionDto>(
            items.Select(s => MapSubscription(s, studentName)).ToList(),
            query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<PagedResult<SubscriptionDto>> GetAllSubscriptionsAsync(SubscriptionStatus? status, Guid? studentId, PagedQuery query, CancellationToken ct = default)
    {
        var q = from s in _db.Subscriptions.AsNoTracking().Include(x => x.Plan)
                join u in _db.Users.AsNoTracking() on s.StudentId equals u.Id
                select new { Sub = s, StudentName = u.FirstName + " " + u.LastName };

        if (status.HasValue) q = q.Where(x => x.Sub.Status == status.Value);
        if (studentId.HasValue) q = q.Where(x => x.Sub.StudentId == studentId.Value);

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.Sub.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<SubscriptionDto>(
            rows.Select(x => MapSubscription(x.Sub, x.StudentName)).ToList(),
            query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public Task<SubscriptionCheckoutDto> SubscribeAsync(Guid studentId, SubscribeRequest request, string? idempotencyKey = null, CancellationToken ct = default) =>
        InitiateSubscriptionOrderAsync(studentId, request.PlanId, request.Provider, idempotencyKey, ct);

    public Task<SubscriptionCheckoutDto> UpgradeAsync(Guid studentId, SubscribeRequest request, string? idempotencyKey = null, CancellationToken ct = default) =>
        InitiateSubscriptionOrderAsync(studentId, request.PlanId, request.Provider, idempotencyKey, ct);

    public async Task<SubscriptionCheckoutDto> RenewAsync(Guid studentId, RenewSubscriptionRequest request, string? idempotencyKey = null, CancellationToken ct = default)
    {
        var current = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("No subscription found to renew.");

        return await InitiateSubscriptionOrderAsync(studentId, current.PlanId, request.Provider, idempotencyKey, ct);
    }

    private async Task<SubscriptionCheckoutDto> InitiateSubscriptionOrderAsync(
        Guid studentId, Guid planId, string providerKey, string? idempotencyKey, CancellationToken ct)
    {
        var plan = await _db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId && p.IsActive, ct)
                   ?? throw new NotFoundException("Active Plan", planId);

        var strategy = _providerFactory.Resolve(providerKey);
        var cleanIdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (cleanIdempotencyKey is { Length: > 128 })
            throw new DomainValidationException("Idempotency-Key header cannot exceed 128 characters.");

        Subscription? resultSub = null;
        Payment? resultPayment = null;
        PaymentProviderCheckoutResult? checkout = null;

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireSqlLockAsync($"payment-order:{studentId:N}", token);

            if (cleanIdempotencyKey is not null)
            {
                var replay = await _db.Payments
                    .Include(p => p.Subscription).ThenInclude(s => s.Plan)
                    .FirstOrDefaultAsync(p => p.IdempotencyKey == cleanIdempotencyKey, token);

                if (replay is not null)
                {
                    if (replay.Subscription.StudentId != studentId || replay.Subscription.PlanId != planId)
                        throw new ConflictException("Idempotency-Key was already used for a different order.");

                    resultSub = replay.Subscription;
                    resultPayment = replay;
                    checkout = new PaymentProviderCheckoutResult(
                        replay.ProviderTransactionRef ?? string.Empty,
                        replay.Provider,
                        $"Existing checkout order for {replay.Amount:F2} {replay.Currency}.");
                    return;
                }
            }

            if (plan.PriceInEgp > 0m)
            {
                var existingPending = await _db.Payments
                    .Include(p => p.Subscription).ThenInclude(s => s.Plan)
                    .Where(p => p.Subscription.StudentId == studentId &&
                                p.Subscription.Status == SubscriptionStatus.PendingPayment &&
                                p.Status == PaymentStatus.Pending)
                    .OrderByDescending(p => p.CreatedAtUtc)
                    .ToListAsync(token);

                var matchingPending = existingPending.FirstOrDefault(p =>
                    p.Subscription.PlanId == planId &&
                    string.Equals(p.Provider, strategy.ProviderKey, StringComparison.OrdinalIgnoreCase));

                if (matchingPending is not null)
                {
                    if (cleanIdempotencyKey is not null && string.IsNullOrWhiteSpace(matchingPending.IdempotencyKey))
                        matchingPending.IdempotencyKey = cleanIdempotencyKey;

                    resultSub = matchingPending.Subscription;
                    resultPayment = matchingPending;
                    checkout = new PaymentProviderCheckoutResult(
                        matchingPending.ProviderTransactionRef ?? string.Empty,
                        matchingPending.Provider,
                        $"Pending payment awaiting confirmation for {matchingPending.Amount:F2} {matchingPending.Currency}.");
                    return;
                }

                // Cancel any orphaned pending orders for other plans/providers before opening a new one
                var nowCleanup = _clock.UtcNow;
                foreach (var stale in existingPending)
                {
                    stale.MarkCancelled();
                    if (stale.Subscription.Status == SubscriptionStatus.PendingPayment)
                        stale.Subscription.Cancel(nowCleanup, false);
                }
            }

            var paymentId = Guid.NewGuid();
            checkout = await strategy.InitiateCheckoutAsync(paymentId, plan.PriceInEgp, "EGP", token);

            var now = _clock.UtcNow;
            var sub = new Subscription
            {
                Id = Guid.NewGuid(),
                StudentId = studentId,
                PlanId = plan.Id,
                StartDateUtc = now,
                EndDateUtc = now.AddDays(plan.DurationDays),
                Status = SubscriptionStatus.PendingPayment,
                CreatedAtUtc = now
            };
            sub.ValidateDates();

            var payment = new Payment
            {
                Id = paymentId,
                SubscriptionId = sub.Id,
                Provider = strategy.ProviderKey,
                ProviderTransactionRef = checkout.ProviderTransactionRef,
                IdempotencyKey = cleanIdempotencyKey,
                Amount = plan.PriceInEgp,
                Currency = "EGP",
                Status = PaymentStatus.Pending,
                CreatedAtUtc = now
            };

            if (plan.PriceInEgp == 0m)
            {
                var existingActives = await _db.Subscriptions
                    .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active)
                    .ToListAsync(token);
                if (existingActives.Count > 0)
                {
                    foreach (var old in existingActives) old.Cancel(now, false);
                    await _db.SaveChangesAsync(token);
                }

                var receipt = $"RCP-{now:yyyyMMdd}-{payment.Id.ToString("N")[..8].ToUpperInvariant()}";
                payment.MarkPaid(checkout.ProviderTransactionRef, receipt, now);
                sub.AdminReactivate();
            }

            _db.Subscriptions.Add(sub);
            _db.Payments.Add(payment);

            sub.Plan = plan;
            resultSub = sub;
            resultPayment = payment;
        }, ct);

        var studentName = await GetUserFullNameAsync(studentId, ct);
        return new SubscriptionCheckoutDto(
            MapSubscription(resultSub!, studentName),
            new PaymentDetailDto(resultPayment!.Id, resultSub!.Id, studentId, studentName, plan.Name, resultPayment.Provider,
                resultPayment.ProviderTransactionRef, resultPayment.Amount, resultPayment.Currency, resultPayment.Status,
                resultPayment.ReceiptNumber, resultPayment.PaidDateUtc, resultPayment.CreatedAtUtc),
            new CheckoutActionDto(checkout!.Mode, strategy.ProviderKey, checkout.Instructions,
                plan.PriceInEgp > 0m && resultPayment.Status == PaymentStatus.Pending));
    }

    public async Task<SubscriptionDto> CancelSubscriptionAsync(Guid studentId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var sub = await _db.Subscriptions
            .Include(s => s.Plan)
            .Where(s => s.StudentId == studentId && s.Status == SubscriptionStatus.Active)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("No active subscription found.");

        if (sub.EndDateUtc <= now)
        {
            sub.Expire();
            await _db.SaveChangesAsync(ct);
            throw new ConflictException("Current subscription has already expired.");
        }

        var cancelAtPeriodEnd = sub.Plan.Tier == PlanTier.Premium;
        sub.Cancel(now, cancelAtPeriodEnd);
        await _db.SaveChangesAsync(ct);

        var studentName = await GetUserFullNameAsync(studentId, ct);
        return MapSubscription(sub, studentName);
    }

    public async Task<SubscriptionDto> AdminUpdateSubscriptionStatusAsync(
        Guid subscriptionId, AdminUpdateSubscriptionStatusRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var sub = await _db.Subscriptions.Include(s => s.Plan).FirstOrDefaultAsync(s => s.Id == subscriptionId, ct)
                  ?? throw new NotFoundException("Subscription", subscriptionId);

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            if (request.Status == SubscriptionStatus.Active)
            {
                var otherActives = await _db.Subscriptions
                    .Where(s => s.StudentId == sub.StudentId && s.Id != sub.Id && s.Status == SubscriptionStatus.Active)
                    .ToListAsync(token);
                if (otherActives.Count > 0)
                {
                    foreach (var old in otherActives) old.Cancel(now, false);
                    await _db.SaveChangesAsync(token);
                }
                sub.AdminReactivate();
            }
            else if (request.Status == SubscriptionStatus.Cancelled)
            {
                sub.Cancel(now, false);
            }
            else if (request.Status == SubscriptionStatus.Expired)
            {
                sub.Expire();
            }

            if (request.EndDateUtc.HasValue)
            {
                sub.EndDateUtc = request.EndDateUtc.Value;
                sub.ValidateDates();
            }
        }, ct);

        await _audit.LogAsync(actorUserId, "SubscriptionStatusOverridden", "Subscription", sub.Id.ToString(),
            new { Status = sub.Status.ToString(), sub.EndDateUtc }, ipAddress, ct);
        var studentName = await GetUserFullNameAsync(sub.StudentId, ct);
        return MapSubscription(sub, studentName);
    }

    public async Task<PagedResult<PaymentDto>> GetStudentPaymentsAsync(Guid studentId, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Payments.AsNoTracking()
            .Include(p => p.Subscription).ThenInclude(s => s.Plan)
            .Where(p => p.Subscription.StudentId == studentId);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(p => p.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new PaymentDto(
                p.Id, p.SubscriptionId, p.Subscription.StudentId, p.Subscription.Plan.Name,
                p.Provider, p.ProviderTransactionRef, p.Amount, p.Currency, p.Status,
                p.ReceiptNumber, p.PaidDateUtc, p.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<PaymentDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<PagedResult<PaymentDto>> GetAllPaymentsAsync(PaymentStatus? status, string? provider, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Payments.AsNoTracking().Include(p => p.Subscription).ThenInclude(s => s.Plan).AsQueryable();
        if (status.HasValue) q = q.Where(p => p.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(provider)) q = q.Where(p => p.Provider == provider.Trim());

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(p => p.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new PaymentDto(
                p.Id, p.SubscriptionId, p.Subscription.StudentId, p.Subscription.Plan.Name,
                p.Provider, p.ProviderTransactionRef, p.Amount, p.Currency, p.Status,
                p.ReceiptNumber, p.PaidDateUtc, p.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<PaymentDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<PaymentDetailDto> GetPaymentByIdAsync(Guid paymentId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var p = await _db.Payments.AsNoTracking()
            .Include(x => x.Subscription).ThenInclude(s => s.Plan)
            .FirstOrDefaultAsync(x => x.Id == paymentId, ct)
            ?? throw new NotFoundException("Payment", paymentId);

        if (actorRole != UserRole.Admin.ToString() && p.Subscription.StudentId != actorUserId)
            throw new ForbiddenException("You cannot access another student's payment.");

        var studentName = await GetUserFullNameAsync(p.Subscription.StudentId, ct);
        return new PaymentDetailDto(
            p.Id, p.SubscriptionId, p.Subscription.StudentId, studentName, p.Subscription.Plan.Name,
            p.Provider, p.ProviderTransactionRef, p.Amount, p.Currency, p.Status,
            p.ReceiptNumber, p.PaidDateUtc, p.CreatedAtUtc);
    }

    public async Task<PaymentReceiptDto> GetReceiptAsync(Guid paymentId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var p = await _db.Payments.AsNoTracking()
            .Include(x => x.Subscription).ThenInclude(s => s.Plan)
            .FirstOrDefaultAsync(x => x.Id == paymentId, ct)
            ?? throw new NotFoundException("Payment", paymentId);

        if (actorRole != UserRole.Admin.ToString() && p.Subscription.StudentId != actorUserId)
            throw new ForbiddenException("You cannot access another student's receipt.");

        if (p.Status != PaymentStatus.Paid || string.IsNullOrWhiteSpace(p.ReceiptNumber) || !p.PaidDateUtc.HasValue)
            throw new ConflictException("Receipt is only available for Paid payments.");

        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == p.Subscription.StudentId, ct);
        return new PaymentReceiptDto(
            p.ReceiptNumber, p.Id, p.SubscriptionId,
            $"{user.FirstName} {user.LastName}", user.Email ?? string.Empty,
            p.Subscription.Plan.Name, p.Amount, p.Currency, p.Provider, p.ProviderTransactionRef, p.PaidDateUtc.Value);
    }

    public async Task<PaymentDetailDto> ConfirmSandboxPaymentAsync(
        Guid paymentId, Guid studentId, SandboxConfirmPaymentRequest request, CancellationToken ct = default)
    {
        var paymentSnapshot = await _db.Payments.AsNoTracking()
            .Include(p => p.Subscription).ThenInclude(s => s.Plan)
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct)
            ?? throw new NotFoundException("Payment", paymentId);

        if (paymentSnapshot.Subscription.StudentId != studentId)
            throw new ForbiddenException("You can only confirm your own payment.");

        var strategy = _providerFactory.Resolve(paymentSnapshot.Provider);
        if (!strategy.IsSandbox)
            throw new ForbiddenException("Sandbox confirmation is only permitted for SandboxSimulator payments.");

        // Verify outside SQL Server transaction to keep transaction locks short.
        var verified = await strategy.VerifyConfirmationAsync(paymentSnapshot.ProviderTransactionRef, request.Outcome, ct);
        if (!verified)
            throw new DomainValidationException("Invalid sandbox confirmation outcome. Use Paid, Failed, or Cancelled.");

        var domainEvents = await SettlePaymentOutcomeAsync(
            paymentId,
            paymentSnapshot.ProviderTransactionRef,
            request.Outcome,
            allowIdempotentReplay: false,
            ct);

        await _events.DispatchAsync(domainEvents, ct);
        return await GetPaymentByIdAsync(paymentId, studentId, UserRole.Student.ToString(), ct);
    }

    private async Task<List<IDomainEvent>> SettlePaymentOutcomeAsync(
        Guid paymentId,
        string? providerTransactionRef,
        PaymentStatus outcome,
        bool allowIdempotentReplay,
        CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var domainEvents = new List<IDomainEvent>();

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireSqlLockAsync($"payment-settle:{paymentId:N}", token);

            var payment = await _db.Payments
                .Include(p => p.Subscription).ThenInclude(s => s.Plan)
                .FirstOrDefaultAsync(p => p.Id == paymentId, token)
                ?? throw new NotFoundException("Payment", paymentId);

            if (payment.Status == outcome && allowIdempotentReplay)
                return;

            if (outcome == PaymentStatus.Refunded)
            {
                if (payment.Status != PaymentStatus.Paid)
                    throw new ConflictException($"Cannot mark payment refunded from status {payment.Status}.");

                payment.MarkRefunded();
                if (payment.Subscription.Status == SubscriptionStatus.Active)
                    payment.Subscription.Cancel(now, false);
                return;
            }

            if (payment.Status != PaymentStatus.Pending)
                throw new ConflictException($"Cannot settle payment from status {payment.Status}.");

            var studentId = payment.Subscription.StudentId;
            if (outcome == PaymentStatus.Paid)
            {
                var activeOthers = await _db.Subscriptions
                    .Where(s => s.StudentId == studentId && s.Id != payment.SubscriptionId && s.Status == SubscriptionStatus.Active)
                    .ToListAsync(token);
                var carryOverEnd = activeOthers
                    .Where(old => old.PlanId == payment.Subscription.PlanId && old.EndDateUtc > now)
                    .Select(old => (DateTime?)old.EndDateUtc)
                    .Max();
                if (activeOthers.Count > 0)
                {
                    foreach (var old in activeOthers) old.Cancel(now, false);
                    await _db.SaveChangesAsync(token);
                }

                var txRef = !string.IsNullOrWhiteSpace(providerTransactionRef)
                    ? providerTransactionRef.Trim()
                    : (payment.ProviderTransactionRef ?? $"TX-{now:yyyyMMdd}-{payment.Id.ToString("N")[..8].ToUpperInvariant()}");
                var receipt = $"RCP-{now:yyyyMMdd}-{payment.Id.ToString("N")[..8].ToUpperInvariant()}";
                payment.MarkPaid(txRef, receipt, now);

                var periodAnchor = carryOverEnd ?? now;
                payment.Subscription.StartDateUtc = now;
                payment.Subscription.EndDateUtc = periodAnchor.AddDays(payment.Subscription.Plan.DurationDays);
                payment.Subscription.Activate();

                _db.Notifications.Add(new Notification
                {
                    UserId = studentId,
                    Type = "Payment",
                    Title = $"Payment confirmed ({receipt})",
                    Body = $"Your {payment.Subscription.Plan.Name} plan is active until {payment.Subscription.EndDateUtc:yyyy-MM-dd}.",
                    CreatedAtUtc = now
                });

                domainEvents.Add(new PaymentConfirmedEvent(payment.Id, payment.SubscriptionId, studentId, payment.Amount, payment.Currency, receipt, now));
                domainEvents.Add(new SubscriptionActivatedEvent(payment.SubscriptionId, studentId, payment.Subscription.Plan.Name, payment.Subscription.StartDateUtc, payment.Subscription.EndDateUtc, now));
            }
            else if (outcome == PaymentStatus.Failed)
            {
                payment.MarkFailed();
                if (payment.Subscription.Status == SubscriptionStatus.PendingPayment)
                    payment.Subscription.Cancel(now, false);
            }
            else if (outcome == PaymentStatus.Cancelled)
            {
                payment.MarkCancelled();
                if (payment.Subscription.Status == SubscriptionStatus.PendingPayment)
                    payment.Subscription.Cancel(now, false);
            }
        }, ct);

        return domainEvents;
    }

    public async Task<PaymentDetailDto> RefundPaymentAsync(
        Guid paymentId, RefundPaymentRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _refundValidator.ValidateAndThrowAsync(request, ct);

        var paymentSnapshot = await _db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct)
            ?? throw new NotFoundException("Payment", paymentId);

        if (paymentSnapshot.Status != PaymentStatus.Paid)
            throw new ConflictException($"Only Paid payments can be refunded; current status is {paymentSnapshot.Status}.");

        var strategy = _providerFactory.Resolve(paymentSnapshot.Provider);
        var providerRefund = await strategy.RefundAsync(
            paymentSnapshot.ProviderTransactionRef,
            paymentSnapshot.Amount,
            paymentSnapshot.Currency,
            request.Reason,
            ct);

        if (!providerRefund.Succeeded)
            throw new ConflictException(providerRefund.FailureReason ?? "Payment provider did not confirm the refund.");

        var now = _clock.UtcNow;
        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireSqlLockAsync($"payment-settle:{paymentId:N}", token);

            var payment = await _db.Payments.Include(p => p.Subscription)
                .FirstOrDefaultAsync(p => p.Id == paymentId, token)
                ?? throw new NotFoundException("Payment", paymentId);

            payment.MarkRefunded();
            if (payment.Subscription.Status == SubscriptionStatus.Active)
                payment.Subscription.Cancel(now, false);

            _db.Notifications.Add(new Notification
            {
                UserId = payment.Subscription.StudentId,
                Type = "Payment",
                Title = "Payment refunded",
                Body = $"Your payment {payment.ReceiptNumber ?? payment.Id.ToString()} was refunded. Reason: {request.Reason}",
                CreatedAtUtc = now
            });
        }, ct);

        await _audit.LogAsync(
            actorUserId,
            "PaymentRefunded",
            "Payment",
            paymentId.ToString(),
            new { request.Reason, providerRefund.ProviderRefundRef },
            ipAddress,
            ct);
        return await GetPaymentByIdAsync(paymentId, actorUserId, UserRole.Admin.ToString(), ct);
    }

    private async Task AcquireSqlLockAsync(string lockResource, CancellationToken ct)
    {
        if (!_db.Database.IsSqlServer())
            return;

        var resultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @Result = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
            [new SqlParameter("@p0", lockResource), resultParam],
            ct);

        var lockCode = resultParam.Value is int i ? i : -999;
        if (lockCode < 0)
            throw new ConflictException("Could not acquire payment transaction lock due to concurrent requests. Please retry.");
    }

    private async Task<string> GetUserFullNameAsync(Guid userId, CancellationToken ct)
    {
        var u = await _db.Users.AsNoTracking().Where(x => x.Id == userId)
            .Select(x => new { x.FirstName, x.LastName }).FirstOrDefaultAsync(ct);
        return u is null ? "Unknown" : $"{u.FirstName} {u.LastName}";
    }

    private static PlanDto MapPlan(Plan p) => new(
        p.Id, p.Name, p.Description, p.Tier, p.PriceInEgp,
        p.DailyPracticeAttempts, p.IsUnlimitedPractice, p.DurationDays, p.IsActive, p.CreatedAtUtc);

    private static SubscriptionDto MapSubscription(Subscription s, string studentName) => new(
        s.Id, s.StudentId, studentName, s.PlanId, s.Plan.Name, s.Plan.Tier, s.Plan.PriceInEgp,
        s.Plan.DailyPracticeAttempts, s.Plan.IsUnlimitedPractice,
        s.StartDateUtc, s.EndDateUtc, s.Status, s.CancelAtPeriodEnd, s.CancelledAtUtc, s.CreatedAtUtc);
}

public sealed class AdvertisementService : IAdvertisementService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IValidator<UpsertAdCampaignRequest> _validator;

    public AdvertisementService(
        AppDbContext db,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IValidator<UpsertAdCampaignRequest> validator)
    {
        _db = db;
        _clock = clock;
        _audit = audit;
        _validator = validator;
    }

    public async Task<PagedResult<AdCampaignDto>> GetCampaignsAsync(
        Guid? trackId, AdCampaignStatus? status, bool studentActiveOnly, PagedQuery query, Guid? studentId = null, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var q = _db.AdCampaigns.AsNoTracking().Include(c => c.Track).AsQueryable();

        if (trackId.HasValue)
        {
            q = q.Where(c => c.TrackId == trackId.Value);
        }
        else if (studentId.HasValue)
        {
            var studentTrackIds = _db.StudentTracks
                .Where(st => st.StudentId == studentId.Value)
                .Select(st => st.TrackId);
            q = q.Where(c => studentTrackIds.Contains(c.TrackId));
        }

        if (studentActiveOnly)
            q = q.Where(c => c.Status == AdCampaignStatus.Active && c.StartDateUtc <= now && c.EndDateUtc >= now);
        else if (status.HasValue)
            q = q.Where(c => c.Status == status.Value);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(c => c.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(c => new AdCampaignDto(
                c.Id, c.TrackId, c.Track.Name, c.Title, c.Description, c.TargetUrl,
                c.Status, c.StartDateUtc, c.EndDateUtc,
                _db.AdEvents.Count(e => e.AdCampaignId == c.Id && e.EventType == AdEventType.Impression),
                _db.AdEvents.Count(e => e.AdCampaignId == c.Id && e.EventType == AdEventType.Click),
                c.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<AdCampaignDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<AdCampaignDto> CreateCampaignAsync(UpsertAdCampaignRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var track = await _db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TrackId, ct)
                    ?? throw new NotFoundException("Track", request.TrackId);

        var campaign = new AdCampaign
        {
            TrackId = track.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            TargetUrl = string.IsNullOrWhiteSpace(request.TargetUrl) ? null : request.TargetUrl.Trim(),
            Status = request.Status,
            StartDateUtc = request.StartDateUtc,
            EndDateUtc = request.EndDateUtc,
            CreatedAtUtc = _clock.UtcNow
        };
        campaign.ValidateDates();

        _db.AdCampaigns.Add(campaign);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "AdCampaignCreated", "AdCampaign", campaign.Id.ToString(), new { campaign.Title }, ipAddress, ct);

        return new AdCampaignDto(campaign.Id, campaign.TrackId, track.Name, campaign.Title, campaign.Description,
            campaign.TargetUrl, campaign.Status, campaign.StartDateUtc, campaign.EndDateUtc, 0, 0, campaign.CreatedAtUtc);
    }

    public async Task<AdCampaignDto> UpdateCampaignAsync(Guid id, UpsertAdCampaignRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        await _validator.ValidateAndThrowAsync(request, ct);
        var campaign = await _db.AdCampaigns.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw new NotFoundException("AdCampaign", id);
        var track = await _db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TrackId, ct)
                    ?? throw new NotFoundException("Track", request.TrackId);

        campaign.TrackId = track.Id;
        campaign.Title = request.Title.Trim();
        campaign.Description = request.Description.Trim();
        campaign.TargetUrl = string.IsNullOrWhiteSpace(request.TargetUrl) ? null : request.TargetUrl.Trim();
        campaign.Status = request.Status;
        campaign.StartDateUtc = request.StartDateUtc;
        campaign.EndDateUtc = request.EndDateUtc;
        campaign.ValidateDates();

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "AdCampaignUpdated", "AdCampaign", campaign.Id.ToString(), null, ipAddress, ct);

        var impressions = await _db.AdEvents.CountAsync(e => e.AdCampaignId == id && e.EventType == AdEventType.Impression, ct);
        var clicks = await _db.AdEvents.CountAsync(e => e.AdCampaignId == id && e.EventType == AdEventType.Click, ct);
        return new AdCampaignDto(campaign.Id, campaign.TrackId, track.Name, campaign.Title, campaign.Description,
            campaign.TargetUrl, campaign.Status, campaign.StartDateUtc, campaign.EndDateUtc, impressions, clicks, campaign.CreatedAtUtc);
    }

    public async Task DeleteCampaignAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var campaign = await _db.AdCampaigns.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw new NotFoundException("AdCampaign", id);
        _db.AdCampaigns.Remove(campaign);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "AdCampaignDeleted", "AdCampaign", id.ToString(), null, ipAddress, ct);
    }

    public async Task RecordEventAsync(Guid userId, RecordAdEventRequest request, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var campaign = await _db.AdCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.AdCampaignId, ct)
                       ?? throw new NotFoundException("AdCampaign", request.AdCampaignId);

        if (campaign.Status != AdCampaignStatus.Active || campaign.StartDateUtc > now || campaign.EndDateUtc < now)
            throw new ConflictException("Advertisement campaign is not currently active.");

        _db.AdEvents.Add(new AdEvent
        {
            AdCampaignId = request.AdCampaignId,
            UserId = userId,
            EventType = request.EventType,
            OccurredAtUtc = now
        });
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<AdEventDto>> GetCampaignEventsAsync(Guid campaignId, PagedQuery query, CancellationToken ct = default)
    {
        if (!await _db.AdCampaigns.AnyAsync(c => c.Id == campaignId, ct))
            throw new NotFoundException("AdCampaign", campaignId);

        var q = from e in _db.AdEvents.AsNoTracking()
                join u in _db.Users.AsNoTracking() on e.UserId equals u.Id
                where e.AdCampaignId == campaignId
                select new AdEventDto(e.Id, e.AdCampaignId, e.UserId, u.Email ?? string.Empty, e.EventType, e.OccurredAtUtc);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(e => e.OccurredAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AdEventDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }
}
