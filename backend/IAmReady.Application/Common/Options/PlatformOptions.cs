namespace IAmReady.Application.Common.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "IAmReady.API";
    public string Audience { get; set; } = "IAmReady.Web";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";
    public string RootPath { get; set; } = "storage";
    public long MaxMaterialSizeBytes { get; set; } = 26_214_400;
    public long MaxPhotoSizeBytes { get; set; } = 2_097_152;
    public long MaxSubmissionFileSizeBytes { get; set; } = 1_048_576;
}

public sealed class ProgressTrackingOptions
{
    public const string SectionName = "ProgressTracking";
    public double MaterialsWeight { get; set; } = 0.40;
    public double QuizzesWeight { get; set; } = 0.30;
    public double ExercisesWeight { get; set; } = 0.30;
}

public sealed class MaterialAccessOptions
{
    public const string SectionName = "MaterialAccess";
    public bool RequireCourseEnrollmentForFreeMaterials { get; set; } = false;
    public bool RequireCourseEnrollmentForPremiumMaterials { get; set; } = false;
}

public sealed class CommercialSeedOptions
{
    public const string SectionName = "CommercialSeed";
    public string FreePlanName { get; set; } = "Free";
    public decimal FreePlanPriceEgp { get; set; } = 0.00m;
    public int FreeDailyPracticeAttempts { get; set; } = 3;
    public string PremiumPlanName { get; set; } = "Premium";
    public decimal PremiumPlanPriceEgp { get; set; } = 250.00m;
    public int PremiumDurationDays { get; set; } = 30;
    public bool PremiumUnlimitedPractice { get; set; } = true;
}

public sealed class PaymentOptions
{
    public const string SectionName = "Payment";
    public bool SandboxEnabled { get; set; } = false;
}
