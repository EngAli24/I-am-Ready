using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Entities.Practical;
using IAmReady.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IAmReady.Infrastructure.Persistence.Configurations;

public sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    public void Configure(EntityTypeBuilder<Exercise> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Title).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Description).IsRequired();
        builder.Property(e => e.Requirements).IsRequired();
        builder.Property(e => e.DefaultLanguage).HasMaxLength(40).IsRequired();

        builder.HasIndex(e => e.CourseId);
        builder.HasIndex(e => e.CreatedByUserId);

        builder.HasOne(e => e.Course)
            .WithMany()
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(e => e.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ExerciseTitle).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Language).HasMaxLength(40).IsRequired();
        builder.Property(s => s.FilePath).HasMaxLength(500);
        builder.Property(s => s.OriginalFileName).HasMaxLength(255);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasIndex(s => s.StudentId);
        builder.HasIndex(s => s.ExerciseId);
        builder.HasIndex(s => new { s.StudentId, s.ExerciseId, s.AttemptNumber })
            .IsUnique()
            .HasDatabaseName("UX_Submissions_Student_Exercise_Attempt");
        builder.HasIndex(s => new { s.CourseId, s.Status, s.SubmittedAtUtc })
            .HasDatabaseName("IX_Submissions_Status_Course");

        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Course)
            .WithMany()
            .HasForeignKey(s => s.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Exercise)
            .WithMany(e => e.Submissions)
            .HasForeignKey(s => s.ExerciseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
            t.HasCheckConstraint("CK_Submissions_Status", "[Status] IN ('Submitted', 'UnderReview', 'Accepted', 'Rejected', 'NeedsRevision')"));
    }
}

public sealed class SubmissionReviewConfiguration : IEntityTypeConfiguration<SubmissionReview>
{
    public void Configure(EntityTypeBuilder<SubmissionReview> builder)
    {
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Score).HasPrecision(5, 2);
        builder.Property(r => r.Comments).HasMaxLength(4000).IsRequired();
        builder.Property(r => r.ResultStatus).HasConversion<string>().HasMaxLength(30).IsRequired();

        builder.HasIndex(r => r.SubmissionId);
        builder.HasIndex(r => r.InstructorId);

        builder.HasOne(r => r.Submission)
            .WithMany(s => s.Reviews)
            .HasForeignKey(r => r.SubmissionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.InstructorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_SubmissionReviews_Score", "[Score] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_SubmissionReviews_ResultStatus", "[ResultStatus] IN ('Accepted', 'Rejected', 'NeedsRevision')");
        });
    }
}
