using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Auth;

namespace IAmReady.Tests.Integration;

public class AcademicModuleTests : IAsyncLifetime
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
    public async Task TracksCoursesChaptersAndEnrollment_EnforcesUniqueCodeAndDuplicateEnrollment()
    {
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        // Create track
        var trackRes = await _client.PostAsJsonAsync("/api/tracks",
            new UpsertTrackRequest("Backend Engineering", "Distributed and API engineering", "Core track"));
        Assert.Equal(HttpStatusCode.Created, trackRes.StatusCode);
        var track = await trackRes.Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);

        // Create course
        var courseRes = await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "CS350", "ASP.NET Core APIs", "Clean Architecture REST APIs", 3.0m, 420, 3, 2));
        Assert.Equal(HttpStatusCode.Created, courseRes.StatusCode);
        var course = await courseRes.Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // Duplicate course code -> 409 Conflict
        var dupCourseRes = await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track.Id, "CS350", "Duplicate Code", "Desc", 3.0m, 100, 3, 2));
        Assert.Equal(HttpStatusCode.Conflict, dupCourseRes.StatusCode);

        // Invalid academic year -> 400 BadRequest
        var badYearRes = await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track.Id, "CS351", "Invalid Year", "Desc", 3.0m, 100, 6, 1));
        Assert.Equal(HttpStatusCode.BadRequest, badYearRes.StatusCode);

        // Create chapter
        var chRes = await _client.PostAsJsonAsync("/api/chapters",
            new CreateChapterRequest(course!.Id, 1, "Routing & Middleware"));
        Assert.Equal(HttpStatusCode.Created, chRes.StatusCode);

        // Student joins track and enrolls in course
        var stuLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("student@iamready.local", "Student#12345"));
        var stuAuth = await stuLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);

        var myTracksRes = await _client.PutAsJsonAsync("/api/tracks/my",
            new UpdateStudentTracksRequest([track.Id]));
        Assert.Equal(HttpStatusCode.OK, myTracksRes.StatusCode);

        var enroll1 = await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));
        Assert.Equal(HttpStatusCode.Created, enroll1.StatusCode);

        // Duplicate active enrollment -> 409 Conflict
        var enroll2 = await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));
        Assert.Equal(HttpStatusCode.Conflict, enroll2.StatusCode);

        // Filter courses by code
        var filtered = await _client.GetFromJsonAsync<PagedResult<CourseSummaryDto>>(
            "/api/courses?code=CS350", TestJson.Options);
        Assert.Single(filtered!.Items);
        Assert.True(filtered.Items[0].IsEnrolled);
    }

    [Fact]
    public async Task ConcurrentEnroll_AllowsSingleCreationAndReturnsConflictForOthers()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("RaceTrack", "Concurrency", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "RACE101", "Race Course", "Desc", 3.0m, 100, 1, 1)))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Race", "Enroll", "race.enroll@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        var stuAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);

        var tasks = Enumerable.Range(0, 4).Select(_ =>
            _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course!.Id)));
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, r => Assert.NotEqual(HttpStatusCode.InternalServerError, r.StatusCode));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }
}
