using System.Data;
using System.Text.Json;
using FluentValidation;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Commercial;
using IAmReady.Domain.Common;
using IAmReady.Domain.Entities.Assessment;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Enums;
using IAmReady.Domain.Events;
using IAmReady.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.Infrastructure.Services;

public sealed class AssessmentAndNotificationService : IAssessmentService, INotificationService
{
    private readonly AppDbContext _db;
    private readonly IUnitOfWork _uow;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly ICourseAuthorizationService _courseAuth;
    private readonly IEnrollmentQueryService _enrollmentQuery;
    private readonly ISubscriptionAccessService _subscriptionAccess;
    private readonly IDomainEventDispatcher _events;
    private readonly IValidator<UpsertQuestionRequest> _questionValidator;
    private readonly IValidator<UpsertQuizRequest> _quizValidator;

    public AssessmentAndNotificationService(
        AppDbContext db,
        IUnitOfWork uow,
        IDateTimeProvider clock,
        IAuditLogService audit,
        ICourseAuthorizationService courseAuth,
        IEnrollmentQueryService enrollmentQuery,
        ISubscriptionAccessService subscriptionAccess,
        IDomainEventDispatcher events,
        IValidator<UpsertQuestionRequest> questionValidator,
        IValidator<UpsertQuizRequest> quizValidator)
    {
        _db = db;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _courseAuth = courseAuth;
        _enrollmentQuery = enrollmentQuery;
        _subscriptionAccess = subscriptionAccess;
        _events = events;
        _questionValidator = questionValidator;
        _quizValidator = quizValidator;
    }

    public async Task<PagedResult<QuestionDto>> GetQuestionsAsync(
        QuestionFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var q = _db.Questions.AsNoTracking()
            .Include(x => x.Course)
            .Include(x => x.Chapter)
            .AsQueryable();

        if (actorRole == UserRole.Instructor.ToString())
        {
            var assigned = _db.CourseInstructors.Where(ci => ci.InstructorId == actorUserId).Select(ci => ci.CourseId);
            q = q.Where(x => assigned.Contains(x.CourseId) || x.CreatedByUserId == actorUserId);
        }

        if (query.CourseId.HasValue) q = q.Where(x => x.CourseId == query.CourseId.Value);
        if (query.ChapterId.HasValue) q = q.Where(x => x.ChapterId == query.ChapterId.Value);
        if (query.Difficulty.HasValue) q = q.Where(x => x.Difficulty == query.Difficulty.Value);
        if (query.Status.HasValue) q = q.Where(x => x.Status == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(x => x.Text.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new QuestionDto(
                x.Id, x.CourseId, x.Course.Code, x.ChapterId,
                x.Chapter != null ? x.Chapter.Title : null,
                x.Text, x.Difficulty, x.Status,
                _db.Choices.Count(c => c.QuestionId == x.Id),
                x.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<QuestionDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<QuestionDetailDto> GetQuestionByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var q = await _db.Questions.AsNoTracking()
            .Include(x => x.Course)
            .Include(x => x.Chapter)
            .Include(x => x.Choices.OrderBy(c => c.DisplayOrder))
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Question", id);

        await _courseAuth.EnsureCanManageCourseAsync(q.CourseId, actorUserId, actorRole, ct);

        return MapQuestionDetail(q);
    }

    public async Task<QuestionDetailDto> CreateQuestionAsync(UpsertQuestionRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _questionValidator.ValidateAndThrowAsync(request, ct);
        if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
            throw new NotFoundException("Course", request.CourseId);
        await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);

        if (request.ChapterId.HasValue &&
            !await _db.Chapters.AnyAsync(ch => ch.Id == request.ChapterId.Value && ch.CourseId == request.CourseId, ct))
        {
            throw new DomainValidationException("Chapter does not belong to the specified course.");
        }

        var question = new Question
        {
            CourseId = request.CourseId,
            ChapterId = request.ChapterId,
            CreatedByUserId = actorUserId,
            Text = request.Text.Trim(),
            Difficulty = request.Difficulty,
            Explanation = string.IsNullOrWhiteSpace(request.Explanation) ? null : request.Explanation.Trim(),
            Status = actorRole == UserRole.Admin.ToString() ? QuestionStatus.Approved : QuestionStatus.Draft,
            CreatedAtUtc = _clock.UtcNow
        };

        var order = 1;
        foreach (var ch in request.Choices)
        {
            question.Choices.Add(new Choice
            {
                QuestionId = question.Id,
                Text = ch.Text.Trim(),
                IsCorrect = ch.IsCorrect,
                DisplayOrder = ch.DisplayOrder > 0 ? ch.DisplayOrder : order++
            });
        }
        question.ValidateChoices();

        _db.Questions.Add(question);
        await _db.SaveChangesAsync(ct);
        return await GetQuestionByIdAsync(question.Id, actorUserId, actorRole, ct);
    }

    public async Task<QuestionDetailDto> UpdateQuestionAsync(Guid id, UpsertQuestionRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _questionValidator.ValidateAndThrowAsync(request, ct);
        var question = await _db.Questions.Include(q => q.Choices).FirstOrDefaultAsync(q => q.Id == id, ct)
                       ?? throw new NotFoundException("Question", id);

        await _courseAuth.EnsureCanManageCourseAsync(question.CourseId, actorUserId, actorRole, ct);

        if (request.CourseId != question.CourseId)
        {
            if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
                throw new NotFoundException("Course", request.CourseId);
            await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);
        }

        if (await IsQuestionLockedByAttemptAsync(id, ct))
            throw new ConflictException("Cannot modify choices on a question that already has quiz attempts.");

        if (request.ChapterId.HasValue &&
            !await _db.Chapters.AnyAsync(ch => ch.Id == request.ChapterId.Value && ch.CourseId == request.CourseId, ct))
        {
            throw new DomainValidationException("Chapter does not belong to the specified course.");
        }

        question.CourseId = request.CourseId;
        question.ChapterId = request.ChapterId;
        question.Text = request.Text.Trim();
        question.Difficulty = request.Difficulty;
        question.Explanation = string.IsNullOrWhiteSpace(request.Explanation) ? null : request.Explanation.Trim();

        _db.Choices.RemoveRange(question.Choices);
        var order = 1;
        foreach (var ch in request.Choices)
        {
            _db.Choices.Add(new Choice
            {
                QuestionId = question.Id,
                Text = ch.Text.Trim(),
                IsCorrect = ch.IsCorrect,
                DisplayOrder = ch.DisplayOrder > 0 ? ch.DisplayOrder : order++
            });
        }

        await _db.SaveChangesAsync(ct);
        return await GetQuestionByIdAsync(question.Id, actorUserId, actorRole, ct);
    }

    public async Task<QuestionDetailDto> ApproveQuestionAsync(Guid id, Guid actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var question = await _db.Questions.Include(q => q.Choices).FirstOrDefaultAsync(q => q.Id == id, ct)
                       ?? throw new NotFoundException("Question", id);
        question.Approve();
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(actorUserId, "QuestionApproved", "Question", id.ToString(), null, ipAddress, ct);
        return await GetQuestionByIdAsync(id, actorUserId, UserRole.Admin.ToString(), ct);
    }

    public async Task DeleteQuestionAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var question = await _db.Questions.FirstOrDefaultAsync(q => q.Id == id, ct)
                       ?? throw new NotFoundException("Question", id);
        await _courseAuth.EnsureCanManageCourseAsync(question.CourseId, actorUserId, actorRole, ct);

        if (await _db.QuizQuestions.AnyAsync(qq => qq.QuestionId == id, ct))
            throw new ConflictException("Cannot delete a question currently assigned to one or more quizzes.");

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ChoiceDto> AddChoiceAsync(Guid questionId, UpsertChoiceRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            throw new DomainValidationException("Choice text is required.");

        var question = await _db.Questions.Include(q => q.Choices).FirstOrDefaultAsync(q => q.Id == questionId, ct)
                       ?? throw new NotFoundException("Question", questionId);
        await _courseAuth.EnsureCanManageCourseAsync(question.CourseId, actorUserId, actorRole, ct);

        if (await IsQuestionLockedByAttemptAsync(questionId, ct))
            throw new ConflictException("Cannot modify choices on a question that already has quiz attempts.");

        if (question.Choices.Count >= 5)
            throw new DomainValidationException("A question cannot have more than 5 choices.");

        var choice = new Choice
        {
            QuestionId = questionId,
            Text = request.Text.Trim(),
            IsCorrect = request.IsCorrect,
            DisplayOrder = request.DisplayOrder > 0 ? request.DisplayOrder : question.Choices.Count + 1
        };
        _db.Choices.Add(choice);
        await _db.SaveChangesAsync(ct);
        return new ChoiceDto(choice.Id, choice.Text, choice.IsCorrect, choice.DisplayOrder);
    }

    public async Task<ChoiceDto> UpdateChoiceAsync(Guid choiceId, UpsertChoiceRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            throw new DomainValidationException("Choice text is required.");

        var choice = await _db.Choices.Include(c => c.Question).ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(c => c.Id == choiceId, ct)
            ?? throw new NotFoundException("Choice", choiceId);
        await _courseAuth.EnsureCanManageCourseAsync(choice.Question.CourseId, actorUserId, actorRole, ct);

        if (await IsQuestionLockedByAttemptAsync(choice.QuestionId, ct) ||
            await _db.AttemptAnswers.AnyAsync(aa => aa.SelectedChoiceId == choiceId, ct))
            throw new ConflictException("Cannot modify choices on a question that already has quiz attempts.");

        if (!request.IsCorrect && !choice.Question.Choices.Any(c => c.Id != choiceId && c.IsCorrect))
            throw new DomainValidationException("At least one choice must remain correct.");

        choice.Text = request.Text.Trim();
        choice.IsCorrect = request.IsCorrect;
        if (request.DisplayOrder > 0) choice.DisplayOrder = request.DisplayOrder;
        await _db.SaveChangesAsync(ct);
        return new ChoiceDto(choice.Id, choice.Text, choice.IsCorrect, choice.DisplayOrder);
    }

    public async Task DeleteChoiceAsync(Guid choiceId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var choice = await _db.Choices.Include(c => c.Question).ThenInclude(q => q.Choices)
            .FirstOrDefaultAsync(c => c.Id == choiceId, ct)
            ?? throw new NotFoundException("Choice", choiceId);
        await _courseAuth.EnsureCanManageCourseAsync(choice.Question.CourseId, actorUserId, actorRole, ct);

        if (await IsQuestionLockedByAttemptAsync(choice.QuestionId, ct) ||
            await _db.AttemptAnswers.AnyAsync(aa => aa.SelectedChoiceId == choiceId, ct))
            throw new ConflictException("Cannot delete choices on a question that already has quiz attempts.");

        if (choice.Question.Choices.Count <= 3)
            throw new DomainValidationException("A question must keep at least 3 choices.");
        if (!choice.Question.Choices.Any(c => c.Id != choiceId && c.IsCorrect))
            throw new DomainValidationException("At least one correct choice must remain.");

        _db.Choices.Remove(choice);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<QuizSummaryDto>> GetQuizzesAsync(
        QuizFilterQuery query, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var q = _db.Quizzes.AsNoTracking().Include(x => x.Course).AsQueryable();

        if (actorRole == UserRole.Student.ToString() || query.PublishedOnly == true)
        {
            q = q.Where(x => x.IsPublished);
        }
        else if (actorRole == UserRole.Instructor.ToString())
        {
            var assigned = _db.CourseInstructors.Where(ci => ci.InstructorId == actorUserId).Select(ci => ci.CourseId);
            q = q.Where(x => assigned.Contains(x.CourseId) || x.CreatedByUserId == actorUserId);
        }

        if (query.CourseId.HasValue) q = q.Where(x => x.CourseId == query.CourseId.Value);
        if (query.Kind.HasValue) q = q.Where(x => x.Kind == query.Kind.Value);
        if (query.Difficulty.HasValue) q = q.Where(x => x.Difficulty == query.Difficulty.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(x => x.Title.ToLower().Contains(term) || x.Course.Code.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new QuizSummaryDto(
                x.Id, x.CourseId, x.Course.Code, x.Course.Title,
                x.Title, x.Kind, x.Difficulty, x.TimeLimitMinutes,
                x.IsPublished, x.PublishDateUtc,
                _db.QuizQuestions.Count(qq => qq.QuizId == x.Id),
                x.CreatedAtUtc,
                x.Version))
            .ToListAsync(ct);

        return new PagedResult<QuizSummaryDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<QuizDetailDto> GetQuizByIdAsync(Guid id, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var quiz = await _db.Quizzes.AsNoTracking()
            .Include(q => q.Course)
            .Include(q => q.QuizQuestions.OrderBy(qq => qq.Order))
                .ThenInclude(qq => qq.Question)
                    .ThenInclude(qn => qn.Choices.OrderBy(c => c.DisplayOrder))
            .FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new NotFoundException("Quiz", id);

        if (actorRole == UserRole.Student.ToString())
        {
            if (!quiz.IsPublished)
                throw new ForbiddenException("This quiz is not published yet.");
            if (!await _enrollmentQuery.IsStudentEnrolledAsync(actorUserId, quiz.CourseId, ct))
                throw new ForbiddenException("You must be enrolled in this course to view this quiz.");
        }
        else if (actorRole == UserRole.Instructor.ToString())
        {
            await _courseAuth.EnsureCanManageCourseAsync(quiz.CourseId, actorUserId, actorRole, ct);
        }

        return MapQuizDetail(quiz);
    }

    public async Task<QuizDetailDto> CreateQuizAsync(UpsertQuizRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _quizValidator.ValidateAndThrowAsync(request, ct);
        if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
            throw new NotFoundException("Course", request.CourseId);
        await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);

        var quiz = new Quiz
        {
            CourseId = request.CourseId,
            CreatedByUserId = actorUserId,
            Title = request.Title.Trim(),
            Kind = request.Kind,
            Difficulty = request.Difficulty,
            TimeLimitMinutes = request.TimeLimitMinutes,
            IsPublished = false,
            CreatedAtUtc = _clock.UtcNow
        };
        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync(ct);
        return await GetQuizByIdAsync(quiz.Id, actorUserId, actorRole, ct);
    }

    public async Task<QuizDetailDto> UpdateQuizAsync(Guid id, UpsertQuizRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await _quizValidator.ValidateAndThrowAsync(request, ct);
        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.Id == id, ct)
                   ?? throw new NotFoundException("Quiz", id);
        await _courseAuth.EnsureCanManageCourseAsync(quiz.CourseId, actorUserId, actorRole, ct);

        if (request.CourseId != quiz.CourseId)
        {
            if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
                throw new NotFoundException("Course", request.CourseId);
            await _courseAuth.EnsureCanManageCourseAsync(request.CourseId, actorUserId, actorRole, ct);
            if (await _db.QuizQuestions.AnyAsync(qq => qq.QuizId == id, ct))
                throw new ConflictException("Remove attached questions before moving this quiz to another course.");
        }

        var hasAttempts = await _db.Attempts.AnyAsync(a => a.QuizId == id, ct);
        var changed = quiz.CourseId != request.CourseId ||
                      quiz.Title != request.Title.Trim() ||
                      quiz.Kind != request.Kind ||
                      quiz.Difficulty != request.Difficulty ||
                      quiz.TimeLimitMinutes != request.TimeLimitMinutes;

        quiz.CourseId = request.CourseId;
        quiz.Title = request.Title.Trim();
        quiz.Kind = request.Kind;
        quiz.Difficulty = request.Difficulty;
        quiz.TimeLimitMinutes = request.TimeLimitMinutes;
        if (changed && (quiz.IsPublished || hasAttempts))
            quiz.BumpVersion();
        await _db.SaveChangesAsync(ct);
        return await GetQuizByIdAsync(quiz.Id, actorUserId, actorRole, ct);
    }

    public async Task<QuizDetailDto> SetQuizQuestionsAsync(
        Guid quizId, SetQuizQuestionsRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).FirstOrDefaultAsync(q => q.Id == quizId, ct)
                   ?? throw new NotFoundException("Quiz", quizId);
        await _courseAuth.EnsureCanManageCourseAsync(quiz.CourseId, actorUserId, actorRole, ct);

        var distinctItems = request.Items.GroupBy(i => i.QuestionId).Select(g => g.First()).ToList();
        var qIds = distinctItems.Select(i => i.QuestionId).ToList();
        var validQuestions = await _db.Questions.AsNoTracking()
            .Where(q => qIds.Contains(q.Id))
            .ToListAsync(ct);

        if (validQuestions.Count != qIds.Count)
            throw new DomainValidationException("One or more specified questions do not exist.");

        if (validQuestions.Any(q => q.Status != QuestionStatus.Approved))
            throw new DomainValidationException("Only Approved questions can be added to a quiz.");
        if (validQuestions.Any(q => q.CourseId != quiz.CourseId))
            throw new DomainValidationException("All quiz questions must belong to the same course as the quiz.");

        _db.QuizQuestions.RemoveRange(quiz.QuizQuestions);
        var fallbackOrder = 1;
        foreach (var item in distinctItems.OrderBy(i => i.Order))
        {
            _db.QuizQuestions.Add(new QuizQuestion
            {
                QuizId = quizId,
                QuestionId = item.QuestionId,
                Order = item.Order > 0 ? item.Order : fallbackOrder++
            });
        }

        if (quiz.IsPublished || await _db.Attempts.AnyAsync(a => a.QuizId == quizId, ct))
            quiz.BumpVersion();

        await _db.SaveChangesAsync(ct);
        return await GetQuizByIdAsync(quizId, actorUserId, actorRole, ct);
    }

    public async Task<QuizDetailDto> PublishQuizAsync(Guid quizId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var quiz = await _db.Quizzes.Include(q => q.QuizQuestions).FirstOrDefaultAsync(q => q.Id == quizId, ct)
                   ?? throw new NotFoundException("Quiz", quizId);
        await _courseAuth.EnsureCanManageCourseAsync(quiz.CourseId, actorUserId, actorRole, ct);

        quiz.Publish(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        return await GetQuizByIdAsync(quizId, actorUserId, actorRole, ct);
    }

    public async Task DeleteQuizAsync(Guid quizId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.Id == quizId, ct)
                   ?? throw new NotFoundException("Quiz", quizId);
        await _courseAuth.EnsureCanManageCourseAsync(quiz.CourseId, actorUserId, actorRole, ct);

        if (await _db.Attempts.AnyAsync(a => a.QuizId == quizId, ct))
            throw new ConflictException("Cannot delete a quiz that already has student attempts.");

        _db.Quizzes.Remove(quiz);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<ActiveQuizAttemptDto> StartAttemptAsync(Guid studentId, StartQuizAttemptRequest request, CancellationToken ct = default)
    {
        var quiz = await _db.Quizzes.AsNoTracking()
            .Include(q => q.Course)
            .Include(q => q.QuizQuestions.OrderBy(qq => qq.Order))
                .ThenInclude(qq => qq.Question)
                    .ThenInclude(qn => qn.Choices.OrderBy(c => c.DisplayOrder))
            .FirstOrDefaultAsync(q => q.Id == request.QuizId, ct)
            ?? throw new NotFoundException("Quiz", request.QuizId);

        if (!quiz.IsPublished || quiz.QuizQuestions.Count == 0)
            throw new ForbiddenException("This quiz is not available.");

        if (!await _enrollmentQuery.IsStudentEnrolledAsync(studentId, quiz.CourseId, ct))
            throw new ForbiddenException("You must be enrolled in this course to start this quiz.");

        ActiveQuizAttemptDto? createdAttempt = null;
        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireStudentAttemptLockAsync(studentId, token);

            var now = EnsureUtc(_clock.UtcNow);
            await ExpireOverdueAttemptsInternalAsync(studentId, null, now, token);

            var snapshot = await _subscriptionAccess.GetStudentAccessSnapshotAsync(studentId, token);
            int remainingAfterStart = int.MaxValue;

            if (quiz.Kind == QuizKind.Practice && !snapshot.IsUnlimitedPractice)
            {
                var remaining = await _subscriptionAccess.GetRemainingDailyPracticeAttemptsAsync(studentId, token);
                if (remaining <= 0)
                {
                    throw new QuotaExceededException(
                        $"Daily practice quiz limit ({snapshot.DailyPracticeAttempts}) reached on the {snapshot.PlanName} plan. Upgrade to Premium for unlimited practice.");
                }
                remainingAfterStart = remaining - 1;
            }

            var snapshotQuestions = BuildAttemptSnapshot(quiz);
            var snapshotJson = JsonSerializer.Serialize(snapshotQuestions);

            var attempt = new Attempt
            {
                StudentId = studentId,
                QuizId = quiz.Id,
                QuizVersion = quiz.Version,
                QuestionSnapshotJson = snapshotJson,
                StartTimeUtc = now,
                ExpiresAtUtc = now.AddMinutes(quiz.TimeLimitMinutes),
                Status = AttemptStatus.InProgress
            };

            _db.Attempts.Add(attempt);

            createdAttempt = new ActiveQuizAttemptDto(
                attempt.Id,
                quiz.Id,
                quiz.Title,
                quiz.Kind,
                quiz.TimeLimitMinutes,
                attempt.StartTimeUtc,
                attempt.ExpiresAtUtc,
                remainingAfterStart,
                snapshot.IsUnlimitedPractice,
                MapQuizQuestions(quiz),
                attempt.QuizVersion);
        }, ct);

        return createdAttempt!;
    }

    public async Task<QuizAttemptResultDto> SubmitAttemptAsync(
        Guid attemptId, Guid studentId, SubmitQuizAttemptRequest request, CancellationToken ct = default)
    {
        var now = EnsureUtc(_clock.UtcNow);
        var expiredRejected = false;
        QuizSubmittedEvent? submittedEvent = null;

        await _uow.ExecuteInTransactionAsync(async token =>
        {
            await AcquireResourceLockAsync($"quiz-attempt-submit:{attemptId:N}", token);

            var attempt = await _db.Attempts
                .Include(a => a.Quiz)
                    .ThenInclude(q => q.QuizQuestions)
                        .ThenInclude(qq => qq.Question)
                            .ThenInclude(qn => qn.Choices)
                .FirstOrDefaultAsync(a => a.Id == attemptId, token)
                ?? throw new NotFoundException("QuizAttempt", attemptId);

            if (attempt.StudentId != studentId)
                throw new ForbiddenException("You can only submit your own quiz attempt.");

            if (attempt.Status != AttemptStatus.InProgress)
                throw new ConflictException($"Attempt is already {attempt.Status}.");

            var expiresAtUtc = EnsureUtc(attempt.ExpiresAtUtc);
            if (now > expiresAtUtc)
            {
                // Backend strictly enforces expiration: late answers are rejected and do not contribute to score.
                attempt.MarkExpired(0m, expiresAtUtc);
                _db.Notifications.Add(new Notification
                {
                    UserId = studentId,
                    Type = "Quiz",
                    Title = $"Quiz expired: {attempt.Quiz.Title}",
                    Body = "Your quiz attempt expired before submission. Late answers were not accepted (Score: 0.0%).",
                    CreatedAtUtc = now
                });
                expiredRejected = true;
                return;
            }

            var snapshotQuestions = ResolveAttemptSnapshot(attempt);
            var questionMap = snapshotQuestions.ToDictionary(q => q.QuestionId);

            var answerLookup = (request.Answers ?? [])
                .GroupBy(a => a.QuestionId)
                .ToDictionary(g => g.Key, g => g.SelectMany(x => x.SelectedChoiceIds ?? []).Distinct().ToHashSet());

            foreach (var submittedEntry in answerLookup)
            {
                if (!questionMap.TryGetValue(submittedEntry.Key, out var qSnap))
                    throw new DomainValidationException($"Question '{submittedEntry.Key}' does not belong to this quiz attempt.");

                var validChoiceIds = qSnap.Choices.Select(c => c.ChoiceId).ToHashSet();
                if (submittedEntry.Value.Any(cid => !validChoiceIds.Contains(cid)))
                    throw new DomainValidationException($"Submitted answers contain an invalid choice for question '{submittedEntry.Key}'.");
            }

            int correctQuestions = 0;

            foreach (var sq in snapshotQuestions.OrderBy(q => q.Order))
            {
                var validChoices = sq.Choices.ToDictionary(c => c.ChoiceId);
                var correctSet = sq.Choices.Where(c => c.IsCorrect).Select(c => c.ChoiceId).ToHashSet();

                answerLookup.TryGetValue(sq.QuestionId, out var submittedIds);
                submittedIds ??= [];
                var filteredSelected = submittedIds.Where(validChoices.ContainsKey).ToHashSet();

                var questionCorrect = filteredSelected.Count > 0 && filteredSelected.SetEquals(correctSet);
                if (questionCorrect) correctQuestions++;

                foreach (var choiceId in filteredSelected)
                {
                    _db.AttemptAnswers.Add(new AttemptAnswer
                    {
                        AttemptId = attempt.Id,
                        QuestionId = sq.QuestionId,
                        SelectedChoiceId = choiceId,
                        IsCorrect = validChoices[choiceId].IsCorrect
                    });
                }
            }

            var score = snapshotQuestions.Count == 0
                ? 0m
                : Math.Round((decimal)correctQuestions / snapshotQuestions.Count * 100m, 2);

            attempt.Submit(score, now);

            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.StudentId == studentId, token);
            profile?.RecordLearningActivity(DateOnly.FromDateTime(now));

            _db.Notifications.Add(new Notification
            {
                UserId = studentId,
                Type = "Quiz",
                Title = $"Quiz completed: {attempt.Quiz.Title}",
                Body = $"Your attempt was graded with a score of {score:F1}%.",
                CreatedAtUtc = now
            });

            submittedEvent = new QuizSubmittedEvent(attempt.Id, attempt.QuizId, studentId, score, now);
        }, ct);

        if (expiredRejected)
            throw new ConflictException("Quiz attempt has expired. Late answers cannot be accepted.");

        if (submittedEvent is not null)
            await _events.DispatchAsync(submittedEvent, ct);

        return await GetAttemptByIdAsync(attemptId, studentId, UserRole.Student.ToString(), ct);
    }

    public async Task<PagedResult<QuizAttemptSummaryDto>> GetMyAttemptsAsync(
        Guid studentId, Guid? quizId, Guid? courseId, PagedQuery query, CancellationToken ct = default)
    {
        await ExpireOverdueAttemptsInternalAsync(studentId, null, EnsureUtc(_clock.UtcNow), ct, saveImmediately: true);

        var q = _db.Attempts.AsNoTracking()
            .Include(a => a.Quiz).ThenInclude(qz => qz.Course)
            .Where(a => a.StudentId == studentId);

        if (quizId.HasValue) q = q.Where(a => a.QuizId == quizId.Value);
        if (courseId.HasValue) q = q.Where(a => a.Quiz.CourseId == courseId.Value);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.StartTimeUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(a => new QuizAttemptSummaryDto(
                a.Id, a.QuizId, a.Quiz.Title, a.Quiz.Course.Code, a.Quiz.Kind,
                a.StartTimeUtc, a.SubmitTimeUtc, a.Score, a.Status))
            .ToListAsync(ct);

        return new PagedResult<QuizAttemptSummaryDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<QuizAttemptResultDto> GetAttemptByIdAsync(Guid attemptId, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        await ExpireOverdueAttemptsInternalAsync(null, attemptId, EnsureUtc(_clock.UtcNow), ct, saveImmediately: true);

        var attempt = await _db.Attempts.AsNoTracking()
            .Include(a => a.Answers)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions.OrderBy(qq => qq.Order))
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qn => qn.Choices)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException("QuizAttempt", attemptId);

        if (actorRole == UserRole.Student.ToString() && attempt.StudentId != actorUserId)
            throw new ForbiddenException("You can only view your own quiz attempts.");

        if (actorRole == UserRole.Instructor.ToString())
            await _courseAuth.EnsureCanManageCourseAsync(attempt.Quiz.CourseId, actorUserId, actorRole, ct);

        if (attempt.Status == AttemptStatus.InProgress)
        {
            return new QuizAttemptResultDto(
                attempt.Id, attempt.QuizId, attempt.Quiz.Title, attempt.Quiz.Kind,
                attempt.StartTimeUtc, attempt.ExpiresAtUtc, attempt.SubmitTimeUtc, attempt.Score, attempt.Status, [], attempt.QuizVersion);
        }

        var answersByQ = attempt.Answers.GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.SelectedChoiceId).ToList());

        var snapshotQuestions = ResolveAttemptSnapshot(attempt);
        var results = snapshotQuestions.OrderBy(sq => sq.Order).Select(sq =>
        {
            var selected = answersByQ.TryGetValue(sq.QuestionId, out var list) ? list : [];
            var selectedSet = selected.ToHashSet();
            var correct = sq.Choices.Where(c => c.IsCorrect).Select(c => c.ChoiceId).ToList();
            var isCorrect = selected.Count > 0 && selectedSet.SetEquals(correct);
            var choiceResults = sq.Choices
                .OrderBy(c => c.DisplayOrder)
                .Select(c => new AttemptChoiceResultDto(c.ChoiceId, c.Text, selectedSet.Contains(c.ChoiceId), c.IsCorrect))
                .ToList();

            return new AttemptQuestionResultDto(
                sq.QuestionId, sq.Text, sq.Explanation, selected, correct, isCorrect, choiceResults);
        }).ToList();

        return new QuizAttemptResultDto(
            attempt.Id, attempt.QuizId, attempt.Quiz.Title, attempt.Quiz.Kind,
            attempt.StartTimeUtc, attempt.ExpiresAtUtc, attempt.SubmitTimeUtc, attempt.Score, attempt.Status, results, attempt.QuizVersion);
    }

    public async Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(Guid userId, bool unreadOnly, PagedQuery query, CancellationToken ct = default)
    {
        var q = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (unreadOnly) q = q.Where(n => !n.IsRead);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(n => n.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(n => new NotificationDto(n.Id, n.UserId, n.Type, n.Title, n.Body, n.IsRead, n.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>(items, query.Page, query.PageSize, total, (int)Math.Ceiling(total / (double)query.PageSize));
    }

    public async Task<NotificationDto> CreateNotificationAsync(
        CreateNotificationRequest request, Guid actorUserId, string actorRole, CancellationToken ct = default)
    {
        if (!await _db.Users.AnyAsync(u => u.Id == request.UserId, ct))
            throw new NotFoundException("User", request.UserId);
        if (actorRole == UserRole.Instructor.ToString())
        {
            var canNotifyTarget = await (from e in _db.Enrollments.AsNoTracking()
                                         join ci in _db.CourseInstructors.AsNoTracking() on e.CourseId equals ci.CourseId
                                         where ci.InstructorId == actorUserId && e.StudentId == request.UserId && e.IsActive
                                         select e.Id).AnyAsync(ct);
            if (!canNotifyTarget)
                throw new ForbiddenException("Instructors can only send notifications to students enrolled in their assigned courses.");
        }
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Body))
            throw new DomainValidationException("Notification title and body are required.");

        var notification = new Notification
        {
            UserId = request.UserId,
            Type = string.IsNullOrWhiteSpace(request.Type) ? "System" : request.Type.Trim(),
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            IsRead = false,
            CreatedAtUtc = _clock.UtcNow
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(ct);

        return new NotificationDto(notification.Id, notification.UserId, notification.Type, notification.Title, notification.Body, notification.IsRead, notification.CreatedAtUtc);
    }

    public async Task<NotificationDto> MarkAsReadAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct)
                           ?? throw new NotFoundException("Notification", id);
        if (notification.UserId != userId)
            throw new ForbiddenException("You can only mark your own notifications as read.");

        notification.MarkAsRead();
        await _db.SaveChangesAsync(ct);
        return new NotificationDto(notification.Id, notification.UserId, notification.Type, notification.Title, notification.Body, notification.IsRead, notification.CreatedAtUtc);
    }

    public async Task<int> MarkAllAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        foreach (var n in unread) n.MarkAsRead();
        await _db.SaveChangesAsync(ct);
        return unread.Count;
    }

    private static QuestionDetailDto MapQuestionDetail(Question q) => new(
        q.Id, q.CourseId, q.Course.Code, q.ChapterId, q.Chapter?.Title,
        q.CreatedByUserId, q.Text, q.Difficulty, q.Explanation, q.Status,
        q.Choices.OrderBy(c => c.DisplayOrder).Select(c => new ChoiceDto(c.Id, c.Text, c.IsCorrect, c.DisplayOrder)).ToList(),
        q.CreatedAtUtc);

    private static QuizDetailDto MapQuizDetail(Quiz q) => new(
        q.Id, q.CourseId, q.Course.Code, q.Course.Title, q.Title, q.Kind,
        q.Difficulty, q.TimeLimitMinutes, q.IsPublished, q.PublishDateUtc,
        MapQuizQuestions(q), q.CreatedAtUtc, q.Version);

    private static List<QuizQuestionItemDto> MapQuizQuestions(Quiz q) =>
        q.QuizQuestions.OrderBy(qq => qq.Order).Select(qq => new QuizQuestionItemDto(
            qq.QuestionId,
            qq.Order,
            qq.Question.Text,
            qq.Question.Difficulty,
            qq.Question.Choices.Count(c => c.IsCorrect) > 1,
            qq.Question.Choices.OrderBy(c => c.DisplayOrder)
                .Select(c => new StudentChoiceDto(c.Id, c.Text, c.DisplayOrder))
                .ToList()))
        .ToList();

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private Task AcquireStudentAttemptLockAsync(Guid studentId, CancellationToken ct) =>
        AcquireResourceLockAsync($"quiz-attempt-start:{studentId:N}", ct);

    private async Task AcquireResourceLockAsync(string lockResource, CancellationToken ct)
    {
        if (!_db.Database.IsSqlServer())
            return;

        var resultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await _db.Database.ExecuteSqlRawAsync(
            "EXEC @Result = sp_getapplock @Resource = @p0, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;",
            [new SqlParameter("@p0", lockResource), resultParam],
            ct);

        var lockCode = resultParam.Value is int i ? i : -999;
        if (lockCode < 0)
            throw new ConflictException("Could not acquire attempt lock due to concurrent requests. Please retry.");
    }

    private async Task<bool> IsQuestionLockedByAttemptAsync(Guid questionId, CancellationToken ct)
    {
        if (await _db.AttemptAnswers.AnyAsync(aa => aa.QuestionId == questionId, ct))
            return true;

        return await _db.QuizQuestions.AsNoTracking()
            .Where(qq => qq.QuestionId == questionId)
            .AnyAsync(qq => _db.Attempts.Any(a => a.QuizId == qq.QuizId && a.Status == AttemptStatus.InProgress), ct);
    }

    private static List<SnapshotQuestion> BuildAttemptSnapshot(Quiz quiz) =>
        quiz.QuizQuestions
            .OrderBy(qq => qq.Order)
            .Select(qq => new SnapshotQuestion(
                qq.QuestionId,
                qq.Order,
                qq.Question.Text,
                qq.Question.Explanation,
                qq.Question.Choices
                    .OrderBy(c => c.DisplayOrder)
                    .Select(c => new SnapshotChoice(c.Id, c.Text, c.IsCorrect, c.DisplayOrder))
                    .ToList()))
            .ToList();

    private static List<SnapshotQuestion> ResolveAttemptSnapshot(Attempt attempt)
    {
        if (!string.IsNullOrWhiteSpace(attempt.QuestionSnapshotJson))
        {
            var deserialized = JsonSerializer.Deserialize<List<SnapshotQuestion>>(attempt.QuestionSnapshotJson);
            if (deserialized is { Count: > 0 })
                return deserialized;
        }

        return BuildAttemptSnapshot(attempt.Quiz);
    }

    private sealed record SnapshotChoice(Guid ChoiceId, string Text, bool IsCorrect, int DisplayOrder);
    private sealed record SnapshotQuestion(Guid QuestionId, int Order, string Text, string? Explanation, List<SnapshotChoice> Choices);

    private async Task ExpireOverdueAttemptsInternalAsync(
        Guid? studentId,
        Guid? attemptId,
        DateTime nowUtc,
        CancellationToken ct,
        bool saveImmediately = false)
    {
        var q = _db.Attempts.Where(a => a.Status == AttemptStatus.InProgress && a.ExpiresAtUtc < nowUtc);
        if (studentId.HasValue) q = q.Where(a => a.StudentId == studentId.Value);
        if (attemptId.HasValue) q = q.Where(a => a.Id == attemptId.Value);

        var overdue = await q.ToListAsync(ct);
        if (overdue.Count == 0)
            return;

        foreach (var item in overdue)
            item.MarkExpired(0m, EnsureUtc(item.ExpiresAtUtc));

        if (saveImmediately)
            await _db.SaveChangesAsync(ct);
    }
}
