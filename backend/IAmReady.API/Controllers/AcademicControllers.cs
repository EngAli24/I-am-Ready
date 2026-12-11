using System.Security.Claims;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/tracks")]
[Authorize]
public sealed class TracksController : ControllerBase
{
    private readonly IAcademicService _academic;

    public TracksController(IAcademicService academic) => _academic = academic;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] PagedQuery query, CancellationToken ct) =>
        Ok(await _academic.GetTracksAsync(query, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        Guid? studentId = User.IsInRole("Student")
            ? Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!)
            : null;
        return Ok(await _academic.GetTrackByIdAsync(id, studentId, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertTrackRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var created = await _academic.CreateTrackAsync(request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertTrackRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _academic.UpdateTrackAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await _academic.DeleteTrackAsync(id, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpGet("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MyTracks(CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _academic.GetMyTracksAsync(studentId, ct));
    }

    [HttpPut("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> UpdateMyTracks([FromBody] UpdateStudentTracksRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _academic.UpdateMyTracksAsync(studentId, request, ct));
    }
}

[ApiController]
[Route("api/courses")]
[Authorize]
public sealed class CoursesController : ControllerBase
{
    private readonly IAcademicService _academic;

    public CoursesController(IAcademicService academic) => _academic = academic;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] CourseFilterQuery query, CancellationToken ct)
    {
        Guid? studentId = User.IsInRole("Student")
            ? Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!)
            : null;
        return Ok(await _academic.GetCoursesAsync(query, studentId, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        Guid? studentId = User.IsInRole("Student")
            ? Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!)
            : null;
        return Ok(await _academic.GetCourseByIdAsync(id, studentId, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _academic.CreateCourseAsync(request, actorId, role, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _academic.UpdateCourseAsync(id, request, actorId, role, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        await _academic.DeleteCourseAsync(id, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/instructors")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> AssignInstructors(Guid id, [FromBody] AssignInstructorsRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _academic.AssignInstructorsAsync(id, request, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpGet("{courseId:guid}/chapters")]
    public async Task<IActionResult> GetChapters(Guid courseId, CancellationToken ct) =>
        Ok(await _academic.GetCourseChaptersAsync(courseId, ct));
}

[ApiController]
[Route("api/chapters")]
[Authorize(Policy = "RequireInstructorOrAdmin")]
public sealed class ChaptersController : ControllerBase
{
    private readonly IAcademicService _academic;

    public ChaptersController(IAcademicService academic) => _academic = academic;

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateChapterRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _academic.CreateChapterAsync(request, actorId, role, ct);
        return Created($"/api/courses/{created.CourseId}/chapters", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateChapterRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _academic.UpdateChapterAsync(id, request, actorId, role, ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _academic.DeleteChapterAsync(id, actorId, role, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/enrollments")]
[Authorize]
public sealed class EnrollmentsController : ControllerBase
{
    private readonly IAcademicService _academic;

    public EnrollmentsController(IAcademicService academic) => _academic = academic;

    [HttpGet("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MyEnrollments([FromQuery] Guid? trackId, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _academic.GetMyEnrollmentsAsync(studentId, trackId, query, ct));
    }

    [HttpGet]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> GetAll([FromQuery] Guid? courseId, [FromQuery] Guid? studentId, [FromQuery] bool? isActive, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _academic.GetEnrollmentsAsync(courseId, studentId, isActive, query, actorId, role, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Enroll([FromBody] EnrollCourseRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        if (role == "Instructor") return Forbid();
        var created = await _academic.EnrollAsync(request, actorId, role, ct);
        return Created($"/api/enrollments/{created.Id}", created);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Unenroll(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _academic.UnenrollAsync(id, actorId, role, ct);
        return NoContent();
    }
}
