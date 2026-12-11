using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IAmReady.Application.Features.Auth;
using IAmReady.Application.Features.Users;
using IAmReady.Domain.Enums;

namespace IAmReady.Tests.Integration;

public class AuthUsersRolesTests : IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = true
        });
        await _factory.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task RegisterStudent_CreatesStudentAndSetsHttpOnlyRefreshCookie()
    {
        var req = new RegisterStudentRequest(
            "Sara", "Hassan", "sara.hassan@test.edu", "StrongPass#2026",
            "+201000000001", "Faculty of Computers and AI", 3, 1);

        var response = await _client.PostAsJsonAsync("/api/auth/register", req);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth!.AccessToken));
        Assert.Equal("Student", auth.User.Role);

        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies));
        var refreshCookie = cookies.FirstOrDefault(c => c.StartsWith("iamready_refresh=", StringComparison.Ordinal));
        Assert.NotNull(refreshCookie);
        Assert.Contains("httponly", refreshCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisterStudent_DuplicateEmail_ReturnsConflict()
    {
        var req = new RegisterStudentRequest(
            "Omar", "Ali", "omar.dup@test.edu", "StrongPass#2026",
            null, "Engineering CS", 2, 1);

        var first = await _client.PostAsJsonAsync("/api/auth/register", req);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostAsJsonAsync("/api/auth/register", req);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task PublicRegister_CannotEscalateToAdminRole()
    {
        var payload = new
        {
            firstName = "Hacker",
            lastName = "User",
            email = "escalate@test.edu",
            password = "StrongPass#2026",
            collegeDetails = "CS",
            academicYear = 1,
            semester = 1,
            role = "Admin"
        };

        var response = await _client.PostAsJsonAsync("/api/auth/register", payload);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);
        Assert.Equal("Student", auth!.User.Role);
    }

    [Fact]
    public async Task RefreshToken_RotatesAndDetectsReuse()
    {
        var client1 = _factory.CreateClient(new() { HandleCookies = false });
        var req = new RegisterStudentRequest(
            "Nadia", "Kamel", "nadia@test.edu", "StrongPass#2026",
            null, "CS", 4, 2);

        var reg = await client1.PostAsJsonAsync("/api/auth/register", req);
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var setCookie = reg.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("iamready_refresh="));
        var oldCookiePair = setCookie.Split(';')[0];

        var refreshMsg1 = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshMsg1.Headers.Add("Cookie", oldCookiePair);
        var refreshRes1 = await client1.SendAsync(refreshMsg1);
        Assert.Equal(HttpStatusCode.OK, refreshRes1.StatusCode);

        // Reuse the old rotated refresh cookie -> must fail 401 and revoke token family
        var refreshMsg2 = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshMsg2.Headers.Add("Cookie", oldCookiePair);
        var refreshRes2 = await client1.SendAsync(refreshMsg2);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshRes2.StatusCode);
    }

    [Fact]
    public async Task AdminDeactivatesStudent_BlocksLoginAndProtectedAccess()
    {
        // Seeded admin logs in
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("admin@iamready.local", "Admin#12345"));
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // Register student with isolated client
        using var studentClient = _factory.CreateClient(new() { HandleCookies = true });
        var reg = await studentClient.PostAsJsonAsync("/api/auth/register",
            new RegisterStudentRequest("Tarek", "Adel", "tarek@test.edu", "StrongPass#2026", null, "CS", 1, 1));
        var studentAuth = await reg.Content.ReadFromJsonAsync<AuthResponse>(TestJson.Options);

        // Non-admin cannot access /api/users
        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAuth!.AccessToken);
        var forbidden = await studentClient.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Admin deactivates student
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.AccessToken);
        var patchRes = await _client.PatchAsJsonAsync($"/api/users/{studentAuth.User.Id}/status",
            new UpdateUserStatusRequest(UserStatus.Inactive));
        Assert.Equal(HttpStatusCode.OK, patchRes.StatusCode);

        // Deactivated student cannot access /api/auth/me even with still-unexpired JWT (ActiveUserRequirement)
        var meRes = await studentClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Forbidden, meRes.StatusCode);

        // Deactivated student login blocked 403
        var loginRes = await studentClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("tarek@test.edu", "StrongPass#2026"));
        Assert.Equal(HttpStatusCode.Forbidden, loginRes.StatusCode);
    }
}

internal static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
}
