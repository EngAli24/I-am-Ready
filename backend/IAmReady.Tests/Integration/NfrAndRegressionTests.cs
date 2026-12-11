using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Advertisements;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Content;
using IAmReady.Application.Features.Practical;
using IAmReady.Domain.Enums;
using Xunit.Abstractions;

namespace IAmReady.Tests.Integration;

public class NfrAndRegressionTests : IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory = new();
    private readonly ITestOutputHelper _output;
    private HttpClient _client = null!;

    public NfrAndRegressionTests(ITestOutputHelper output)
    {
        _output = output;
    }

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
    public async Task ConfirmedGapFixes_EnforceIntegrityValidationAndUrlSafety()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var stuAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("student@iamready.local", "Student#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Security Track", "SEC", "Core track")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var courseA = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "SEC101", "AppSec I", "Validation", 3.0m, 120, 1, 1, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);
        var courseB = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track.Id, "SEC102", "AppSec II", "Hardening", 3.0m, 120, 2, 1, [instAuth.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // 1. AssignInstructors rejects Student user ID with 400 BadRequest instead of FK error or invalid role assignment
        var badAssign = await _client.PutAsJsonAsync($"/api/courses/{courseA!.Id}/instructors",
            new AssignInstructorsRequest([stuAuth!.User.Id]));
        Assert.Equal(HttpStatusCode.BadRequest, badAssign.StatusCode);

        // 2. Advertisement campaign rejects javascript: TargetUrl
        var badCampaign = await _client.PostAsJsonAsync("/api/advertisements/campaigns",
            new UpsertAdCampaignRequest(track.Id, "Unsafe Link", "Desc", "javascript:alert(1)",
                AdCampaignStatus.Active, DateTime.UtcNow.AddMinutes(-5), DateTime.UtcNow.AddDays(5)));
        Assert.Equal(HttpStatusCode.BadRequest, badCampaign.StatusCode);

        // 3. Updating external Material URL rejects non-HTTP/HTTPS schemes
        using var matForm = new MultipartFormDataContent();
        matForm.Add(new StringContent(courseA.Id.ToString()), "courseId");
        matForm.Add(new StringContent("Docs Link"), "title");
        matForm.Add(new StringContent(MaterialType.Reference.ToString()), "type");
        matForm.Add(new StringContent(MaterialAccessLevel.Free.ToString()), "accessLevel");
        matForm.Add(new StringContent("https://example.org/docs"), "externalUrl");
        var createdMat = await (await _client.PostAsync("/api/materials", matForm))
            .Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options);

        var badMatUpdate = await _client.PutAsJsonAsync($"/api/materials/{createdMat!.Id}",
            new UpdateMaterialRequest("Docs Link", null, MaterialType.Reference, MaterialAccessLevel.Free, "javascript:alert(1)", null));
        Assert.Equal(HttpStatusCode.BadRequest, badMatUpdate.StatusCode);

        // 4. Choice update/delete blocked (409) once AttemptAnswers exist + Quiz move blocked (409) when questions attached
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var question = await (await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            courseA.Id, null, "Which header mitigates MIME sniffing?", QuestionDifficulty.Easy, "X-Content-Type-Options: nosniff.",
            [
                new UpsertChoiceRequest("X-Content-Type-Options: nosniff", true, 1),
                new UpsertChoiceRequest("X-Powered-By", false, 2),
                new UpsertChoiceRequest("Server: IIS", false, 3),
                new UpsertChoiceRequest("Accept-Ranges: bytes", false, 4)
            ]))).Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/questions/{question!.Id}/approve", null)).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var quiz = await (await _client.PostAsJsonAsync("/api/quizzes",
            new UpsertQuizRequest(courseA.Id, "Headers Quiz", QuizKind.Practice, QuestionDifficulty.Easy, 10)))
            .Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);

        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/quizzes/{quiz!.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(question.Id, 1)]))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync($"/api/quizzes/{quiz.Id}/publish", null)).StatusCode);

        // Moving quiz with attached questions to Course B -> 409 Conflict
        var moveQuizRes = await _client.PutAsJsonAsync($"/api/quizzes/{quiz.Id}",
            new UpsertQuizRequest(courseB!.Id, "Moved Quiz", QuizKind.Practice, QuestionDifficulty.Easy, 10));
        Assert.Equal(HttpStatusCode.Conflict, moveQuizRes.StatusCode);

        // Student attempts the quiz
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(courseA.Id))).StatusCode);
        var attempt = await (await _client.PostAsJsonAsync("/api/quiz-attempts/start", new StartQuizAttemptRequest(quiz.Id)))
            .Content.ReadFromJsonAsync<ActiveQuizAttemptDto>(TestJson.Options);
        var correctChoice = question.Choices.First(c => c.IsCorrect);
        var wrongChoice = question.Choices.First(c => !c.IsCorrect);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync($"/api/quiz-attempts/{attempt!.AttemptId}/submit",
            new SubmitQuizAttemptRequest([new AttemptQuestionAnswerInput(question.Id, [correctChoice.Id])]))).StatusCode);

        // Updating or deleting choices on attempted question -> 409 Conflict (no SQL 500 FK crash)
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var updateChoiceRes = await _client.PutAsJsonAsync($"/api/choices/{correctChoice.Id}",
            new UpsertChoiceRequest("Modified choice", false, 1));
        Assert.Equal(HttpStatusCode.Conflict, updateChoiceRes.StatusCode);

        var deleteChoiceRes = await _client.DeleteAsync($"/api/choices/{wrongChoice.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteChoiceRes.StatusCode);
    }

    [Fact]
    public async Task Nfr_PerformancePaginationLargeFileConcurrencyAndAvailability_MeetMeasurableThresholds()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var stuAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("student@iamready.local", "Student#12345")))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // 1. Pagination bounds & dataset slicing
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Performance Track", "Perf", "Core track")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);

        var createdCourses = new List<CourseDetailDto>();
        for (var i = 1; i <= 5; i++)
        {
            var c = await (await _client.PostAsJsonAsync("/api/courses",
                new UpsertCourseRequest(track!.Id, $"PRF{100 + i}", $"Perf Course {i}", "Dataset test", 3.0m, 120, 1, 1, [instAuth!.User.Id])))
                .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);
            createdCourses.Add(c!);
        }

        var page1 = await _client.GetFromJsonAsync<PagedResult<CourseSummaryDto>>("/api/courses?page=1&pageSize=2", TestJson.Options);
        var page2 = await _client.GetFromJsonAsync<PagedResult<CourseSummaryDto>>("/api/courses?page=2&pageSize=2", TestJson.Options);
        var capped = await _client.GetFromJsonAsync<PagedResult<CourseSummaryDto>>("/api/courses?page=1&pageSize=5000", TestJson.Options);

        Assert.Equal(2, page1!.Items.Count);
        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(3, page1.TotalPages);
        Assert.NotEqual(page1.Items[0].Id, page2!.Items[0].Id);
        Assert.Equal(100, capped!.PageSize); // MaxPageSize hard cap

        // 2. Large valid PDF file upload (~2.5 MB) + streamed download + oversized submission rejection
        var pdfBytes = new byte[2_500_000];
        Encoding.ASCII.GetBytes("%PDF-1.4\n%LargeStreamTest\n").CopyTo(pdfBytes, 0);

        using var largeForm = new MultipartFormDataContent();
        largeForm.Add(new StringContent(createdCourses[0].Id.ToString()), "courseId");
        largeForm.Add(new StringContent("Large Reference Deck"), "title");
        largeForm.Add(new StringContent(MaterialType.Reference.ToString()), "type");
        largeForm.Add(new StringContent(MaterialAccessLevel.Free.ToString()), "accessLevel");
        var pdfContent = new ByteArrayContent(pdfBytes);
        pdfContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        largeForm.Add(pdfContent, "file", "large-deck.pdf");

        var swLarge = Stopwatch.StartNew();
        var largeUpRes = await _client.PostAsync("/api/materials", largeForm);
        swLarge.Stop();
        Assert.Equal(HttpStatusCode.Created, largeUpRes.StatusCode);
        var uploadedMat = await largeUpRes.Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options);
        Assert.Equal(2_500_000, uploadedMat!.FileSizeBytes);

        var largeDownRes = await _client.GetAsync($"/api/materials/{uploadedMat.Id}/download");
        Assert.Equal(HttpStatusCode.OK, largeDownRes.StatusCode);
        Assert.True(largeDownRes.Headers.TryGetValues("X-Content-Type-Options", out var nosniff) && nosniff.Contains("nosniff"));
        var downloadedBytes = await largeDownRes.Content.ReadAsByteArrayAsync();
        Assert.Equal(2_500_000, downloadedBytes.Length);

        // Oversized code submission (> 1 MB limit in StorageOptions) -> rejected cleanly
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth!.AccessToken);
        var exercise = await (await _client.PostAsJsonAsync("/api/exercises",
            new UpsertExerciseRequest(createdCourses[0].Id, "Concurrent Queue", "Implement FIFO", "No leaks", "C#", "// starter")))
            .Content.ReadFromJsonAsync<ExerciseDto>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(createdCourses[0].Id))).StatusCode);

        var oversizedZip = new byte[1_200_000];
        oversizedZip[0] = 0x50;
        oversizedZip[1] = 0x4B;
        using var oversizedSubForm = new MultipartFormDataContent();
        oversizedSubForm.Add(new StringContent(exercise!.Id.ToString()), "exerciseId");
        oversizedSubForm.Add(new StringContent("C#"), "language");
        var zipPart = new ByteArrayContent(oversizedZip);
        zipPart.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        oversizedSubForm.Add(zipPart, "file", "too-big.zip");
        var oversizedRes = await _client.PostAsync("/api/submissions", oversizedSubForm);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedRes.StatusCode);

        // 3. Concurrent submissions for same student+exercise preserve unique attempt numbers without 500 errors
        var subTasks = Enumerable.Range(1, 4).Select(async i =>
        {
            using var cli = _factory.CreateClient();
            cli.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
            using var f = new MultipartFormDataContent();
            f.Add(new StringContent(exercise.Id.ToString()), "exerciseId");
            f.Add(new StringContent("C#"), "language");
            f.Add(new StringContent($"// concurrent attempt {i}"), "sourceCode");
            return await cli.PostAsync("/api/submissions", f);
        });
        var subResponses = await Task.WhenAll(subTasks);
        Assert.All(subResponses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var createdSubs = new List<SubmissionDetailDto>();
        foreach (var r in subResponses)
            createdSubs.Add((await r.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestJson.Options))!);
        Assert.Equal([1, 2, 3, 4], createdSubs.Select(s => s.AttemptNumber).OrderBy(n => n).ToArray());

        // 4. Parallel load latency benchmark (25 concurrent read requests)
        var swLoad = Stopwatch.StartNew();
        var readTasks = Enumerable.Range(0, 25).Select(async idx =>
        {
            using var cli = _factory.CreateClient();
            cli.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
            var endpoint = (idx % 3) switch
            {
                0 => "/api/courses?pageSize=20",
                1 => "/api/materials?pageSize=20",
                _ => "/api/dashboards/student"
            };
            return await cli.GetAsync(endpoint);
        });
        var readResponses = await Task.WhenAll(readTasks);
        swLoad.Stop();
        Assert.All(readResponses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.True(swLoad.ElapsedMilliseconds < 15_000, $"25 concurrent reads took too long: {swLoad.ElapsedMilliseconds}ms");

        // 5. Availability / graceful failure recovery & correlation headers
        var healthRes = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthRes.StatusCode);

        var notFoundRes = await _client.GetAsync($"/api/courses/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, notFoundRes.StatusCode);
        Assert.True(notFoundRes.Headers.Contains("X-Correlation-Id"));
        var errBody = await notFoundRes.Content.ReadAsStringAsync();
        Assert.Contains("Not Found", errBody);
        Assert.DoesNotContain("System.Exception", errBody);

        _output.WriteLine($"NFR Metrics -> Large 2.5MB upload: {swLarge.ElapsedMilliseconds}ms; 25 concurrent reads: {swLoad.ElapsedMilliseconds}ms");
    }
}
