using System.Security.Claims;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Practical;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/exercises")]
[Authorize]
public sealed class ExercisesController : ControllerBase
{
    private readonly IPracticalAndReportingService _service;

    public ExercisesController(IPracticalAndReportingService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] Guid? courseId, [FromQuery] string? search, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetExercisesAsync(courseId, search, query, actorId, role, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetExerciseByIdAsync(id, actorId, role, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertExerciseRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _service.CreateExerciseAsync(request, actorId, role, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertExerciseRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.UpdateExerciseAsync(id, request, actorId, role, ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _service.DeleteExerciseAsync(id, actorId, role, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/submissions")]
[Authorize]
public sealed class SubmissionsController : ControllerBase
{
    private readonly IPracticalAndReportingService _service;

    public SubmissionsController(IPracticalAndReportingService service) => _service = service;

    [HttpPost]
    [Authorize(Policy = "RequireStudent")]
    [EnableRateLimiting("sensitive")]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Create([FromForm] CreateSubmissionFormRequest form, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        Stream? stream = null;
        try
        {
            if (form.File is { Length: > 0 })
                stream = form.File.OpenReadStream();

            var created = await _service.CreateSubmissionAsync(
                studentId, form.ExerciseId, form.Language, form.SourceCode, stream, form.File?.FileName, form.Notes, ct, form.File?.ContentType);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        finally
        {
            if (stream is not null) await stream.DisposeAsync();
        }
    }

    [HttpGet("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MySubmissions(
        [FromQuery] Guid? courseId, [FromQuery] Guid? exerciseId, [FromQuery] SubmissionStatus? status, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _service.GetMySubmissionsAsync(studentId, courseId, exerciseId, status, query, ct));
    }

    [HttpGet]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> GetQueue(
        [FromQuery] Guid? courseId, [FromQuery] SubmissionStatus? status, [FromQuery] Guid? studentId, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetSubmissionsForReviewAsync(actorId, role, courseId, status, studentId, query, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetSubmissionByIdAsync(id, actorId, role, ct));
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> DownloadFile(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var (stream, contentType, fileName) = await _service.GetSubmissionFileAsync(id, actorId, role, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, contentType, fileName);
    }

    [HttpPatch("{id:guid}/start-review")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> StartReview(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.StartSubmissionReviewAsync(id, actorId, role, ct));
    }
}

public sealed class CreateSubmissionFormRequest
{
    public Guid ExerciseId { get; set; }
    public string Language { get; set; } = string.Empty;
    public string? SourceCode { get; set; }
    public string? Notes { get; set; }
    public IFormFile? File { get; set; }
}

[ApiController]
[Route("api/reviews")]
[Authorize]
public sealed class ReviewsController : ControllerBase
{
    private readonly IPracticalAndReportingService _service;

    public ReviewsController(IPracticalAndReportingService service) => _service = service;

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _service.CreateReviewAsync(request, actorId, role, ct);
        return Created($"/api/reviews/submission/{created.SubmissionId}", created);
    }

    [HttpGet("submission/{submissionId:guid}")]
    public async Task<IActionResult> GetForSubmission(Guid submissionId, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetReviewsForSubmissionAsync(submissionId, actorId, role, ct));
    }
}

[ApiController]
[Route("api/dashboards")]
[Authorize]
public sealed class DashboardsController : ControllerBase
{
    private readonly IPracticalAndReportingService _service;

    public DashboardsController(IPracticalAndReportingService service) => _service = service;

    [HttpGet("student")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Student(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _service.GetStudentDashboardAsync(studentId, ct));
    }

    [HttpGet("instructor")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Instructor(CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _service.GetInstructorDashboardAsync(actorId, ct));
    }

    [HttpGet("admin")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Admin(CancellationToken ct) =>
        Ok(await _service.GetAdminDashboardAsync(ct));
}

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IPracticalAndReportingService _service;

    public ReportsController(IPracticalAndReportingService service) => _service = service;

    [HttpGet("admin/overview")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> AdminOverview([FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc, [FromQuery] Guid? trackId, CancellationToken ct) =>
        Ok(await _service.GetAdminReportAsync(fromUtc, toUtc, trackId, ct));

    [HttpGet("instructor/overview")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> InstructorOverview([FromQuery] Guid? courseId, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _service.GetInstructorReportAsync(actorId, role, courseId, ct));
    }

    [HttpGet("student/overview")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> StudentOverview(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _service.GetStudentReportAsync(studentId, ct));
    }
}
