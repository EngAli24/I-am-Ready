using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using IAmReady.Application.Common.Options;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Assessment;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Application.Features.Practical;
using IAmReady.Application.Features.Users;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Persistence;
using IAmReady.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace IAmReady.Tests.Security;

public class JwtConfigurationSecurityTests
{
    private sealed class FakeHostEnvironment(string envName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = envName;
        public string ApplicationName { get; set; } = "IAmReady.API";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Theory]
    [InlineData("")]
    [InlineData("short-key")]
    [InlineData("CHANGE_ME_DEV_ONLY_MIN_32_CHARS_SIGNING_KEY_123456")]
    [InlineData("LOCAL_DEV_ONLY_MIN_32_CHARS_DO_NOT_USE_IN_PROD_987654")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void ProductionStartup_RejectsMissingShortDefaultOrLowEntropyJwtKey(string badKey)
    {
        var opts = new JwtOptions { SigningKey = badKey, Issuer = "IAmReady.API", Audience = "IAmReady.Web" };
        Assert.Throws<InvalidOperationException>(() =>
            IAmReady.API.Security.JwtConfigurationValidator.Validate(opts, new FakeHostEnvironment(Environments.Production)));
    }

    [Fact]
    public void ProductionStartup_AcceptsHighEntropySecret()
    {
        var opts = new JwtOptions
        {
            SigningKey = "P9#xL2!vQ8$mR4@tW7^kY1&zN5*bF3+cH6=dJ0_sA",
            Issuer = "IAmReady.API",
            Audience = "IAmReady.Web"
        };
        IAmReady.API.Security.JwtConfigurationValidator.Validate(opts, new FakeHostEnvironment(Environments.Production));
    }
}

public class AuthorizationAndIsolationRegressionTests : IAsyncLifetime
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
    public async Task CrossSiteOriginOnCookieRefreshAndLogout_IsBlockedForCsrf()
    {
        using var c = _factory.CreateClient(new() { HandleCookies = false });
        var reg = await c.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Csrf", "Tester", "csrf@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var cookie = reg.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("iamready_refresh=")).Split(';')[0];

        var refreshMsg = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshMsg.Headers.Add("Cookie", cookie);
        refreshMsg.Headers.Add("Origin", "https://evil-attacker.example");
        var refreshRes = await c.SendAsync(refreshMsg);
        Assert.Equal(HttpStatusCode.Forbidden, refreshRes.StatusCode);

        var logoutMsg = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logoutMsg.Headers.Add("Cookie", cookie);
        logoutMsg.Headers.Add("Origin", "https://evil-attacker.example");
        var logoutRes = await c.SendAsync(logoutMsg);
        Assert.Equal(HttpStatusCode.Forbidden, logoutRes.StatusCode);
    }

    [Fact]
    public async Task HorizontalAndVerticalIdor_AndExpiredSubscriptionAccess_AreBlocked()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var inst1Auth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("instructor@iamready.local", "Instructor#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var stu1Auth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("student@iamready.local", "Student#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // Admin creates second instructor & second student
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var inst2Res = await _client.PostAsJsonAsync("/api/users",
            new CreateUserRequest("Dr. Second", "Instructor", "inst2@test.edu", "StrongPass#2026", UserRole.Instructor, null, "CS", null, null));
        var inst2 = await inst2Res.Content.ReadFromJsonAsync<UserDetailDto>(TestJson.Options);
        var inst2Auth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("inst2@test.edu", "StrongPass#2026"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        using var stu2Client = _factory.CreateClient(new() { HandleCookies = true });
        var stu2Auth = await (await stu2Client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Other", "Student", "stu2@test.edu", "StrongPass#2026", null, "CS", 2, 1)))
            .Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        stu2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu2Auth!.AccessToken);

        // Admin creates Track + Course assigned ONLY to Instructor 1
        var track = await (await _client.PostAsJsonAsync("/api/tracks",
            new UpsertTrackRequest("Sec Isolation", "Track", "Core"))).Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "ISO501", "Isolation Course", "Desc", 3, 200, 3, 1, [inst1Auth!.User.Id])))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // Instructor 1 creates Draft question, Unpublished quiz, Pending Premium material, and Exercise
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", inst1Auth.AccessToken);
        var qRes = await _client.PostAsJsonAsync("/api/questions", new UpsertQuestionRequest(
            course!.Id, null, "Secret quiz question?", QuestionDifficulty.Medium, "Exp",
            [
                new UpsertChoiceRequest("Choice A", true, 1),
                new UpsertChoiceRequest("Choice B", false, 2),
                new UpsertChoiceRequest("Choice C", false, 3)
            ]));
        var question = await qRes.Content.ReadFromJsonAsync<QuestionDetailDto>(TestJson.Options);

        var quizRes = await _client.PostAsJsonAsync("/api/quizzes", new UpsertQuizRequest(
            course.Id, "Unpublished Private Quiz", QuizKind.Practice, QuestionDifficulty.Easy, 15));
        var draftQuiz = await quizRes.Content.ReadFromJsonAsync<QuizDetailDto>(TestJson.Options);

        var pdfBytes = "%PDF-1.4\npremium"u8.ToArray();
        MaterialDto pendingMat;
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new StringContent(course.Id.ToString()), "courseId");
            form.Add(new StringContent("Premium Spec Sheet"), "title");
            form.Add(new StringContent("Reference"), "type");
            form.Add(new StringContent("Premium"), "accessLevel");
            var byteContent = new ByteArrayContent(pdfBytes);
            byteContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(byteContent, "file", "spec.pdf");
            pendingMat = (await (await _client.PostAsync("/api/materials", form)).Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options))!;
        }

        var ex = await (await _client.PostAsJsonAsync("/api/exercises", new UpsertExerciseRequest(
            course.Id, "Auth Ex", "Build auth", "Req", "C#", "// code")))
            .Content.ReadFromJsonAsync<ExerciseDto>(TestJson.Options);

        // Instructor 2 CANNOT read Instructor 1's draft quiz, pending material, question, or modify course
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", inst2Auth!.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/quizzes/{draftQuiz!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/materials/{pendingMat.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/questions/{question!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PutAsJsonAsync($"/api/courses/{course.Id}",
            new UpsertCourseRequest(track.Id, "ISO501", "Hijacked", "Desc", 3, 200, 3, 1, null))).StatusCode);

        // Admin approves Question & Material, publishes Quiz; Student 1 enrolls & submits code
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        await _client.PatchAsync($"/api/questions/{question.Id}/approve", null);
        await _client.PatchAsync($"/api/materials/{pendingMat.Id}/approve", null);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", inst1Auth.AccessToken);
        await _client.PutAsJsonAsync($"/api/quizzes/{draftQuiz.Id}/questions",
            new SetQuizQuestionsRequest([new QuizQuestionOrderItem(question.Id, 1)]));
        await _client.PostAsync($"/api/quizzes/{draftQuiz.Id}/publish", null);

        // Student 1 enrolls and submits Exercise
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu1Auth!.AccessToken);
        await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));

        using (var subForm = new MultipartFormDataContent())
        {
            subForm.Add(new StringContent(ex!.Id.ToString()), "exerciseId");
            subForm.Add(new StringContent("C#"), "language");
            subForm.Add(new StringContent("Console.WriteLine(42);"), "sourceCode");
            var subRes = await _client.PostAsync("/api/submissions", subForm);
            Assert.Equal(HttpStatusCode.Created, subRes.StatusCode);
            var sub = await subRes.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestJson.Options);

            // Student 2 CANNOT access Student 1's submission, profile, unenrolled quiz detail, OR unenrolled exercise
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.GetAsync($"/api/submissions/{sub!.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.GetAsync($"/api/users/{stu1Auth.User.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.GetAsync($"/api/quizzes/{draftQuiz.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.GetAsync($"/api/exercises/{ex.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.GetAsync($"/api/exercises?courseId={course.Id}")).StatusCode);
            var stu2Exercises = await stu2Client.GetFromJsonAsync<IAmReady.Application.Common.Models.PagedResult<ExerciseDto>>("/api/exercises", TestJson.Options);
            Assert.DoesNotContain(stu2Exercises!.Items, item => item.Id == ex.Id);

            // Enrolled Student 1 CAN read the exercise
            var stu1ExRes = await _client.SendAsync(new HttpRequestMessage(HttpMethod.Get, $"/api/exercises/{ex.Id}")
            {
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", stu1Auth.AccessToken) }
            });
            Assert.Equal(HttpStatusCode.OK, stu1ExRes.StatusCode);

            // Unsubscribed Student 2 CANNOT track completion on Premium material
            Assert.Equal(HttpStatusCode.Forbidden, (await stu2Client.PutAsJsonAsync(
                $"/api/progress/materials/{pendingMat.Id}/complete",
                new ToggleStateRequest(true))).StatusCode);

            // Instructor 2 cannot read unassigned course exercise, review submission, or notify unenrolled/unassigned student
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", inst2Auth.AccessToken);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/exercises/{ex.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"/api/exercises?courseId={course.Id}")).StatusCode);
            var inst2Exercises = await _client.GetFromJsonAsync<IAmReady.Application.Common.Models.PagedResult<ExerciseDto>>("/api/exercises", TestJson.Options);
            Assert.DoesNotContain(inst2Exercises!.Items, item => item.Id == ex.Id);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/reviews",
                new CreateReviewRequest(sub.Id, 100m, "Bad actor", ReviewResultStatus.Accepted))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/notifications",
                new CreateNotificationRequest(stu1Auth.User.Id, "System", "Spoof", "Not your student"))).StatusCode);
        }

        // Expired Premium subscription in DB must NOT allow Premium material download
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var proPlan = await db.Plans.FirstAsync(p => p.Tier == PlanTier.Premium);
            var actives = await db.Subscriptions.Where(s => s.StudentId == stu1Auth.User.Id && s.Status == SubscriptionStatus.Active).ToListAsync();
            foreach (var a in actives) a.Cancel(DateTime.UtcNow, false);
            await db.SaveChangesAsync();

            db.Subscriptions.Add(new IAmReady.Domain.Entities.Commercial.Subscription
            {
                StudentId = stu1Auth.User.Id,
                PlanId = proPlan.Id,
                StartDateUtc = DateTime.UtcNow.AddDays(-35),
                EndDateUtc = DateTime.UtcNow.AddDays(-5),
                Status = SubscriptionStatus.Active, // Even if not swept to Expired yet, EndDateUtc <= UtcNow
                CreatedAtUtc = DateTime.UtcNow.AddDays(-35)
            });
            await db.SaveChangesAsync();
        }

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu1Auth.AccessToken);
        var expiredDownloadRes = await _client.GetAsync($"/api/materials/{pendingMat.Id}/download");
        Assert.Equal(HttpStatusCode.Forbidden, expiredDownloadRes.StatusCode);

        // Download headers test on a Free material created by Admin
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        MaterialDto freeMat;
        using (var freeForm = new MultipartFormDataContent())
        {
            freeForm.Add(new StringContent(course.Id.ToString()), "courseId");
            freeForm.Add(new StringContent("Public Syllabus"), "title");
            freeForm.Add(new StringContent("Syllabus"), "type");
            freeForm.Add(new StringContent("Free"), "accessLevel");
            var byteContent = new ByteArrayContent(pdfBytes);
            byteContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            freeForm.Add(byteContent, "file", "syllabus.pdf");
            freeMat = (await (await _client.PostAsync("/api/materials", freeForm)).Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options))!;
        }

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stu1Auth.AccessToken);
        var freeDl = await _client.GetAsync($"/api/materials/{freeMat.Id}/download");
        Assert.Equal(HttpStatusCode.OK, freeDl.StatusCode);
        Assert.True(freeDl.Headers.TryGetValues("X-Content-Type-Options", out var nosniff));
        Assert.Contains("nosniff", nosniff);
    }

    [Fact]
    public async Task ConcurrentRefreshRotation_AllowsSingleWinnerAndRevokesReuse()
    {
        using var c = _factory.CreateClient(new() { HandleCookies = false });
        var reg = await c.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Race", "Refresh", "race.refresh@test.edu", "StrongPass#2026", null, "CS", 2, 1));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var cookie = reg.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("iamready_refresh=")).Split(';')[0];

        var tasks = Enumerable.Range(0, 4).Select(async _ =>
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
            req.Headers.Add("Cookie", cookie);
            return await c.SendAsync(req);
        });
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, r => Assert.NotEqual(HttpStatusCode.InternalServerError, r.StatusCode));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));

        // Reusing the rotated token afterwards is also rejected
        using var replay = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replay.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.SendAsync(replay)).StatusCode);
    }

    [Fact]
    public async Task RoleChange_ImmediatelyRejectsStaleAccessTokenAndRevokesRefreshTokens()
    {
        using var stuClient = _factory.CreateClient(new() { HandleCookies = false });
        var reg = await stuClient.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Role", "Flip", "role.flip@test.edu", "StrongPass#2026", null, "CS", 2, 1));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var stuAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        var refreshCookie = reg.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("iamready_refresh=")).Split(';')[0];

        stuClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await stuClient.GetAsync("/api/auth/me")).StatusCode);

        // Admin promotes student -> Instructor
        using var adminClient = _factory.CreateClient();
        var adminAuth = await (await adminClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var roleRes = await adminClient.PutAsJsonAsync($"/api/users/{stuAuth.User.Id}/role",
            new UpdateUserRoleRequest(UserRole.Instructor));
        Assert.Equal(HttpStatusCode.OK, roleRes.StatusCode);

        // Stale Student JWT is immediately rejected on authenticated endpoints
        var staleMe = await stuClient.GetAsync("/api/auth/me");
        Assert.True(staleMe.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);

        // Old refresh token was revoked during role change
        using var refreshMsg = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshMsg.Headers.Add("Cookie", refreshCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stuClient.SendAsync(refreshMsg)).StatusCode);
    }
}
