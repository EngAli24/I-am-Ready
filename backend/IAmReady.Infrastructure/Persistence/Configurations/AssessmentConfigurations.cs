using IAmReady.Domain.Entities.Assessment;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IAmReady.Infrastructure.Persistence.Configurations;

public sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Text).HasMaxLength(2000).IsRequired();
        builder.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(q => q.Explanation).HasMaxLength(2000);
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasIndex(q => q.CourseId);
        builder.HasIndex(q => q.ChapterId);
        builder.HasIndex(q => q.CreatedByUserId);
        builder.HasIndex(q => new { q.CourseId, q.Status, q.Difficulty, q.ChapterId })
            .HasDatabaseName("IX_Questions_Filter");

        builder.HasOne(q => q.Course)
            .WithMany()
            .HasForeignKey(q => q.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(q => q.Chapter)
            .WithMany()
            .HasForeignKey(q => q.ChapterId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(q => q.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Questions_Difficulty", "[Difficulty] IN ('Easy', 'Medium', 'Hard')");
            t.HasCheckConstraint("CK_Questions_Status", "[Status] IN ('Draft', 'Approved')");
        });
    }
}

public sealed class ChoiceConfiguration : IEntityTypeConfiguration<Choice>
{
    public void Configure(EntityTypeBuilder<Choice> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Text).HasMaxLength(1000).IsRequired();
        builder.HasIndex(c => c.QuestionId);
        builder.HasOne(c => c.Question)
            .WithMany(q => q.Choices)
            .HasForeignKey(c => c.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Title).HasMaxLength(200).IsRequired();
        builder.Property(q => q.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(q => q.Version).HasDefaultValue(1);
        builder.Property(q => q.RowVersion).IsRowVersion();

        builder.HasIndex(q => q.CourseId);
        builder.HasIndex(q => q.CreatedByUserId);
        builder.HasIndex(q => new { q.CourseId, q.IsPublished, q.Kind, q.Difficulty })
            .HasDatabaseName("IX_Quizzes_Filter");

        builder.HasOne(q => q.Course)
            .WithMany()
            .HasForeignKey(q => q.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(q => q.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Quizzes_Kind", "[Kind] IN ('Official', 'Practice')");
            t.HasCheckConstraint("CK_Quizzes_Difficulty", "[Difficulty] IN ('Easy', 'Medium', 'Hard')");
            t.HasCheckConstraint("CK_Quizzes_TimeLimit", "[TimeLimitMinutes] > 0");
        });
    }
}

public sealed class QuizQuestionConfiguration : IEntityTypeConfiguration<QuizQuestion>
{
    public void Configure(EntityTypeBuilder<QuizQuestion> builder)
    {
        builder.HasKey(qq => new { qq.QuizId, qq.QuestionId });
        builder.HasIndex(qq => qq.QuestionId);
        builder.HasIndex(qq => new { qq.QuizId, qq.Order }).IsUnique();

        builder.HasOne(qq => qq.Quiz)
            .WithMany(q => q.QuizQuestions)
            .HasForeignKey(qq => qq.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(qq => qq.Question)
            .WithMany(q => q.QuizQuestions)
            .HasForeignKey(qq => qq.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
    public void Configure(EntityTypeBuilder<Attempt> builder)
    {
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Score).HasPrecision(5, 2);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.QuizVersion).HasDefaultValue(1);
        builder.Property(a => a.QuestionSnapshotJson).HasColumnType("nvarchar(max)");
        builder.Property(a => a.RowVersion).IsRowVersion();

        builder.HasIndex(a => a.QuizId);
        builder.HasIndex(a => new { a.StudentId, a.StartTimeUtc, a.QuizId })
            .HasDatabaseName("IX_Attempts_Student_Quiz_Start");

        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(a => a.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.Quiz)
            .WithMany(q => q.Attempts)
            .HasForeignKey(a => a.QuizId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t => t.HasCheckConstraint("CK_Attempts_Status", "[Status] IN ('InProgress', 'Submitted', 'Expired')"));
    }
}

public sealed class AttemptAnswerConfiguration : IEntityTypeConfiguration<AttemptAnswer>
{
    public void Configure(EntityTypeBuilder<AttemptAnswer> builder)
    {
        builder.HasKey(aa => aa.Id);
        builder.HasIndex(aa => aa.AttemptId);
        builder.HasIndex(aa => aa.QuestionId);
        builder.HasIndex(aa => aa.SelectedChoiceId);
        builder.HasIndex(aa => new { aa.AttemptId, aa.QuestionId, aa.SelectedChoiceId })
            .IsUnique()
            .HasDatabaseName("UX_AttemptAnswers_Attempt_Question_Choice");

        builder.HasOne(aa => aa.Attempt)
            .WithMany(a => a.Answers)
            .HasForeignKey(aa => aa.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Question>()
            .WithMany()
            .HasForeignKey(aa => aa.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Choice>()
            .WithMany()
            .HasForeignKey(aa => aa.SelectedChoiceId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
