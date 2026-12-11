using System.Security.Claims;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Content;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/materials")]
[Authorize]
public sealed class MaterialsController : ControllerBase
{
    private readonly IMaterialService _materials;

    public MaterialsController(IMaterialService materials) => _materials = materials;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] MaterialFilterQuery query, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _materials.GetMaterialsAsync(query, userId, role, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _materials.GetMaterialByIdAsync(id, userId, role, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    [RequestSizeLimit(28_000_000)]
    public async Task<IActionResult> Create([FromForm] CreateMaterialFormRequest form, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;

        var input = new CreateMaterialInput(
            form.CourseId,
            form.ChapterId,
            form.Title,
            form.Type,
            form.AccessLevel,
            form.ExternalUrl,
            form.TagIds);

        Stream? stream = null;
        try
        {
            if (form.File is { Length: > 0 })
                stream = form.File.OpenReadStream();

            var created = await _materials.CreateMaterialAsync(
                input, stream, form.File?.FileName, form.File?.ContentType, userId, role, ct);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        finally
        {
            if (stream is not null) await stream.DisposeAsync();
        }
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateMaterialRequest request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _materials.UpdateMaterialAsync(id, request, userId, role, ct));
    }

    [HttpPatch("{id:guid}/approve")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _materials.ApproveMaterialAsync(id, userId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelMaterialRequest? request, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _materials.CancelMaterialAsync(id, request ?? new CancelMaterialRequest(), userId, role, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _materials.DeleteMaterialAsync(id, userId, role, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var (stream, externalUrl, contentType, fileName) = await _materials.DownloadMaterialAsync(id, userId, role, ct);

        if (externalUrl is not null)
            return Ok(new { externalUrl, title = fileName });

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream!, contentType, fileName);
    }
}

public sealed class CreateMaterialFormRequest
{
    public Guid CourseId { get; set; }
    public Guid? ChapterId { get; set; }
    public string Title { get; set; } = string.Empty;
    public MaterialType Type { get; set; }
    public MaterialAccessLevel AccessLevel { get; set; }
    public string? ExternalUrl { get; set; }
    public List<Guid>? TagIds { get; set; }
    public IFormFile? File { get; set; }
}

[ApiController]
[Route("api/tags")]
[Authorize]
public sealed class TagsController : ControllerBase
{
    private readonly IMaterialService _materials;

    public TagsController(IMaterialService materials) => _materials = materials;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, CancellationToken ct) =>
        Ok(await _materials.GetTagsAsync(search, ct));

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertTagRequest request, CancellationToken ct)
    {
        var created = await _materials.CreateTagAsync(request, ct);
        return Created($"/api/tags/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertTagRequest request, CancellationToken ct) =>
        Ok(await _materials.UpdateTagAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _materials.DeleteTagAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/progress")]
[Authorize(Policy = "RequireStudent")]
public sealed class ProgressController : ControllerBase
{
    private readonly IProgressService _progress;

    public ProgressController(IProgressService progress) => _progress = progress;

    [HttpPut("materials/{materialId:guid}/bookmark")]
    public async Task<IActionResult> ToggleBookmark(Guid materialId, [FromBody] ToggleStateRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _progress.ToggleBookmarkAsync(studentId, materialId, request.Value, ct));
    }

    [HttpPut("materials/{materialId:guid}/complete")]
    public async Task<IActionResult> ToggleComplete(Guid materialId, [FromBody] ToggleStateRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _progress.ToggleCompleteAsync(studentId, materialId, request.Value, ct));
    }

    [HttpGet("materials/bookmarked")]
    public async Task<IActionResult> GetBookmarked([FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _progress.GetBookmarkedMaterialsAsync(studentId, query, ct));
    }

    [HttpGet("materials/completed")]
    public async Task<IActionResult> GetCompleted([FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _progress.GetCompletedMaterialsAsync(studentId, query, ct));
    }

    [HttpGet("courses/{courseId:guid}")]
    public async Task<IActionResult> GetCourseProgress(Guid courseId, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _progress.GetCourseProgressAsync(studentId, courseId, ct));
    }
}
