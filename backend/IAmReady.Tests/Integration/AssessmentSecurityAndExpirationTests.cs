using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Auth;
using IAmReady.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IAmReady.Tests.Integration;

public sealed class MutableTestClock : IDateTimeProvider
{
    private DateTime _utcNow = DateTime.UtcNow;
    public DateTime UtcNow => _utcNow;
    public void SetUtcNow(DateTime utcNow) => _utcNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
}

public sealed class ClockControlledWebApplicationFactory : TestWebApplicationFactory
{
    public MutableTestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
        });
    }
}

public class AssessmentSecurityAndExpirationTests : IAsyncLifetime
{
    private readonly ClockControlledWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient(new() { HandleCookies = true });
        await _factory.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ConcurrentStartAttempt_EnforcesDailyPracticeLimitWithoutRace()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Concurrency Track", "CONC", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "CONC101", "Parallel Systems", "Locks", 3.0m, 120, 2, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var q = await (await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course!.Id, null, "Which SQL Server primitive serializes custom resource locks?", QuestionDifficulty.Medium, "sp_getapplock.",
            [
                new UpsertChoiceRequest("sp_getapplock", true, 1),
                new UpsertChoiceRequest("NOLOCK", false, 2),
                new UpsertChoiceRequest("PRINT", false, 3)
            ]))).Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{q!.Id}/approve", null)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quiz = await (await _client.PostAsJsonAsync("/api/quizzes",
            new UpsertQuizRequest(course.Id, "Quota Race Quiz", QuizKind.Practice, QuestionDifficulty.Medium, 10)))
            .Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz!.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(q.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        // Register a fresh student on the Free plan (daily practice limit = 3)
        var stuAuth = await (await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Race", "Tester", "race.student@test.edu", "StrongPass#2026", null, "CS", 2, 1)))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id))).StatusCode);

        // Fire 6 simultaneous StartAttempt requests -> exactly 3 succeed (201), 3 blocked (429)
        var startTasks = Enumerable.Range(0, 6).Select(async _ =>
        {
            using var cli = _factory.CreateClient();
            cli.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
            return await cli.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id));
        });
        var responses = await Task.WhenAll(startTasks);

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));

        var myAttempts = await _client.GetFromJsonAsync<PagedResult<QuizAttemptSummaryDto>>("/api/quiz-attempts/my?pageSize=20", TestJson.Options);
        Assert.Equal(3, myAttempts!.TotalCount);
    }

    [Fact]
    public async Task SubmitAttempt_BeforeAtAndAfterExpiration_EnforcesUtcExpirationAndRejectsLateAnswers()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Timer Track", "TIM", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "TIM101", "Real-Time Systems", "Clocks", 3.0m, 120, 3, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var q = await (await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course!.Id, null, "Which timezone must backend expiration comparisons use?", QuestionDifficulty.Easy, "Always UTC.",
            [
                new UpsertChoiceRequest("UTC", true, 1),
                new UpsertChoiceRequest("Browser Local Time", false, 2),
                new UpsertChoiceRequest("Undefined", false, 3)
            ]))).Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{q!.Id}/approve", null)).StatusCode);

        // Use Official quiz (not limited by daily practice quota) with 5-minute time limit
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quiz = await (await _client.PostAsJsonAsync("/api/quizzes",
            new UpsertQuizRequest(course.Id, "Timed Exam", QuizKind.Official, QuestionDifficulty.Easy, 5)))
            .Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz!.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(q.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        var stuAuth = await (await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Clock", "Watcher", "clock.student@test.edu", "StrongPass#2026", null, "CS", 3, 2)))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id))).StatusCode);

        var correctChoiceId = q.Choices.First(c => c.IsCorrect).Id;

        // 1. Before expiration (submit at T + 2m < ExpiresAtUtc)
        var baseUtc = DateTime.UtcNow;
        _factory.Clock.SetUtcNow(baseUtc);
        var beforeStart = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var beforeSubmit = await _client.PostAsJsonAsync($"/api/quiz-attempts/{beforeStart!.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q.Id, [correctChoiceId])]));
        Assert.Equal(HttpStatusCode.OK, beforeSubmit.StatusCode);
        var beforeResult = await beforeSubmit.Content.ReadFromJsonAsync<QuizAttemptResultDto>(TestJson.Options);
        Assert.Equal(AttemptStatus.Submitted, beforeResult!.Status);
        Assert.Equal(100.00m, beforeResult.Score);

        // 2. Exactly AT expiration boundary (submit at exact ExpiresAtUtc)
        _factory.Clock.SetUtcNow(baseUtc);
        var exactStart = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        _factory.Clock.SetUtcNow(exactStart!.ExpiresAtUtc);
        var exactSubmit = await _client.PostAsJsonAsync($"/api/quiz-attempts/{exactStart.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q.Id, [correctChoiceId])]));
        Assert.Equal(HttpStatusCode.OK, exactSubmit.StatusCode);
        var exactResult = await exactSubmit.Content.ReadFromJsonAsync<QuizAttemptResultDto>(TestJson.Options);
        Assert.Equal(AttemptStatus.Submitted, exactResult!.Status);
        Assert.Equal(100.00m, exactResult.Score);

        // 3. After expiration (submit 1 second late > ExpiresAtUtc)
        // Must reject late answers with 409 Conflict AND persist Status = Expired, Score = 0, SelectedChoiceIds = []!
        _factory.Clock.SetUtcNow(baseUtc);
        var lateStart = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        _factory.Clock.SetUtcNow(lateStart!.ExpiresAtUtc.AddSeconds(1));

        var lateSubmit = await _client.PostAsJsonAsync($"/api/quiz-attempts/{lateStart.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q.Id, [correctChoiceId])]));
        Assert.Equal(HttpStatusCode.Conflict, lateSubmit.StatusCode);

        var persistedLate = await _client.GetFromJsonAsync<QuizAttemptResultDto>($"/api/quiz-attempts/{lateStart.AttemptId}", TestJson.Options);
        Assert.Equal(AttemptStatus.Expired, persistedLate!.Status);
        Assert.Equal(0.00m, persistedLate.Score);
        Assert.All(persistedLate.QuestionResults, qr => Assert.Empty(qr.SelectedChoiceIds));

        // 4. Attempt expires WITHOUT any submission -> finalized cleanly as Expired (0%) upon lookup
        _factory.Clock.SetUtcNow(baseUtc);
        var abandonedStart = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        _factory.Clock.SetUtcNow(abandonedStart!.ExpiresAtUtc.AddMinutes(1));

        var fetchedExpired = await _client.GetFromJsonAsync<QuizAttemptResultDto>($"/api/quiz-attempts/{abandonedStart!.AttemptId}", TestJson.Options);
        Assert.Equal(AttemptStatus.Expired, fetchedExpired!.Status);
        Assert.Equal(0.00m, fetchedExpired.Score);

        // Late submit against already-expired unsubmitted attempt also blocked 409 Conflict
        var blockedAfterRead = await _client.PostAsJsonAsync($"/api/quiz-attempts/{abandonedStart.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q.Id, [correctChoiceId])]));
        Assert.Equal(HttpStatusCode.Conflict, blockedAfterRead.StatusCode);
    }

    [Fact]
    public async Task QuizVersioningAndSnapshotIsolation_GradesOriginalVersionAfterQuizEdit_AndSerializesConcurrentSubmit()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("VerTrack", "Versioning", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "VER101", "Versioning Course", "Snapshots", 3.0m, 200, 1, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var q1Res = await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course!.Id, null, "Original Q1?", QuestionDifficulty.Easy, "Exp1",
            [new UpsertChoiceRequest("True", true, 1), new UpsertChoiceRequest("False", false, 2), new UpsertChoiceRequest("Neither", false, 3)]));
        Assert.Equal(HttpStatusCode.Created, q1Res.StatusCode);
        var q1 = await q1Res.Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        var q2Res = await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course.Id, null, "Replacement Q2?", QuestionDifficulty.Easy, "Exp2",
            [new UpsertChoiceRequest("Yes", true, 1), new UpsertChoiceRequest("No", false, 2), new UpsertChoiceRequest("Maybe", false, 3)]));
        Assert.Equal(HttpStatusCode.Created, q2Res.StatusCode);
        var q2 = await q2Res.Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{q1!.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{q2!.Id}/approve", null)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quiz = await (await _client.PostAsJsonAsync("/api/quizzes",
            new UpsertQuizRequest(course.Id, "Versioned Quiz", QuizKind.Practice, QuestionDifficulty.Easy, 15)))
            .Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);
        Assert.Equal(1, quiz!.Version);

        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz.Id}/questions", new SetQuizQuestionsRequest([new QuizQuestionOrderItem(q1.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        // Student enrolls and starts attempt on v1
        using var stuClient = _factory.CreateClient();
        var reg = await stuClient.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Snap", "User", "snap.user@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        var stuAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        stuClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        await stuClient.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));

        var startRes = await stuClient.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id));
        Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
        var attempt = await startRes.Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        Assert.Equal(1, attempt!.QuizVersion);

        // Instructor replaces quiz questions with Q2 (bumps quiz to Version 2)
        var replaceRes = await _client.PutAsJsonAsync($"/api/quizzes/{quiz.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(q2.Id, 1)]));
        Assert.Equal(HttpStatusCode.OK, replaceRes.StatusCode);
        var updatedQuiz = await replaceRes.Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);
        Assert.True(updatedQuiz!.Version >= 2);

        // Concurrent submit against v1 snapshot: exactly 1 succeeds (100% on Q1), others get 409 Conflict (zero 500)
        var q1CorrectId = q1.Choices.First(c => c.IsCorrect).Id;
        var submitPayload = new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q1.Id, [q1CorrectId])]);
        var submitTasks = Enumerable.Range(0, 4).Select(_ =>
            stuClient.PostAsJsonAsync($"/api/quiz-attempts/{attempt.AttemptId}/submit", submitPayload));
        var submitResponses = await Task.WhenAll(submitTasks);

        Assert.All(submitResponses, r => Assert.NotEqual(HttpStatusCode.InternalServerError, r.StatusCode));
        Assert.Equal(1, submitResponses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(3, submitResponses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var finalAttempt = await stuClient.GetFromJsonAsync<QuizAttemptResultDto>($"/api/quiz-attempts/{attempt.AttemptId}", TestJson.Options);
        Assert.Equal(1, finalAttempt!.QuizVersion);
        Assert.Equal(100.00m, finalAttempt.Score);
        Assert.Single(finalAttempt.QuestionResults);
        Assert.Equal(q1.Id, finalAttempt.QuestionResults[0].QuestionId);
        Assert.NotNull(finalAttempt.QuestionResults[0].Choices);
        Assert.Contains(finalAttempt.QuestionResults[0].Choices!, c => c.ChoiceId == q1CorrectId && c.IsSelected && c.IsCorrect);
    }
}
