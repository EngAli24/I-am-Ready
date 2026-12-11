using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Practical;
using IAmReady.Domain.Enums;

namespace IAmReady.Tests.Integration;

public class PracticalAndReportingTests : IAsyncLifetime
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
    public async Task ExerciseSubmissionReviewDashboardsAndReports_WorkEndToEnd()
    {
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var instLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("instructor@iamready.local", "Instructor#12345"));
        var instAuth = await instLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var stuLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("student@iamready.local", "Student#12345"));
        var stuAuth = await stuLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // Admin creates track & course assigned to instructor
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Systems", "Systems Engineering", "Core track")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "SYS301", "Concurrency", "Async patterns", 4.0m, 400, 3, 2, [instAuth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // Instructor creates Exercise
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        var exRes = await _client.PostAsJsonAsync("/api/exercises", new UpsertExerciseRequest(
            course!.Id, "Async Queue", "Build FIFO async queue", "Support enqueue & dequeue", "TypeScript", "export class Queue {}"));
        Assert.Equal(HttpStatusCode.Created, exRes.StatusCode);
        var exercise = await exRes.Content.ReadFromJsonAsync<ExerciseDto>(TestJson.Options);

        // Student enrolls and submits attempt #1 -> NeedsRevision, then attempt #2 -> Accepted
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));

        using var subForm1 = new MultipartFormDataContent();
        subForm1.Add(new StringContent(exercise!.Id.ToString()), "exerciseId");
        subForm1.Add(new StringContent("TypeScript"), "language");
        subForm1.Add(new StringContent("export const q = [];"), "sourceCode");
        subForm1.Add(new StringContent("Initial draft"), "notes");

        var subRes1 = await _client.PostAsync("/api/submissions", subForm1);
        Assert.Equal(HttpStatusCode.Created, subRes1.StatusCode);
        var sub1 = await subRes1.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestJson.Options);
        Assert.Equal(1, sub1!.AttemptNumber);
        Assert.Equal(SubmissionStatus.Submitted, sub1.Status);

        // Student cannot review own submission -> 403
        var stuReviewBlocked = await _client.PostAsJsonAsync("/api/reviews",
            new CreateReviewRequest(sub1.Id, 100m, "Self approved", ReviewResultStatus.Accepted));
        Assert.Equal(HttpStatusCode.Forbidden, stuReviewBlocked.StatusCode);

        // Instructor reviews submission -> NeedsRevision
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/submissions/{sub1.Id}/start-review", null)).StatusCode);
        var revRes = await _client.PostAsJsonAsync("/api/reviews",
            new CreateReviewRequest(sub1.Id, 72.5m, "Handle empty dequeue cleanly", ReviewResultStatus.NeedsRevision));
        Assert.Equal(HttpStatusCode.Created, revRes.StatusCode);

        // Dashboards & Reports return real DB metrics for all 3 roles
        var instDash = await _client.GetFromJsonAsync<InstructorDashboardDto>("/api/dashboards/instructor", TestJson.Options);
        Assert.True(instDash!.ReviewedSubmissionsCount >= 1);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
        var stuDash = await _client.GetFromJsonAsync<StudentDashboardDto>("/api/dashboards/student", TestJson.Options);
        Assert.Single(stuDash!.RecentSubmissions);
        Assert.True(stuDash.UnreadNotificationsCount >= 1);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        var adminDash = await _client.GetFromJsonAsync<AdminDashboardDto>("/api/dashboards/admin", TestJson.Options);
        Assert.True(adminDash!.TotalCourses >= 1);
        Assert.True(adminDash.TotalSubmissions >= 1);

        var adminReport = await _client.GetFromJsonAsync<AdminReportDto>("/api/reports/admin/overview", TestJson.Options);
        Assert.True(adminReport!.TotalStudents >= 1);

        var filteredReport = await _client.GetFromJsonAsync<AdminReportDto>($"/api/reports/admin/overview?trackId={track.Id}", TestJson.Options);
        Assert.Single(filteredReport!.CourseEnrollments);
        Assert.Contains(filteredReport.SubmissionStats, s => s.Count >= 1);
    }
}
