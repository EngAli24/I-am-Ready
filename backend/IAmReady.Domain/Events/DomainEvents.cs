namespace IAmReady.Domain.Events;

public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}

public sealed record SubscriptionActivatedEvent(
    Guid SubscriptionId,
    Guid StudentId,
    string PlanName,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    DateTime OccurredAtUtc) : IDomainEvent;

public sealed record PaymentConfirmedEvent(
    Guid PaymentId,
    Guid SubscriptionId,
    Guid StudentId,
    decimal Amount,
    string Currency,
    string ReceiptNumber,
    DateTime OccurredAtUtc) : IDomainEvent;

public sealed record QuizSubmittedEvent(
    Guid AttemptId,
    Guid QuizId,
    Guid StudentId,
    decimal Score,
    DateTime OccurredAtUtc) : IDomainEvent;

public sealed record SubmissionReviewedEvent(
    Guid SubmissionId,
    Guid ReviewId,
    Guid StudentId,
    Guid InstructorId,
    string ExerciseTitle,
    decimal Score,
    string ResultStatus,
    DateTime OccurredAtUtc) : IDomainEvent;

public sealed record MaterialStatusChangedEvent(
    Guid MaterialId,
    Guid UploadedByUserId,
    string MaterialTitle,
    string NewStatus,
    DateTime OccurredAtUtc) : IDomainEvent;
