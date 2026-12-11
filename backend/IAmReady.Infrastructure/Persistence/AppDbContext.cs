using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Entities.Assessment;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Content;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Entities.Practical;
using IAmReady.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.Infrastructure.Persistence;

public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Identity & Security
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Academic
    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<StudentTrack> StudentTracks => Set<StudentTrack>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseInstructor> CourseInstructors => Set<CourseInstructor>();
    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    // Learning Content
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<MaterialTag> MaterialTags => Set<MaterialTag>();
    public DbSet<StudentMaterial> StudentMaterials => Set<StudentMaterial>();

    // Assessment
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Choice> Choices => Set<Choice>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();

    // Practical
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<SubmissionReview> SubmissionReviews => Set<SubmissionReview>();

    // Engagement & Ads
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AdCampaign> AdCampaigns => Set<AdCampaign>();
    public DbSet<AdEvent> AdEvents => Set<AdEvent>();

    // Commercial
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
