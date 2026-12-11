using IAmReady.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IAmReady.Tests.Integration;

public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    public string TestDatabaseName { get; }
    private readonly string _storagePath;

    public TestWebApplicationFactory(string? dbName = null)
    {
        TestDatabaseName = dbName ?? $"IAmReadyTestDb_{Guid.NewGuid():N}";
        _storagePath = Path.Combine(Path.GetTempPath(), "iamready_test_storage", TestDatabaseName);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    $"Server=(localdb)\\MSSQLLocalDB;Database={TestDatabaseName};Trusted_Connection=True;TrustServerCertificate=True",
                ["Jwt:SigningKey"] = "TestOnlySigningKeyMustBeAtLeast32CharsLong123456",
                ["Jwt:Issuer"] = "IAmReady.API",
                ["Jwt:Audience"] = "IAmReady.Web",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "7",
                ["Payment:SandboxEnabled"] = "true",
                ["Storage:RootPath"] = _storagePath
            });
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await DatabaseSeeder.SeedCoreAsync(Services, includeSampleCurriculum: false);
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureDeletedAsync();
        }
        catch
        {
            // Best effort cleanup for temporary test database
        }

        try
        {
            if (Directory.Exists(_storagePath))
                Directory.Delete(_storagePath, recursive: true);
        }
        catch
        {
            // Best effort cleanup for temporary test storage
        }

        await base.DisposeAsync();
    }
}
