IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] uniqueidentifier NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [PhotoPath] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        [CollegeDetails] nvarchar(250) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NOT NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(30) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AspNetUsers_Status] CHECK ([Status] IN ('Active', 'Inactive'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Plans] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Tier] nvarchar(20) NOT NULL,
        [PriceInEgp] decimal(10,2) NOT NULL,
        [DailyPracticeAttempts] int NOT NULL,
        [IsUnlimitedPractice] bit NOT NULL,
        [DurationDays] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Plans] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Plans_DailyAttempts] CHECK ([DailyPracticeAttempts] >= 0),
        CONSTRAINT [CK_Plans_Duration] CHECK ([DurationDays] > 0),
        CONSTRAINT [CK_Plans_Price] CHECK ([PriceInEgp] >= 0),
        CONSTRAINT [CK_Plans_Tier] CHECK ([Tier] IN ('Free', 'Premium'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Tags] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        CONSTRAINT [PK_Tags] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Tracks] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [CategoryLabel] nvarchar(50) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Tracks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] uniqueidentifier NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [ActorUserId] uniqueidentifier NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NOT NULL,
        [DetailsJson] nvarchar(max) NULL,
        [IpAddress] nvarchar(64) NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AuditLogs_AspNetUsers_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Type] nvarchar(50) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(2000) NOT NULL,
        [IsRead] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notifications_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [RefreshTokens] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(128) NOT NULL,
        [ExpiresAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [RevokedAtUtc] datetime2 NULL,
        [ReplacedByTokenHash] nvarchar(128) NULL,
        [CreatedByIp] nvarchar(64) NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [StudentProfiles] (
        [StudentId] uniqueidentifier NOT NULL,
        [AcademicYear] tinyint NOT NULL,
        [Semester] tinyint NOT NULL,
        [CollegeDetails] nvarchar(250) NOT NULL,
        [CurrentStreakDays] int NOT NULL,
        [LastLearningDateUtc] date NULL,
        CONSTRAINT [PK_StudentProfiles] PRIMARY KEY ([StudentId]),
        CONSTRAINT [CK_StudentProfiles_AcademicYear] CHECK ([AcademicYear] BETWEEN 1 AND 5),
        CONSTRAINT [CK_StudentProfiles_Semester] CHECK ([Semester] IN (1, 2)),
        CONSTRAINT [FK_StudentProfiles_AspNetUsers_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AdCampaigns] (
        [Id] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NOT NULL,
        [TargetUrl] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        [StartDateUtc] datetime2 NOT NULL,
        [EndDateUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AdCampaigns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AdCampaigns_Dates] CHECK ([EndDateUtc] > [StartDateUtc]),
        CONSTRAINT [CK_AdCampaigns_Status] CHECK ([Status] IN ('Draft', 'Active', 'Paused', 'Ended')),
        CONSTRAINT [FK_AdCampaigns_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [Tracks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Courses] (
        [Id] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [CreditHours] decimal(4,1) NOT NULL,
        [EstimatedMinutes] int NOT NULL,
        [AcademicYear] tinyint NOT NULL,
        [Semester] tinyint NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Courses] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Courses_AcademicYear] CHECK ([AcademicYear] BETWEEN 1 AND 5),
        CONSTRAINT [CK_Courses_CreditHours] CHECK ([CreditHours] > 0),
        CONSTRAINT [CK_Courses_Semester] CHECK ([Semester] IN (1, 2)),
        CONSTRAINT [FK_Courses_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [Tracks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [StudentTracks] (
        [StudentId] uniqueidentifier NOT NULL,
        [TrackId] uniqueidentifier NOT NULL,
        [JoinedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_StudentTracks] PRIMARY KEY ([StudentId], [TrackId]),
        CONSTRAINT [FK_StudentTracks_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE,
        CONSTRAINT [FK_StudentTracks_Tracks_TrackId] FOREIGN KEY ([TrackId]) REFERENCES [Tracks] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Subscriptions] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [PlanId] uniqueidentifier NOT NULL,
        [StartDateUtc] datetime2 NOT NULL,
        [EndDateUtc] datetime2 NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [CancelAtPeriodEnd] bit NOT NULL,
        [CancelledAtUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Subscriptions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Subscriptions_Dates] CHECK ([EndDateUtc] > [StartDateUtc]),
        CONSTRAINT [CK_Subscriptions_Status] CHECK ([Status] IN ('PendingPayment', 'Active', 'Cancelled', 'Expired')),
        CONSTRAINT [FK_Subscriptions_Plans_PlanId] FOREIGN KEY ([PlanId]) REFERENCES [Plans] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Subscriptions_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AdEvents] (
        [Id] uniqueidentifier NOT NULL,
        [AdCampaignId] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [EventType] nvarchar(20) NOT NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AdEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AdEvents_EventType] CHECK ([EventType] IN ('Impression', 'Click')),
        CONSTRAINT [FK_AdEvents_AdCampaigns_AdCampaignId] FOREIGN KEY ([AdCampaignId]) REFERENCES [AdCampaigns] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AdEvents_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Chapters] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [Number] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        CONSTRAINT [PK_Chapters] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Chapters_Number] CHECK ([Number] >= 1),
        CONSTRAINT [FK_Chapters_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [CourseInstructors] (
        [CourseId] uniqueidentifier NOT NULL,
        [InstructorId] uniqueidentifier NOT NULL,
        [AssignedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_CourseInstructors] PRIMARY KEY ([CourseId], [InstructorId]),
        CONSTRAINT [FK_CourseInstructors_AspNetUsers_InstructorId] FOREIGN KEY ([InstructorId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CourseInstructors_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Enrollments] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [EnrollmentDateUtc] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Enrollments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Enrollments_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Enrollments_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Exercises] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Requirements] nvarchar(max) NOT NULL,
        [DefaultLanguage] nvarchar(40) NOT NULL,
        [StarterCode] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Exercises] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Exercises_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Exercises_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Quizzes] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [Difficulty] nvarchar(20) NOT NULL,
        [TimeLimitMinutes] int NOT NULL,
        [IsPublished] bit NOT NULL,
        [PublishDateUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Quizzes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Quizzes_Difficulty] CHECK ([Difficulty] IN ('Easy', 'Medium', 'Hard')),
        CONSTRAINT [CK_Quizzes_Kind] CHECK ([Kind] IN ('Official', 'Practice')),
        CONSTRAINT [CK_Quizzes_TimeLimit] CHECK ([TimeLimitMinutes] > 0),
        CONSTRAINT [FK_Quizzes_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Quizzes_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Payments] (
        [Id] uniqueidentifier NOT NULL,
        [SubscriptionId] uniqueidentifier NOT NULL,
        [Provider] nvarchar(50) NOT NULL,
        [ProviderTransactionRef] nvarchar(150) NULL,
        [Amount] decimal(10,2) NOT NULL,
        [Currency] nvarchar(10) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ReceiptNumber] nvarchar(60) NULL,
        [PaidDateUtc] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Payments_Amount] CHECK ([Amount] >= 0),
        CONSTRAINT [CK_Payments_Status] CHECK ([Status] IN ('Pending', 'Paid', 'Failed', 'Refunded', 'Cancelled')),
        CONSTRAINT [FK_Payments_Subscriptions_SubscriptionId] FOREIGN KEY ([SubscriptionId]) REFERENCES [Subscriptions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Materials] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [ChapterId] uniqueidentifier NULL,
        [UploadedByUserId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Type] nvarchar(30) NOT NULL,
        [AccessLevel] nvarchar(20) NOT NULL,
        [StoragePathOrUrl] nvarchar(1000) NOT NULL,
        [OriginalFileName] nvarchar(255) NULL,
        [ContentType] nvarchar(100) NULL,
        [FileSizeBytes] bigint NULL,
        [IsExternalLink] bit NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ViewCount] int NOT NULL,
        [DownloadCount] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Materials] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Materials_AccessLevel] CHECK ([AccessLevel] IN ('Free', 'Premium')),
        CONSTRAINT [CK_Materials_Status] CHECK ([Status] IN ('Pending', 'Approved', 'Cancelled')),
        CONSTRAINT [CK_Materials_Type] CHECK ([Type] IN ('Lecture', 'Syllabus', 'PastExam', 'Reference', 'CodeTemplate')),
        CONSTRAINT [FK_Materials_AspNetUsers_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Materials_Chapters_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [Chapters] ([Id]),
        CONSTRAINT [FK_Materials_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Questions] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [ChapterId] uniqueidentifier NULL,
        [CreatedByUserId] uniqueidentifier NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [Difficulty] nvarchar(20) NOT NULL,
        [Explanation] nvarchar(2000) NULL,
        [Status] nvarchar(20) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Questions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Questions_Difficulty] CHECK ([Difficulty] IN ('Easy', 'Medium', 'Hard')),
        CONSTRAINT [CK_Questions_Status] CHECK ([Status] IN ('Draft', 'Approved')),
        CONSTRAINT [FK_Questions_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Questions_Chapters_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [Chapters] ([Id]),
        CONSTRAINT [FK_Questions_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Submissions] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [ExerciseId] uniqueidentifier NOT NULL,
        [ExerciseTitle] nvarchar(200) NOT NULL,
        [Language] nvarchar(40) NOT NULL,
        [SourceCode] nvarchar(max) NULL,
        [FilePath] nvarchar(500) NULL,
        [OriginalFileName] nvarchar(255) NULL,
        [Notes] nvarchar(2000) NULL,
        [Status] nvarchar(30) NOT NULL,
        [AttemptNumber] int NOT NULL,
        [SubmittedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Submissions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Submissions_Status] CHECK ([Status] IN ('Submitted', 'UnderReview', 'Accepted', 'Rejected', 'NeedsRevision')),
        CONSTRAINT [FK_Submissions_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Submissions_Exercises_ExerciseId] FOREIGN KEY ([ExerciseId]) REFERENCES [Exercises] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Submissions_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Attempts] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [QuizId] uniqueidentifier NOT NULL,
        [StartTimeUtc] datetime2 NOT NULL,
        [ExpiresAtUtc] datetime2 NOT NULL,
        [SubmitTimeUtc] datetime2 NULL,
        [Score] decimal(5,2) NULL,
        [Status] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_Attempts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Attempts_Status] CHECK ([Status] IN ('InProgress', 'Submitted', 'Expired')),
        CONSTRAINT [FK_Attempts_Quizzes_QuizId] FOREIGN KEY ([QuizId]) REFERENCES [Quizzes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Attempts_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [MaterialTags] (
        [MaterialId] uniqueidentifier NOT NULL,
        [TagId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_MaterialTags] PRIMARY KEY ([MaterialId], [TagId]),
        CONSTRAINT [FK_MaterialTags_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MaterialTags_Tags_TagId] FOREIGN KEY ([TagId]) REFERENCES [Tags] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [StudentMaterials] (
        [StudentId] uniqueidentifier NOT NULL,
        [MaterialId] uniqueidentifier NOT NULL,
        [IsBookmarked] bit NOT NULL,
        [IsCompleted] bit NOT NULL,
        [CompletedAtUtc] datetime2 NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_StudentMaterials] PRIMARY KEY ([StudentId], [MaterialId]),
        CONSTRAINT [FK_StudentMaterials_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_StudentMaterials_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [Choices] (
        [Id] uniqueidentifier NOT NULL,
        [QuestionId] uniqueidentifier NOT NULL,
        [Text] nvarchar(1000) NOT NULL,
        [IsCorrect] bit NOT NULL,
        [DisplayOrder] int NOT NULL,
        CONSTRAINT [PK_Choices] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Choices_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [QuizQuestions] (
        [QuizId] uniqueidentifier NOT NULL,
        [QuestionId] uniqueidentifier NOT NULL,
        [Order] int NOT NULL,
        CONSTRAINT [PK_QuizQuestions] PRIMARY KEY ([QuizId], [QuestionId]),
        CONSTRAINT [FK_QuizQuestions_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QuizQuestions_Quizzes_QuizId] FOREIGN KEY ([QuizId]) REFERENCES [Quizzes] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [SubmissionReviews] (
        [Id] uniqueidentifier NOT NULL,
        [SubmissionId] uniqueidentifier NOT NULL,
        [InstructorId] uniqueidentifier NOT NULL,
        [Score] decimal(5,2) NOT NULL,
        [Comments] nvarchar(4000) NOT NULL,
        [ResultStatus] nvarchar(30) NOT NULL,
        [ReviewDateUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_SubmissionReviews] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubmissionReviews_ResultStatus] CHECK ([ResultStatus] IN ('Accepted', 'Rejected', 'NeedsRevision')),
        CONSTRAINT [CK_SubmissionReviews_Score] CHECK ([Score] BETWEEN 0 AND 100),
        CONSTRAINT [FK_SubmissionReviews_AspNetUsers_InstructorId] FOREIGN KEY ([InstructorId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionReviews_Submissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [Submissions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE TABLE [AttemptAnswers] (
        [Id] uniqueidentifier NOT NULL,
        [AttemptId] uniqueidentifier NOT NULL,
        [QuestionId] uniqueidentifier NOT NULL,
        [SelectedChoiceId] uniqueidentifier NOT NULL,
        [IsCorrect] bit NOT NULL,
        CONSTRAINT [PK_AttemptAnswers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttemptAnswers_Attempts_AttemptId] FOREIGN KEY ([AttemptId]) REFERENCES [Attempts] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AttemptAnswers_Choices_SelectedChoiceId] FOREIGN KEY ([SelectedChoiceId]) REFERENCES [Choices] ([Id]),
        CONSTRAINT [FK_AttemptAnswers_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AdCampaigns_TrackId] ON [AdCampaigns] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AdEvents_AdCampaignId] ON [AdEvents] ([AdCampaignId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AdEvents_UserId] ON [AdEvents] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AspNetUserRoles_SingleRolePerUser] ON [AspNetUserRoles] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]) WHERE [NormalizedEmail] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AttemptAnswers_AttemptId] ON [AttemptAnswers] ([AttemptId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AttemptAnswers_QuestionId] ON [AttemptAnswers] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AttemptAnswers_SelectedChoiceId] ON [AttemptAnswers] ([SelectedChoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AttemptAnswers_Attempt_Question_Choice] ON [AttemptAnswers] ([AttemptId], [QuestionId], [SelectedChoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Attempts_QuizId] ON [Attempts] ([QuizId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Attempts_Student_Quiz_Start] ON [Attempts] ([StudentId], [StartTimeUtc], [QuizId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ActorUserId] ON [AuditLogs] ([ActorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_OccurredAtUtc] ON [AuditLogs] ([OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Chapters_CourseId] ON [Chapters] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Chapters_CourseId_Number] ON [Chapters] ([CourseId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Choices_QuestionId] ON [Choices] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_CourseInstructors_InstructorId] ON [CourseInstructors] ([InstructorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Courses_Code] ON [Courses] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Courses_TrackId] ON [Courses] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Enrollments_CourseId] ON [Enrollments] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Enrollments_Active] ON [Enrollments] ([StudentId], [CourseId]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Exercises_CourseId] ON [Exercises] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Exercises_CreatedByUserId] ON [Exercises] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Materials_ChapterId] ON [Materials] ([ChapterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Materials_CourseId] ON [Materials] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Materials_Filter] ON [Materials] ([CourseId], [Status], [AccessLevel], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Materials_UploadedByUserId] ON [Materials] ([UploadedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_MaterialTags_TagId] ON [MaterialTags] ([TagId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Notifications_User_Read_Date] ON [Notifications] ([UserId], [IsRead], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Payments_ProviderTransactionRef] ON [Payments] ([ProviderTransactionRef]) WHERE [ProviderTransactionRef] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Payments_SubscriptionId] ON [Payments] ([SubscriptionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Plans_Name] ON [Plans] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Questions_ChapterId] ON [Questions] ([ChapterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Questions_CourseId] ON [Questions] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Questions_CreatedByUserId] ON [Questions] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Questions_Filter] ON [Questions] ([CourseId], [Status], [Difficulty], [ChapterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_QuizQuestions_QuestionId] ON [QuizQuestions] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QuizQuestions_QuizId_Order] ON [QuizQuestions] ([QuizId], [Order]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Quizzes_CourseId] ON [Quizzes] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Quizzes_CreatedByUserId] ON [Quizzes] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Quizzes_Filter] ON [Quizzes] ([CourseId], [IsPublished], [Kind], [Difficulty]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId] ON [RefreshTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_StudentMaterials_MaterialId] ON [StudentMaterials] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_StudentTracks_TrackId] ON [StudentTracks] ([TrackId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_SubmissionReviews_InstructorId] ON [SubmissionReviews] ([InstructorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_SubmissionReviews_SubmissionId] ON [SubmissionReviews] ([SubmissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Submissions_ExerciseId] ON [Submissions] ([ExerciseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Submissions_Status_Course] ON [Submissions] ([CourseId], [Status], [SubmittedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Submissions_StudentId] ON [Submissions] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Submissions_Student_Exercise_Attempt] ON [Submissions] ([StudentId], [ExerciseId], [AttemptNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE INDEX [IX_Subscriptions_PlanId] ON [Subscriptions] ([PlanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Subscriptions_OneActivePerStudent] ON [Subscriptions] ([StudentId]) WHERE [Status] = ''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tags_Name] ON [Tags] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tracks_Name] ON [Tracks] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130175052_InitialIAmReadySchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130175052_InitialIAmReadySchema', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206181155_AddPaymentIdempotencyKey'
)
BEGIN
    ALTER TABLE [Payments] ADD [IdempotencyKey] nvarchar(128) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206181155_AddPaymentIdempotencyKey'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Payments_IdempotencyKey] ON [Payments] ([IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206181155_AddPaymentIdempotencyKey'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206181155_AddPaymentIdempotencyKey', N'10.0.16');
END;

COMMIT;
GO

