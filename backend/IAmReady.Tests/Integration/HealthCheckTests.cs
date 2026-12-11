using System.Net;

namespace IAmReady.Tests.Integration;

public class HealthCheckTests
{
    [Fact]
    public async Task GetHealth_ReturnsOkWithHealthyStatus()
    {
        await using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", body, StringComparison.OrdinalIgnoreCase);
    }
}
