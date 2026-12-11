using System.Text;
using IAmReady.Application.Common.Options;

namespace IAmReady.API.Security;

public static class JwtConfigurationValidator
{
    private static readonly string[] DisallowedDefaultMarkers =
    [
        "CHANGE_ME",
        "REPLACE_WITH",
        "DEFAULT",
        "SECRET_KEY",
        "YOUR_KEY",
        "LOCAL_DEV_ONLY",
        "DO_NOT_USE_IN_PROD"
    ];

    public static void Validate(JwtOptions jwt, IHostEnvironment env)
    {
        if (string.IsNullOrWhiteSpace(jwt.Issuer))
            throw new InvalidOperationException("Jwt:Issuer must be configured.");

        if (string.IsNullOrWhiteSpace(jwt.Audience))
            throw new InvalidOperationException("Jwt:Audience must be configured.");

        if (jwt.AccessTokenMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes must be greater than zero.");

        if (jwt.RefreshTokenDays <= 0)
            throw new InvalidOperationException("Jwt:RefreshTokenDays must be greater than zero.");

        if (string.IsNullOrWhiteSpace(jwt.SigningKey))
            throw new InvalidOperationException("Jwt:SigningKey is missing. Configure it via User Secrets in Development or environment variables/secrets manager in Production.");

        var keyBytes = Encoding.UTF8.GetBytes(jwt.SigningKey);
        if (keyBytes.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 UTF-8 bytes (256 bits) long.");

        if (!env.IsDevelopment() && !env.IsEnvironment("Testing"))
        {
            if (DisallowedDefaultMarkers.Any(m => jwt.SigningKey.Contains(m, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Default or placeholder Jwt:SigningKey is prohibited outside Development/Testing.");

            var distinctChars = jwt.SigningKey.Distinct().Count();
            if (distinctChars < 16)
                throw new InvalidOperationException("Jwt:SigningKey has insufficient character entropy for Production.");
        }
    }
}
