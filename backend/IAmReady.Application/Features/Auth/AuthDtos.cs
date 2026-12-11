using FluentValidation;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Auth;

public sealed record RegisterStudentRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    string? PhoneNumber,
    string CollegeDetails,
    byte AcademicYear,
    byte Semester,
    IReadOnlyList<Guid>? TrackIds = null);

public sealed record LoginRequest(string Email, string Password);

public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    UserSummaryDto User);

public sealed record UserSummaryDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    string Role,
    UserStatus Status,
    string? CollegeDetails,
    string? PhotoUrl,
    DateTime CreatedAtUtc);

public sealed record StudentAcademicSummaryDto(
    byte AcademicYear,
    byte Semester,
    string CollegeDetails,
    int CurrentStreakDays,
    IReadOnlyList<Guid> TrackIds);

public sealed record ActivePlanSummaryDto(
    Guid SubscriptionId,
    Guid PlanId,
    string PlanName,
    PlanTier Tier,
    decimal PriceInEgp,
    int DailyPracticeAttempts,
    bool IsUnlimitedPractice,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    bool CancelAtPeriodEnd);

public sealed record CurrentUserDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    string Role,
    UserStatus Status,
    string? CollegeDetails,
    string? PhotoUrl,
    StudentAcademicSummaryDto? StudentProfile,
    ActivePlanSummaryDto? ActiveSubscription);

public sealed class RegisterStudentRequestValidator : AbstractValidator<RegisterStudentRequest>
{
    public RegisterStudentRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain a special character.");
        RuleFor(x => x.PhoneNumber).MaximumLength(30).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.CollegeDetails).NotEmpty().MaximumLength(250);
        RuleFor(x => x.AcademicYear).InclusiveBetween((byte)1, (byte)5);
        RuleFor(x => x.Semester).InclusiveBetween((byte)1, (byte)2);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}
