using IAmReady.Application.Common.Options;
using IAmReady.Domain.Entities.Academic;
using IAmReady.Domain.Entities.Assessment;
using IAmReady.Domain.Entities.Commercial;
using IAmReady.Domain.Entities.Content;
using IAmReady.Domain.Entities.Engagement;
using IAmReady.Domain.Entities.Identity;
using IAmReady.Domain.Entities.Practical;
using IAmReady.Domain.Enums;
using IAmReady.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedCoreAsync(IServiceProvider services, bool includeSampleCurriculum = false, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var seedOptions = sp.GetRequiredService<IOptions<CommercialSeedOptions>>().Value;

        // 1. Roles
        foreach (var roleName in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
        }

        // 2. Development Seed Plans (configurable, not permanent SRS constants)
        if (!await db.Plans.AnyAsync(ct))
        {
            db.Plans.AddRange(
                new Plan
                {
                    Name = seedOptions.FreePlanName,
                    Description = "Essential access to free study resources and daily practice quizzes.",
                    Tier = PlanTier.Free,
                    PriceInEgp = seedOptions.FreePlanPriceEgp,
                    DailyPracticeAttempts = seedOptions.FreeDailyPracticeAttempts,
                    IsUnlimitedPractice = false,
                    DurationDays = 30,
                    IsActive = true
                },
                new Plan
                {
                    Name = seedOptions.PremiumPlanName,
                    Description = "Unlock premium resources, unlimited practice quizzes, and full practical feedback.",
                    Tier = PlanTier.Premium,
                    PriceInEgp = seedOptions.PremiumPlanPriceEgp,
                    DailyPracticeAttempts = 0,
                    IsUnlimitedPractice = seedOptions.PremiumUnlimitedPractice,
                    DurationDays = seedOptions.PremiumDurationDays,
                    IsActive = true
                });
            await db.SaveChangesAsync(ct);
        }

        // 3. Development Test Accounts
        var adminUser = await EnsureSeedUserAsync(
            userManager, "admin@iamready.local", "Admin#12345",
            "Platform", "Admin", UserRole.Admin, "I AM READY Administration", null, null, db, ct);

        var instructorUser = await EnsureSeedUserAsync(
            userManager, "instructor@iamready.local", "Instructor#12345",
            "Dr. Nadia", "Mansour", UserRole.Instructor, "Faculty of Computers & AI", null, null, db, ct);

        var studentUser = await EnsureSeedUserAsync(
            userManager, "student@iamready.local", "Student#12345",
            "Alex", "Morgan", UserRole.Student, "Northstar University · Computer Science", 3, 2, db, ct);

        // Ensure student has active Free subscription if none exists
        var hasAnySub = await db.Subscriptions.AnyAsync(s => s.StudentId == studentUser.Id, ct);
        if (!hasAnySub)
        {
            var freePlan = await db.Plans.FirstAsync(p => p.Tier == PlanTier.Free, ct);
            var now = DateTime.UtcNow;
            db.Subscriptions.Add(new Subscription
            {
                StudentId = studentUser.Id,
                PlanId = freePlan.Id,
                StartDateUtc = now,
                EndDateUtc = now.AddDays(freePlan.DurationDays),
                Status = SubscriptionStatus.Active,
                CreatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
        }

        if (includeSampleCurriculum && !await db.Tracks.AnyAsync(ct))
        {
            await SeedSampleCurriculumInternalAsync(db, adminUser.Id, instructorUser.Id, studentUser.Id, ct);
        }
    }

    private static async Task<ApplicationUser> EnsureSeedUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string firstName,
        string lastName,
        UserRole role,
        string collegeDetails,
        byte? academicYear,
        byte? semester,
        AppDbContext db,
        CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                CollegeDetails = collegeDetails,
                Status = UserStatus.Active,
                EmailConfirmed = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            var res = await userManager.CreateAsync(user, password);
            if (!res.Succeeded)
                throw new InvalidOperationException($"Failed seeding user {email}: {string.Join(", ", res.Errors.Select(e => e.Description))}");

            await userManager.AddToRoleAsync(user, role.ToString());
        }

        if (role == UserRole.Student && !await db.StudentProfiles.AnyAsync(p => p.StudentId == user.Id, ct))
        {
            db.StudentProfiles.Add(new StudentProfile
            {
                StudentId = user.Id,
                AcademicYear = academicYear ?? 3,
                Semester = semester ?? 2,
                CollegeDetails = collegeDetails,
                CurrentStreakDays = 7,
                LastLearningDateUtc = DateOnly.FromDateTime(DateTime.UtcNow)
            });
            await db.SaveChangesAsync(ct);
        }

        return user;
    }

    private static async Task SeedSampleCurriculumInternalAsync(
        AppDbContext db,
        Guid adminId,
        Guid instructorId,
        Guid studentId,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var frontendTrack = new Track
        {
            Name = "Frontend Development",
            Description = "Build resilient, production-ready interfaces with modern React and TypeScript.",
            CategoryLabel = "Core track"
        };
        var dsaTrack = new Track
        {
            Name = "Data Structures & Algorithms",
            Description = "Master algorithmic complexity, trees, graphs, and dynamic programming.",
            CategoryLabel = "Core track"
        };
        var cloudTrack = new Track
        {
            Name = "Cloud & DevOps Foundations",
            Description = "Understand containers, CI/CD pipelines, and cloud deployment patterns.",
            CategoryLabel = "Elective"
        };
        db.Tracks.AddRange(frontendTrack, dsaTrack, cloudTrack);

        db.StudentTracks.AddRange(
            new StudentTrack { StudentId = studentId, TrackId = frontendTrack.Id, JoinedAtUtc = now },
            new StudentTrack { StudentId = studentId, TrackId = dsaTrack.Id, JoinedAtUtc = now });

        var cs301 = new Course
        {
            TrackId = frontendTrack.Id,
            Code = "CS301",
            Title = "Frontend Development",
            Description = "Build production-ready interfaces with modern React and TypeScript.",
            CreditHours = 4.0m,
            EstimatedMinutes = 665,
            AcademicYear = 3,
            Semester = 2
        };
        var cs204 = new Course
        {
            TrackId = dsaTrack.Id,
            Code = "CS204",
            Title = "Data Structures & Algorithms",
            Description = "Fundamental data structures, graph traversals, and algorithm design.",
            CreditHours = 3.0m,
            EstimatedMinutes = 540,
            AcademicYear = 2,
            Semester = 1
        };
        var cs410 = new Course
        {
            TrackId = cloudTrack.Id,
            Code = "CS410",
            Title = "Cloud & DevOps Systems",
            Description = "Container orchestration, infrastructure automation, and observability.",
            CreditHours = 3.0m,
            EstimatedMinutes = 480,
            AcademicYear = 4,
            Semester = 2
        };
        db.Courses.AddRange(cs301, cs204, cs410);

        db.CourseInstructors.AddRange(
            new CourseInstructor { CourseId = cs301.Id, InstructorId = instructorId },
            new CourseInstructor { CourseId = cs204.Id, InstructorId = instructorId },
            new CourseInstructor { CourseId = cs410.Id, InstructorId = instructorId });

        db.Enrollments.AddRange(
            new Enrollment { StudentId = studentId, CourseId = cs301.Id, EnrollmentDateUtc = now.AddDays(-20) },
            new Enrollment { StudentId = studentId, CourseId = cs204.Id, EnrollmentDateUtc = now.AddDays(-12) });

        var ch1 = new Chapter { CourseId = cs301.Id, Number = 1, Title = "Component architecture" };
        var ch2 = new Chapter { CourseId = cs301.Id, Number = 2, Title = "State and data flow" };
        var ch3 = new Chapter { CourseId = cs301.Id, Number = 3, Title = "Performance patterns" };
        var chDsa1 = new Chapter { CourseId = cs204.Id, Number = 1, Title = "Asymptotic analysis & trees" };
        db.Chapters.AddRange(ch1, ch2, ch3, chDsa1);

        var tagReact = new Tag { Name = "React" };
        var tagPerf = new Tag { Name = "Performance" };
        var tagAlgo = new Tag { Name = "Algorithms" };
        db.Tags.AddRange(tagReact, tagPerf, tagAlgo);

        var mat1 = new Material
        {
            CourseId = cs301.Id,
            ChapterId = ch1.Id,
            UploadedByUserId = instructorId,
            Title = "Building resilient React components",
            Type = MaterialType.Lecture,
            AccessLevel = MaterialAccessLevel.Free,
            StoragePathOrUrl = "https://react.dev/learn/thinking-in-react",
            IsExternalLink = true,
            Status = MaterialStatus.Approved,
            ViewCount = 42,
            DownloadCount = 12
        };
        var mat2 = new Material
        {
            CourseId = cs301.Id,
            ChapterId = ch1.Id,
            UploadedByUserId = instructorId,
            Title = "Component patterns starter kit",
            Type = MaterialType.CodeTemplate,
            AccessLevel = MaterialAccessLevel.Premium,
            StoragePathOrUrl = "https://github.com/facebook/react",
            IsExternalLink = true,
            Status = MaterialStatus.Approved,
            ViewCount = 18,
            DownloadCount = 7
        };
        var mat3 = new Material
        {
            CourseId = cs301.Id,
            ChapterId = ch3.Id,
            UploadedByUserId = instructorId,
            Title = "Memoization and rendering",
            Type = MaterialType.Lecture,
            AccessLevel = MaterialAccessLevel.Free,
            StoragePathOrUrl = "https://react.dev/reference/react/useMemo",
            IsExternalLink = true,
            Status = MaterialStatus.Approved,
            ViewCount = 31,
            DownloadCount = 9
        };
        var mat4 = new Material
        {
            CourseId = cs204.Id,
            ChapterId = chDsa1.Id,
            UploadedByUserId = instructorId,
            Title = "State machine playground",
            Type = MaterialType.CodeTemplate,
            AccessLevel = MaterialAccessLevel.Premium,
            StoragePathOrUrl = "https://visualgo.net/en",
            IsExternalLink = true,
            Status = MaterialStatus.Approved,
            ViewCount = 15,
            DownloadCount = 4
        };
        db.Materials.AddRange(mat1, mat2, mat3, mat4);
        db.MaterialTags.AddRange(
            new MaterialTag { MaterialId = mat1.Id, TagId = tagReact.Id },
            new MaterialTag { MaterialId = mat3.Id, TagId = tagReact.Id },
            new MaterialTag { MaterialId = mat3.Id, TagId = tagPerf.Id },
            new MaterialTag { MaterialId = mat4.Id, TagId = tagAlgo.Id });

        db.StudentMaterials.Add(new StudentMaterial
        {
            StudentId = studentId,
            MaterialId = mat1.Id,
            IsBookmarked = true,
            IsCompleted = true,
            CompletedAtUtc = now.AddDays(-2),
            UpdatedAtUtc = now.AddDays(-2)
        });

        var q1 = new Question
        {
            CourseId = cs301.Id,
            ChapterId = ch3.Id,
            CreatedByUserId = instructorId,
            Text = "Which practices can improve rendering performance in a React application?",
            Difficulty = QuestionDifficulty.Medium,
            Explanation = "Memoizing expensive calculations, splitting large components, and using stable list keys prevent unnecessary re-renders.",
            Status = QuestionStatus.Approved
        };
        q1.Choices =
        [
            new Choice { QuestionId = q1.Id, Text = "Memoize expensive calculations", IsCorrect = true, DisplayOrder = 1 },
            new Choice { QuestionId = q1.Id, Text = "Split large components into smaller boundaries", IsCorrect = true, DisplayOrder = 2 },
            new Choice { QuestionId = q1.Id, Text = "Use stable keys for list items", IsCorrect = true, DisplayOrder = 3 },
            new Choice { QuestionId = q1.Id, Text = "Disable Strict Mode in production", IsCorrect = false, DisplayOrder = 4 }
        ];

        var q2 = new Question
        {
            CourseId = cs301.Id,
            ChapterId = ch2.Id,
            CreatedByUserId = instructorId,
            Text = "Which hook is intended for caching server state queries and background refetching?",
            Difficulty = QuestionDifficulty.Easy,
            Explanation = "TanStack Query's useQuery manages server state caching, deduplication, and background synchronization.",
            Status = QuestionStatus.Approved
        };
        q2.Choices =
        [
            new Choice { QuestionId = q2.Id, Text = "TanStack Query useQuery", IsCorrect = true, DisplayOrder = 1 },
            new Choice { QuestionId = q2.Id, Text = "React useId", IsCorrect = false, DisplayOrder = 2 },
            new Choice { QuestionId = q2.Id, Text = "React useDebugValue", IsCorrect = false, DisplayOrder = 3 }
        ];

        db.Questions.AddRange(q1, q2);

        var quiz1 = new Quiz
        {
            CourseId = cs301.Id,
            CreatedByUserId = instructorId,
            Title = "React Performance Patterns",
            Kind = QuizKind.Practice,
            Difficulty = QuestionDifficulty.Medium,
            TimeLimitMinutes = 20,
            IsPublished = true,
            PublishDateUtc = now.AddDays(-5)
        };
        quiz1.QuizQuestions.Add(new QuizQuestion { QuizId = quiz1.Id, QuestionId = q1.Id, Order = 1 });
        quiz1.QuizQuestions.Add(new QuizQuestion { QuizId = quiz1.Id, QuestionId = q2.Id, Order = 2 });
        db.Quizzes.Add(quiz1);

        var ex1 = new Exercise
        {
            CourseId = cs301.Id,
            CreatedByUserId = instructorId,
            Title = "Async state manager",
            Description = "Implement a resilient queue with predictable async state transitions.",
            Requirements = "Implement enqueue and dequeue operations preserving FIFO order and type safety.",
            DefaultLanguage = "TypeScript",
            StarterCode = "export function createAsyncQueue<T>() {\n  const queue: T[] = [];\n\n  return {\n    enqueue(value: T) { queue.push(value); },\n    dequeue() { return queue.shift(); },\n  };\n}"
        };
        db.Exercises.Add(ex1);

        db.AdCampaigns.Add(new AdCampaign
        {
            TrackId = frontendTrack.Id,
            Title = "Spring Frontend Hackathon 2026",
            Description = "Register your CS team for the annual university UI engineering challenge.",
            TargetUrl = "https://iamready.local/events/frontend-hackathon",
            Status = AdCampaignStatus.Active,
            StartDateUtc = now.AddDays(-3),
            EndDateUtc = now.AddDays(30)
        });

        db.Notifications.Add(new Notification
        {
            UserId = studentId,
            Type = "System",
            Title = "Welcome to Spring Semester 2026",
            Body = "Your tracks, courses, quizzes, and practical exercises are ready.",
            IsRead = false,
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
    }
}
