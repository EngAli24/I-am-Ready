using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Auth;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Users;

public sealed record UsersFilterQuery : PagedQuery
{
    public string? Role { get; init; }
    public UserStatus? Status { get; init; }
}

public sealed record CreateUserRequest(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    UserRole Role,
    string? PhoneNumber,
    string? CollegeDetails,
    byte? AcademicYear,
    byte? Semester);

public sealed record UpdateProfileRequest(
    string FirstName,
    string LastName,
    string? PhoneNumber,
    string? CollegeDetails,
    byte? AcademicYear,
    byte? Semester);

public sealed record UpdateUserStatusRequest(UserStatus Status);

public sealed record UpdateUserRoleRequest(UserRole Role);

public sealed record RoleDto(Guid Id, string Name, int UserCount);

public sealed record UserDetailDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    string Role,
    UserStatus Status,
    string? CollegeDetails,
    string? PhotoUrl,
    DateTime CreatedAtUtc,
    StudentAcademicSummaryDto? StudentProfile);

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]")
            .Matches("[a-z]")
            .Matches("[0-9]")
            .Matches("[^a-zA-Z0-9]");
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.PhoneNumber).MaximumLength(30).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        When(x => x.Role == UserRole.Student, () =>
        {
            RuleFor(x => x.AcademicYear).NotNull().InclusiveBetween((byte)1, (byte)5);
            RuleFor(x => x.Semester).NotNull().InclusiveBetween((byte)1, (byte)2);
            RuleFor(x => x.CollegeDetails).NotEmpty().MaximumLength(250);
        });
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PhoneNumber).MaximumLength(30).When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.CollegeDetails).MaximumLength(250).When(x => !string.IsNullOrWhiteSpace(x.CollegeDetails));
        RuleFor(x => x.AcademicYear).InclusiveBetween((byte)1, (byte)5).When(x => x.AcademicYear.HasValue);
        RuleFor(x => x.Semester).InclusiveBetween((byte)1, (byte)2).When(x => x.Semester.HasValue);
    }
}
