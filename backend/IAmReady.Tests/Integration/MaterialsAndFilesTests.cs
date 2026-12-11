using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using IAmReady.Application.Common.Models;
using IAmReady.Application.Features.Academic;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Commercial;
using IAmReady.Application.Features.Content;
using IAmReady.Domain.Enums;

namespace IAmReady.Tests.Integration;

public class MaterialsAndFilesTests : IAsyncLifetime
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
    public async Task MaterialUploadApprovalDownloadAndProgress_EnforcesSecurityAndAccessLevels()
    {
        // Admin creates Track + Course and assigns seeded instructor
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@iamready.local", "Admin#12345"));
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        var instLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("instructor@iamready.local", "Instructor#12345"));
        var instAuth = await instLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var trackRes = await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("Security Track", "AppSec", "Core track"));
        var track = await trackRes.Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);

        var courseRes = await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "SEC401", "Application Security", "Secure coding", 3.0m, 300, 4, 1, [instAuth!.User.Id]));
        var course = await courseRes.Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        // Instructor uploads invalid executable extension -> 400 BadRequest
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", instAuth.AccessToken);
        using (var badForm = new MultipartFormDataContent())
        {
            badForm.Add(new StringContent(course!.Id.ToString()), "courseId");
            badForm.Add(new StringContent("Malicious Script"), "title");
            badForm.Add(new StringContent("Reference"), "type");
            badForm.Add(new StringContent("Free"), "accessLevel");
            badForm.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("echo hi")), "file", "payload.exe");

            var badRes = await _client.PostAsync("/api/materials", badForm);
            Assert.Equal(HttpStatusCode.BadRequest, badRes.StatusCode);
        }

        // Instructor creates Tag & uploads valid PDF (Free) + valid PDF (Premium) -> Pending
        var tagRes = await _client.PostAsJsonAsync("/api/tags", new UpsertTagRequest("OWASP"));
        Assert.Equal(HttpStatusCode.Created, tagRes.StatusCode);
        var tag = await tagRes.Content.ReadFromJsonAsync<TagDto>(TestJson.Options);

        var pdfBytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A }; // %PDF-1.4\n

        MaterialDto freeMat;
        using (var freeForm = new MultipartFormDataContent())
        {
            freeForm.Add(new StringContent(course!.Id.ToString()), "courseId");
            freeForm.Add(new StringContent("OWASP Top 10 Slides"), "title");
            freeForm.Add(new StringContent("Lecture"), "type");
            freeForm.Add(new StringContent("Free"), "accessLevel");
            freeForm.Add(new StringContent(tag!.Id.ToString()), "tagIds");
            freeForm.Add(new ByteArrayContent(pdfBytes), "file", "owasp.pdf");

            var up1 = await _client.PostAsync("/api/materials", freeForm);
            Assert.Equal(HttpStatusCode.Created, up1.StatusCode);
            freeMat = (await up1.Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options))!;
            Assert.Equal(MaterialStatus.Pending, freeMat.Status);
        }

        MaterialDto premiumMat;
        using (var proForm = new MultipartFormDataContent())
        {
            proForm.Add(new StringContent(course.Id.ToString()), "courseId");
            proForm.Add(new StringContent("Penetration Testing Lab Guide"), "title");
            proForm.Add(new StringContent("CodeTemplate"), "type");
            proForm.Add(new StringContent("Premium"), "accessLevel");
            proForm.Add(new ByteArrayContent(pdfBytes), "file", "pentest.pdf");

            var up2 = await _client.PostAsync("/api/materials", proForm);
            Assert.Equal(HttpStatusCode.Created, up2.StatusCode);
            premiumMat = (await up2.Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options))!;
        }

        // Student cannot download Pending material (403/404)
        var stuLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("student@iamready.local", "Student#12345"));
        var stuAuth = await stuLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);

        var pendingDl = await _client.GetAsync($"/api/materials/{freeMat.Id}/download");
        Assert.Equal(HttpStatusCode.Forbidden, pendingDl.StatusCode);

        // Admin approves both materials
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/materials/{freeMat.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PatchAsync($"/api/materials/{premiumMat.Id}/approve", null)).StatusCode);

        // Free student can download Free material, bookmark & complete it, and filter by Tag
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth.AccessToken);
        var freeDl = await _client.GetAsync($"/api/materials/{freeMat.Id}/download");
        Assert.Equal(HttpStatusCode.OK, freeDl.StatusCode);

        // Free student is blocked 403 from Premium material
        var proDlBlocked = await _client.GetAsync($"/api/materials/{premiumMat.Id}/download");
        Assert.Equal(HttpStatusCode.Forbidden, proDlBlocked.StatusCode);

        // Bookmark & Complete
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/progress/materials/{freeMat.Id}/bookmark", new ToggleStateRequest(true))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"/api/progress/materials/{freeMat.Id}/complete", new ToggleStateRequest(true))).StatusCode);

        var byTag = await _client.GetFromJsonAsync<PagedResult<MaterialDto>>($"/api/materials?tagIds={tag!.Id}", TestJson.Options);
        Assert.Single(byTag!.Items);
        Assert.True(byTag.Items[0].IsBookmarked);
        Assert.True(byTag.Items[0].IsCompleted);

        // Course progress reflects completed material (normalized when no quizzes/exercises exist -> 1/2 = 50%)
        var prog = await _client.GetFromJsonAsync<CourseProgressDto>($"/api/progress/courses/{course.Id}", TestJson.Options);
        Assert.Equal(50.0m, prog!.OverallPercent);
    }

    [Fact]
    public async Task PremiumMaterialExternalUrl_IsRedactedForFreeStudent_AndVisibleAfterUpgrade()
    {
        var adminAuth = await (await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"))).Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);

        var track = await (await _client.PostAsJsonAsync("/api/tracks", new UpsertTrackRequest("ExtTrack", "External URL", "Core")))
            .Content.ReadFromJsonAsync<TrackDetailDto>(TestJson.Options);
        var course = await (await _client.PostAsJsonAsync("/api/courses",
            new UpsertCourseRequest(track!.Id, "EXT101", "External Material", "URL redaction", 3.0m, 120, 1, 1)))
            .Content.ReadFromJsonAsync<CourseDetailDto>(TestJson.Options);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(course!.Id.ToString()), "courseId");
        form.Add(new StringContent("Premium Secret Link"), "title");
        form.Add(new StringContent("Reference"), "type");
        form.Add(new StringContent("Premium"), "accessLevel");
        form.Add(new StringContent("https://premium-vault.example/secret"), "externalUrl");
        var created = await (await _client.PostAsync("/api/materials", form)).Content.ReadFromJsonAsync<MaterialDto>(TestJson.Options);
        await _client.PatchAsync($"/api/materials/{created!.Id}/approve", null);

        var reg = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Url", "Free", "url.free@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        var stuAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", stuAuth!.AccessToken);
        await _client.PostAsJsonAsync("/api/enrollments", new EnrollCourseRequest(course.Id));

        var freeList = await _client.GetFromJsonAsync<PagedResult<MaterialDto>>($"/api/materials?courseId={course.Id}", TestJson.Options);
        Assert.Single(freeList!.Items);
        Assert.Null(freeList.Items[0].ExternalUrl);

        // Upgrade via SandboxSimulator
        var plans = await _client.GetFromJsonAsync<List<PlanDto>>("/api/plans", TestJson.Options);
        var premium = plans!.Single(p => p.Tier == PlanTier.Premium);
        var checkout = await (await _client.PostAsJsonAsync("/api/subscriptions/upgrade",
            new SubscribeRequest(premium.Id, "SandboxSimulator"))).Content.ReadFromJsonAsync<SubscriptionCheckoutDto>(TestJson.Options);
        await _client.PostAsJsonAsync($"/api/payments/{checkout!.Payment.Id}/sandbox-confirm",
            new SandboxConfirmPaymentRequest(PaymentStatus.Paid));

        var paidList = await _client.GetFromJsonAsync<PagedResult<MaterialDto>>($"/api/materials?courseId={course.Id}", TestJson.Options);
        Assert.Single(paidList!.Items);
        Assert.Equal("https://premium-vault.example/secret", paidList.Items[0].ExternalUrl);
    }
}
