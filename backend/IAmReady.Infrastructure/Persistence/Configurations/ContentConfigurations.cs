using IAmReady.Domain.Entities.Content;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IAmReady.Infrastructure.Persistence.Configurations;

public sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Title).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(m => m.AccessLevel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.StoragePathOrUrl).HasMaxLength(1000).IsRequired();
        builder.Property(m => m.OriginalFileName).HasMaxLength(255);
        builder.Property(m => m.ContentType).HasMaxLength(100);

        builder.HasIndex(m => m.CourseId);
        builder.HasIndex(m => m.ChapterId);
        builder.HasIndex(m => m.UploadedByUserId);
        builder.HasIndex(m => new { m.CourseId, m.Status, m.AccessLevel, m.Type })
            .HasDatabaseName("IX_Materials_Filter");

        builder.HasOne(m => m.Course)
            .WithMany()
            .HasForeignKey(m => m.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.Chapter)
            .WithMany()
            .HasForeignKey(m => m.ChapterId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(m => m.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Materials_Type", "[Type] IN ('Lecture', 'Syllabus', 'PastExam', 'Reference', 'CodeTemplate')");
            t.HasCheckConstraint("CK_Materials_AccessLevel", "[AccessLevel] IN ('Free', 'Premium')");
            t.HasCheckConstraint("CK_Materials_Status", "[Status] IN ('Pending', 'Approved', 'Cancelled')");
        });
    }
}

public sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(80).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
    }
}

public sealed class MaterialTagConfiguration : IEntityTypeConfiguration<MaterialTag>
{
    public void Configure(EntityTypeBuilder<MaterialTag> builder)
    {
        builder.HasKey(mt => new { mt.MaterialId, mt.TagId });
        builder.HasIndex(mt => mt.TagId);
        builder.HasOne(mt => mt.Material)
            .WithMany(m => m.MaterialTags)
            .HasForeignKey(mt => mt.MaterialId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(mt => mt.Tag)
            .WithMany(t => t.MaterialTags)
            .HasForeignKey(mt => mt.TagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class StudentMaterialConfiguration : IEntityTypeConfiguration<StudentMaterial>
{
    public void Configure(EntityTypeBuilder<StudentMaterial> builder)
    {
        builder.HasKey(sm => new { sm.StudentId, sm.MaterialId });
        builder.HasIndex(sm => sm.MaterialId);
        builder.HasOne<StudentProfile>()
            .WithMany()
            .HasForeignKey(sm => sm.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(sm => sm.Material)
            .WithMany(m => m.StudentMaterials)
            .HasForeignKey(sm => sm.MaterialId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
