using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Enums;

namespace IAmReady.Domain.Entities.Engagement;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public void MarkAsRead() => IsRead = true;
}

public class AdCampaign
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrackId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? TargetUrl { get; set; }
    public AdCampaignStatus Status { get; set; } = AdCampaignStatus.Draft;
    public DateTime StartDateUtc { get; set; }
    public DateTime EndDateUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Track Track { get; set; } = null!;
    public ICollection<AdEvent> Events { get; set; } = new List<AdEvent>();

    public void ValidateDates()
    {
        if (EndDateUtc <= StartDateUtc)
            throw new DomainValidationException("Campaign EndDateUtc must be after StartDateUtc.");
    }
}

public class AdEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AdCampaignId { get; set; }
    public Guid UserId { get; set; }
    public AdEventType EventType { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public AdCampaign AdCampaign { get; set; } = null!;
}
