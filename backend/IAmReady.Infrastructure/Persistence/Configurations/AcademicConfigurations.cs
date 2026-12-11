using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IAmReady.Infrastructure.Persistence.Configurations;

public sealed class TrackConfiguration : IEntityTypeConfiguration<Track>
{
    public void Configure(EntityTypeBuilder<Track> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(150).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(2000).IsRequired();
        builder.Property(t => t.CategoryLabel).HasMaxLength(50).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
    }
}

public sealed class StudentTrackConfiguration : IEntityTypeConfiguration<StudentTrack>
{
    public void Configure(EntityTypeBuilder<StudentTrack> builder)
    {
        builder.HasKey(st => new { st.StudentId, st.TrackId });
        builder.HasIndex(st => st.TrackId);
        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(st => st.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(st => st.Track)
            .WithMany(t => t.StudentTracks)
            .HasForeignKey(st => st.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).HasMaxLength(30).IsRequired();
        builder.Property(c => c.Title).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.CreditHours).HasPrecision(4, 1);
        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.TrackId);
        builder.HasOne(c => c.Track)
            .WithMany(t => t.Courses)
            .HasForeignKey(c => c.TrackId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Courses_CreditHours", "[CreditHours] > 0");
            t.HasCheckConstraint("CK_Courses_AcademicYear", "[AcademicYear] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_Courses_Semester", "[Semester] IN (1, 2)");
        });
    }
}

public sealed class CourseInstructorConfiguration : IEntityTypeConfiguration<CourseInstructor>
{
    public void Configure(EntityTypeBuilder<CourseInstructor> builder)
    {
        builder.HasKey(ci => new { ci.CourseId, ci.InstructorId });
        builder.HasIndex(ci => ci.InstructorId);
        builder.HasOne(ci => ci.Course)
            .WithMany(c => c.CourseInstructors)
            .HasForeignKey(ci => ci.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(ci => ci.InstructorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ChapterConfiguration : IEntityTypeConfiguration<Chapter>
{
    public void Configure(EntityTypeBuilder<Chapter> builder)
    {
        builder.HasKey(ch => ch.Id);
        builder.Property(ch => ch.Title).HasMaxLength(200).IsRequired();
        builder.HasIndex(ch => ch.CourseId);
        builder.HasIndex(ch => new { ch.CourseId, ch.Number }).IsUnique();
        builder.HasOne(ch => ch.Course)
            .WithMany(c => c.Chapters)
            .HasForeignKey(ch => ch.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.ToTable(t => t.HasCheckConstraint("CK_Chapters_Number", "[Number] >= 1"));
    }
}

public sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.CourseId);
        builder.HasIndex(e => new { e.StudentId, e.CourseId })
            .IsUnique()
            .HasFilter("[IsActive] = 1")
            .HasDatabaseName("UX_Enrollments_Active");
        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.Course)
            .WithMany(c => c.Enrollments)
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
