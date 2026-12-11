using System.Security.Claims;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Assessment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IAmReady.API.Controllers;

[ApiController]
[Route("api/questions")]
[Authorize(Policy = "RequireInstructorOrAdmin")]
public sealed class QuestionsController : ControllerBase
{
    private readonly IAssessmentService _assessment;

    public QuestionsController(IAssessmentService assessment) => _assessment = assessment;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuestionFilterQuery query, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.GetQuestionsAsync(query, actorId, role, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.GetQuestionByIdAsync(id, actorId, role, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertQuestionRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _assessment.CreateQuestionAsync(request, actorId, role, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertQuestionRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.UpdateQuestionAsync(id, request, actorId, role, ct));
    }

    [HttpPatch("{id:guid}/approve")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _assessment.ApproveQuestionAsync(id, actorId, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _assessment.DeleteQuestionAsync(id, actorId, role, ct);
        return NoContent();
    }

    [HttpPost("{questionId:guid}/choices")]
    public async Task<IActionResult> AddChoice(Guid questionId, [FromBody] UpsertChoiceRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _assessment.AddChoiceAsync(questionId, request, actorId, role, ct);
        return Created($"/api/choices/{created.Id}", created);
    }
}

[ApiController]
[Route("api/choices")]
[Authorize(Policy = "RequireInstructorOrAdmin")]
public sealed class ChoicesController : ControllerBase
{
    private readonly IAssessmentService _assessment;

    public ChoicesController(IAssessmentService assessment) => _assessment = assessment;

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertChoiceRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.UpdateChoiceAsync(id, request, actorId, role, ct));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _assessment.DeleteChoiceAsync(id, actorId, role, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/quizzes")]
[Authorize]
public sealed class QuizzesController : ControllerBase
{
    private readonly IAssessmentService _assessment;

    public QuizzesController(IAssessmentService assessment) => _assessment = assessment;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] QuizFilterQuery query, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.GetQuizzesAsync(query, actorId, role, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.GetQuizByIdAsync(id, actorId, role, ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] UpsertQuizRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _assessment.CreateQuizAsync(request, actorId, role, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpsertQuizRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.UpdateQuizAsync(id, request, actorId, role, ct));
    }

    [HttpPut("{id:guid}/questions")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> SetQuestions(Guid id, [FromBody] SetQuizQuestionsRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.SetQuizQuestionsAsync(id, request, actorId, role, ct));
    }

    [HttpPost("{id:guid}/publish")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.PublishQuizAsync(id, actorId, role, ct));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        await _assessment.DeleteQuizAsync(id, actorId, role, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/quiz-attempts")]
[Authorize]
public sealed class QuizAttemptsController : ControllerBase
{
    private readonly IAssessmentService _assessment;

    public QuizAttemptsController(IAssessmentService assessment) => _assessment = assessment;

    [HttpPost("start")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Start([FromBody] StartQuizAttemptRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var attempt = await _assessment.StartAttemptAsync(studentId, request, ct);
        return Created($"/api/quiz-attempts/{attempt.AttemptId}", attempt);
    }

    [HttpPost("{attemptId:guid}/submit")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> Submit(Guid attemptId, [FromBody] SubmitQuizAttemptRequest request, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _assessment.SubmitAttemptAsync(attemptId, studentId, request, ct));
    }

    [HttpGet("my")]
    [Authorize(Policy = "RequireStudent")]
    public async Task<IActionResult> MyAttempts([FromQuery] Guid? quizId, [FromQuery] Guid? courseId, [FromQuery] PagedQuery query, CancellationToken ct)
    {
        var studentId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _assessment.GetMyAttemptsAsync(studentId, quizId, courseId, query, ct));
    }

    [HttpGet("{attemptId:guid}")]
    public async Task<IActionResult> GetById(Guid attemptId, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        return Ok(await _assessment.GetAttemptByIdAsync(attemptId, actorId, role, ct));
    }
}

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<IActionResult> GetMy([FromQuery] bool unreadOnly = false, [FromQuery] PagedQuery? query = null, CancellationToken ct = default)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _notifications.GetMyNotificationsAsync(userId, unreadOnly, query ?? new PagedQuery(), ct));
    }

    [HttpPost]
    [Authorize(Policy = "RequireInstructorOrAdmin")]
    public async Task<IActionResult> Create([FromBody] CreateNotificationRequest request, CancellationToken ct)
    {
        var actorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? string.Empty;
        var created = await _notifications.CreateNotificationAsync(request, actorId, role, ct);
        return Created($"/api/notifications/{created.Id}", created);
    }

    [HttpPatch("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        return Ok(await _notifications.MarkAsReadAsync(id, userId, ct));
    }

    [HttpPatch("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var updatedCount = await _notifications.MarkAllAsReadAsync(userId, ct);
        return Ok(new { updatedCount });
    }
}
