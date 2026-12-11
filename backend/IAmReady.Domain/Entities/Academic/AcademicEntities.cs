using IAmReady.Domain.Common;

namespace IAmReady.Domain.Entities.Academic;

public class Track
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryLabel { get; set; } = "Core track";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<StudentTrack> StudentTracks { get; set; } = new List<StudentTrack>();
}

public class StudentTrack
{
    public Guid StudentId { get; set; }
    public Guid TrackId { get; set; }
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;

    public Track Track { get; set; } = null!;
}

public class Course
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrackId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal CreditHours { get; set; }
    public int EstimatedMinutes { get; set; }
    public byte AcademicYear { get; set; }
    public byte Semester { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Track Track { get; set; } = null!;
    public ICollection<Chapter> Chapters { get; set; } = new List<Chapter>();
    public ICollection<CourseInstructor> CourseInstructors { get; set; } = new List<CourseInstructor>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public void ValidateAcademicBounds()
    {
        if (AcademicYear < 1 || AcademicYear > 5)
            throw new DomainValidationException("Academic year must be between 1 and 5.");
        if (Semester < 1 || Semester > 2)
            throw new DomainValidationException("Semester must be 1 or 2.");
        if (CreditHours <= 0)
            throw new DomainValidationException("Credit hours must be positive.");
    }
}

public class CourseInstructor
{
    public Guid CourseId { get; set; }
    public Guid InstructorId { get; set; }
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;

    public Course Course { get; set; } = null!;
}

public class Chapter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;

    public Course Course { get; set; } = null!;
}

public class Enrollment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public Guid CourseId { get; set; }
    public DateTime EnrollmentDateUtc { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    public Course Course { get; set; } = null!;
}
