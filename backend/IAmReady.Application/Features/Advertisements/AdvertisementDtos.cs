using FluentValidation;
using IAmReady.Application.Common.Models;
using IAmReady.Domain.Enums;

namespace IAmReady.Application.Features.Advertisements;

public sealed record AdCampaignDto(
    Guid Id,
    Guid TrackId,
    string TrackName,
    string Title,
    string Description,
    string? TargetUrl,
    AdCampaignStatus Status,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    int ImpressionCount,
    int ClickCount,
    DateTime CreatedAtUtc);

public sealed record UpsertAdCampaignRequest(
    Guid TrackId,
    string Title,
    string Description,
    string? TargetUrl,
    AdCampaignStatus Status,
    DateTime StartDateUtc,
    DateTime EndDateUtc);

public sealed record RecordAdEventRequest(Guid AdCampaignId, AdEventType EventType);

public sealed record AdEventDto(
    Guid Id,
    Guid AdCampaignId,
    Guid UserId,
    string UserEmail,
    AdEventType EventType,
    DateTime OccurredAtUtc);

public interface IAdvertisementService
{
    Task<PagedResult<AdCampaignDto>> GetCampaignsAsync(Guid? trackId, AdCampaignStatus? status, bool studentActiveOnly, PagedQuery query, Guid? studentId = null, CancellationToken ct = default);
    Task<AdCampaignDto> CreateCampaignAsync(UpsertAdCampaignRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<AdCampaignDto> UpdateCampaignAsync(Guid id, UpsertAdCampaignRequest request, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task DeleteCampaignAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default);
    Task RecordEventAsync(Guid userId, RecordAdEventRequest request, CancellationToken ct = default);
    Task<PagedResult<AdEventDto>> GetCampaignEventsAsync(Guid campaignId, PagedQuery query, CancellationToken ct = default);
}

public sealed class UpsertAdCampaignRequestValidator : AbstractValidator<UpsertAdCampaignRequest>
{
    public UpsertAdCampaignRequestValidator()
    {
        RuleFor(x => x.TrackId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.TargetUrl)
            .MaximumLength(500)
            .Must(url => string.IsNullOrWhiteSpace(url) ||
                         (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) &&
                          (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            .WithMessage("Target URL must be a valid HTTP or HTTPS URL.");
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.EndDateUtc).GreaterThan(x => x.StartDateUtc);
    }
}
