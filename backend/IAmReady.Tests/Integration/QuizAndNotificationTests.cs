using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Auth;
using IAmReady.Domain.Enums;

namespace IAmReady.Tests.Integration;

public class QuizAndNotificationTests : IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory = new();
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
    public async Task QuestionBankQuizPublishAttemptAndDailyPracticeLimit_EnforcesSecurityAndScoring()
    {
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("instructor@iamready.local", "Instructor#12345"));
        var instAuth = await instLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // Setup track & course
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Algorithms", "DSA", "Core track")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "CS201", "Data Structures", "Trees & Graphs", 3.0m, 300, 2, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // Instructor creates question with < 3 choices -> 400 BadRequest
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var badQ = await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course!.Id, null, "Too few choices?", QuestionDifficulty.Easy, null,
            [new UpsertChoiceRequest("A", true, 1), new UpsertChoiceRequest("B", false, 2)]));
        Assert.Equal(HttpStatusCode.BadRequest, badQ.StatusCode);

        // Create 2 valid questions (one multi-correct, one single-correct)
        var q1Res = await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course.Id, null, "Which are O(log n) average?", QuestionDifficulty.Medium, "Balanced BST search and Binary Search.",
            [
                new UpsertChoiceRequest("Binary Search", true, 1),
                new UpsertChoiceRequest("Balanced BST Search", true, 2),
                new UpsertChoiceRequest("Bubble Sort", false, 3)
            ]));
        Assert.Equal(HttpStatusCode.Created, q1Res.StatusCode);
        var q1 = await q1Res.Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        // Admin approves question
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{q1!.Id}/approve", null)).StatusCode);

        // Instructor creates Practice quiz; publishing with 0 questions fails 400
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quizRes = await _client.PostAsJsonAsync("/api/quizzes", new UpsertQuizRequest(
            course.Id, "Complexity Practice", QuizKind.Practice, QuestionDifficulty.Medium, 15));
        Assert.Equal(HttpStatusCode.Created, quizRes.StatusCode);
        var quiz = await quizRes.Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);

        var emptyPub = await _client.PostAsync($"/api/quizzes/{quiz!.Id}/publish", null);
        Assert.Equal(HttpStatusCode.BadRequest, emptyPub.StatusCode);

        // Attach question & publish
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(q1.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        // Student enrolls
        var stuLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("student@iamready.local", "Student#12345"));
        var stuAuth = await stuLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));

        // Verify GET /api/quizzes/{id} does NOT expose isCorrect or explanation
        var rawQuizJson = await _client.GetStringAsync($"/api/quizzes/{quiz.Id}");
        Assert.DoesNotContain("isCorrect", rawQuizJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("explanation", rawQuizJson, StringComparison.OrdinalIgnoreCase);

        // Start attempt 1 -> submit correct multi-select answers -> score 100
        var start1 = await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id));
        Assert.Equal(HttpStatusCode.Created, start1.StatusCode);
        var activeAttempt = await start1.Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);

        var correctChoiceIds = q1.Choices.Where(c => c.IsCorrect).Select(c => c.Id).ToList();
        var submit1 = await _client.PostAsJsonAsync($"/api/quiz-attempts/{activeAttempt!.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(q1.Id, correctChoiceIds)]));
        Assert.Equal(HttpStatusCode.OK, submit1.StatusCode);
        var result1 = await submit1.Content.ReadFromJsonAsync<QuizAttemptResultDto>(TestJson.Options);
        Assert.Equal(AttemptStatus.Submitted, result1!.Status);
        Assert.Equal(100.00m, result1.Score);

        // Free plan seed has 3 daily practice attempts: 2 more allowed, 4th blocked with 429
        var s2 = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        await _client.PostAsJsonAsync($"/api/quiz-attempts/{s2!.AttemptId}/submit", new SubmitQuizAttemptRequest([]));

        var s3 = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        await _client.PostAsJsonAsync($"/api/quiz-attempts/{s3!.AttemptId}/submit", new SubmitQuizAttemptRequest([]));

        var s4Blocked = await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id));
        Assert.Equal(HttpStatusCode.TooManyRequests, s4Blocked.StatusCode);
    }

    [Fact]
    public async Task AttemptedQuestionChoiceMutationAndCrossCourseQuizQuestion_EnforcesIntegrity()
    {
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("instructor@iamready.local", "Instructor#12345"));
        var instAuth = await instLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Systems", "SYS", "Systems track")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var courseA = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "SYS101", "OS Basics", "Processes & Threads", 3.0m, 120, 1, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);
        var courseB = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track.Id, "SYS102", "Networks", "TCP/IP", 3.0m, 120, 2, 1, [instAuth.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var qA = await (await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            courseA!.Id, null, "What is a process?", QuestionDifficulty.Easy, "OS execution unit.",
            [
                new UpsertChoiceRequest("Running program instance", true, 1),
                new UpsertChoiceRequest("Network packet", false, 2),
                new UpsertChoiceRequest("CSS selector", false, 3)
            ]))).Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        var qB = await (await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            courseB!.Id, null, "What port is HTTPS?", QuestionDifficulty.Easy, "Port 443.",
            [
                new UpsertChoiceRequest("443", true, 1),
                new UpsertChoiceRequest("22", false, 2),
                new UpsertChoiceRequest("21", false, 3)
            ]))).Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{qA!.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{qB!.Id}/approve", null)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quiz = await (await _client.PostAsJsonAsync("/api/quizzes", new UpsertQuizRequest(
            courseA.Id, "OS Checkpoint", QuizKind.Practice, QuestionDifficulty.Easy, 10)))
            .Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);

        // Cross-course question attachment -> 400 BadRequest
        var crossCourseAttach = await _client.PutAsJsonAsync($"/api/quizzes/{quiz!.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(qB.Id, 1)]));
        Assert.Equal(HttpStatusCode.BadRequest, crossCourseAttach.StatusCode);

        // Attach course-matching question & publish
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(qA.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        // Student submits an attempt referencing qA
        var stuLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("student@iamready.local", "Student#12345"));
        var stuAuth = await stuLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(courseA.Id));

        var start = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        var submit = await _client.PostAsJsonAsync($"/api/quiz-attempts/{start!.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(qA.Id, [qA.Choices.First(c => c.IsCorrect).Id])]));
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);

        // Mutating choices via UpdateQuestion or AddChoice on an attempted question -> 409 Conflict
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var updateAttempted = await _client.PutAsJsonAsync($"/api/questions/{qA.Id}", new UpsertQuestionRequest(
            courseA.Id, null, "What is a process?", QuestionDifficulty.Easy, "Updated explanation",
            [
                new UpsertChoiceRequest("Changed A", true, 1),
                new UpsertChoiceRequest("Changed B", false, 2),
                new UpsertChoiceRequest("Changed C", false, 3)
            ]));
        Assert.Equal(HttpStatusCode.Conflict, updateAttempted.StatusCode);

        var addChoiceAttempted = await _client.PostAsJsonAsync($"/api/questions/{qA.Id}/choices",
            new UpsertChoiceRequest("Extra Choice", false, 4));
        Assert.Equal(HttpStatusCode.Conflict, addChoiceAttempted.StatusCode);
    }
}
