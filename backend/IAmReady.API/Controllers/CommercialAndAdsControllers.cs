using System.Security.Claims;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Advertisements;
using IAmReady.Application.Features.Commercial;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/plans")]
[Authorize]
public sealed class PlansController : ControllerBase
{
    private readonly ICommercialService _commercial;

    public PlansController(ICommercialService commercial) => _commercial = commercial;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken ct = default)
    {
        var isAdmin = User.IsInRole("Admin");
        return Ok(await _commercial.GetPlansAsync(includeInactive && isAdmin, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertPlanRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var plan = await _commercial.CreatePlanAsync(request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Created($"/api/plans/{plan.Id}", plan);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertPlanRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.UpdatePlanAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpPatch("{id:guid}/activate")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.SetPlanActiveAsync(id, true, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpPatch("{id:guid}/deactivate")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.SetPlanActiveAsync(id, false, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await _commercial.DeletePlanAsync(id, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/subscriptions")]
[Authorize]
public sealed class SubscriptionsController : ControllerBase
{
    private readonly ICommercialService _commercial;

    public SubscriptionsController(ICommercialService commercial) => _commercial = commercial;

    [HttpGet("current")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Current(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.GetCurrentSubscriptionAsync(studentId, ct));
    }

    [HttpGet("my-history")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MyHistory([FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.GetStudentSubscriptionHistoryAsync(studentId, query, ct));
    }

    [HttpGet]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> GetAll([FromQuery] SubscriptionStatus? status, [FromQuery] Guid? studentId, [FromQuery] PagedQuery query, CancellationToken ct) =>
        Ok(await _commercial.GetAllSubscriptionsAsync(status, studentId, query, ct));

    [HttpPost("subscribe")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Subscribe([FromBody] SubscribeRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var result = await _commercial.SubscribeAsync(studentId, request, idempotencyKey, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("upgrade")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Upgrade([FromBody] SubscribeRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var result = await _commercial.UpgradeAsync(studentId, request, idempotencyKey, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("renew")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Renew([FromBody] RenewSubscriptionRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();
        var result = await _commercial.RenewAsync(studentId, request, idempotencyKey, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("cancel")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Cancel(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.CancelSubscriptionAsync(studentId, ct));
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> AdminUpdateStatus(Guid id, [FromBody] AdminUpdateSubscriptionStatusRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.AdminUpdateSubscriptionStatusAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }
}

[ApiController]
[Route("api/payments")]
[Authorize]
public sealed class PaymentsController : ControllerBase
{
    private readonly ICommercialService _commercial;

    public PaymentsController(ICommercialService commercial) => _commercial = commercial;

    [HttpGet("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MyPayments([FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.GetStudentPaymentsAsync(studentId, query, ct));
    }

    [HttpGet]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> GetAll([FromQuery] PaymentStatus? status, [FromQuery] string? provider, [FromQuery] PagedQuery query, CancellationToken ct) =>
        Ok(await _commercial.GetAllPaymentsAsync(status, provider, query, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _commercial.GetPaymentByIdAsync(id, actorId, role, ct));
    }

    [HttpGet("{id:guid}/receipt")]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _commercial.GetReceiptAsync(id, actorId, role, ct));
    }

    [HttpPost("{id:guid}/sandbox-confirm")]
    [Authorize(Policy = "RequireStudent")]
    [EnableRateLimiting("sensitive")]
    public async Task<IActionResult> SandboxConfirm(Guid id, [FromBody] SandboxConfirmPaymentRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.ConfirmSandboxPaymentAsync(id, studentId, request, ct));
    }

    [HttpPost("{id:guid}/refund")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Refund(Guid id, [FromBody] RefundPaymentRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _commercial.RefundPaymentAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }
}

[ApiController]
[Route("api/advertisements")]
[Authorize]
public sealed class AdvertisementsController : ControllerBase
{
    private readonly IAdvertisementService _ads;

    public AdvertisementsController(IAdvertisementService ads) => _ads = ads;

    [HttpGet("campaigns")]
    public async Task<IActionResult> GetCampaigns([FromQuery] Guid? trackId, [FromQuery] AdCampaignStatus? status, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentOnly = !User.IsInRole("Admin");
        Guid? studentId = User.IsInRole("Student")
            ? Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!)
            : null;
        return Ok(await _ads.GetCampaignsAsync(trackId, status, studentOnly, query, studentId, ct));
    }

    [HttpPost("campaigns")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertAdCampaignRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var created = await _ads.CreateCampaignAsync(request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Created($"/api/advertisements/campaigns/{created.Id}", created);
    }

    [HttpPut("campaigns/{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertAdCampaignRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _ads.UpdateCampaignAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("campaigns/{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await _ads.DeleteCampaignAsync(id, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpPost("events")]
    public async Task<IActionResult> RecordEvent([FromBody] RecordAdEventRequest request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await _ads.RecordEventAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created);
    }

    [HttpGet("campaigns/{id:guid}/events")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> GetEvents(Guid id, [FromQuery] PagedQuery query, CancellationToken ct) =>
        Ok(await _ads.GetCampaignEventsAsync(id, query, ct));
}
