# I AM READY — Complete Database Design (Microsoft SQL Server)

**Database Engine:** Microsoft SQL Server (LocalDB for development; SQL Server 2022/2025 for shared staging/production)  
**ORM:** Entity Framework Core 10 (Code First + Migrations)  
**Schema Conventions:** UTC `datetime2` timestamps (`CreatedAtUtc`, `UpdatedAtUtc`), `decimal(10,2)` for EGP financial amounts, `decimal(5,2)` for scores/percentages, explicit indexes on every foreign key, and SQL Server-compatible `CHECK` and filtered `UNIQUE` constraints.

> **ERD Reconciliation Note (SRS Page 13 & Page 15):**  
> The supplied ERD on SRS page 13 shows separate `Users`, `Roles`, `Students`, `Instructor`, and `Admin` bubbles alongside domain tables. To honor both the SRS relationships and ASP.NET Core Identity without duplicating authentication tables:
> 1. `AspNetUsers` (`ApplicationUser`) and `AspNetRoles` (`IdentityRole<Guid>`) serve as the unified `Users` and `Roles` tables, with single-role assignment enforced at both service level and a unique constraint on `AspNetUserRoles(UserId)`.
> 2. `StudentProfiles` (1:1 with `AspNetUsers`) holds SRS §5 student-specific academic attributes (`AcademicYear`, `Semester`, `CollegeDetails`, `LearningStreakDays`, `LastActivityDate`).
> 3. `CourseInstructors` (many-to-many join between `Courses` and `AspNetUsers` where role = `Instructor`) enables strict instructor scoping for Dashboard, Materials, Quizzes, and Submission Reviews.
> 4. `RefreshTokens` and `AuditLogs` are added as supporting infrastructure/security tables required by the approved JWT rotation and audit logging specs.
> 5. `Materials` includes an optional nullable `ChapterId` FK alongside required `CourseId` (SRS §8 + Module 6).
> 6. `Submissions` links to `ExerciseId` (SRS §18) as well as `CourseId` (SRS §19/§34) so both structured exercises and course-level queries remain consistent.

---

## 1. Entity Inventory & Column Specifications

### Group A: Identity, Security & Academic Profiles

#### 1. `AspNetUsers` (`ApplicationUser`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `FirstName` | `nvarchar(100)` | NO | |
| `LastName` | `nvarchar(100)` | NO | |
| `Email` | `nvarchar(256)` | NO | Unique (`NormalizedEmail` unique index) |
| `PhoneNumber` | `nvarchar(30)` | YES | |
| `PhotoPath` | `nvarchar(500)` | YES | Private storage key/relative path |
| `Status` | `nvarchar(20)` | NO | Check: `'Active'`, `'Inactive'` |
| `CollegeDetails` | `nvarchar(250)` | YES | Stored for registration & profile display |
| `CreatedAtUtc` | `datetime2` | NO | Default `SYSUTCDATETIME()` |
| `UpdatedAtUtc` | `datetime2` | YES | |
| *(Identity columns)* | | | `UserName`, `PasswordHash`, `SecurityStamp`, `LockoutEnd`, `AccessFailedCount`, etc. |

#### 2. `AspNetRoles` & `AspNetUserRoles`
- Standard Identity tables.
- Seeded roles: `Student`, `Instructor`, `Admin`.
- **Unique Index** on `AspNetUserRoles(UserId)` enforces the SRS §32 rule: *"Each User has exactly one Role."*

#### 3. `StudentProfiles`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `StudentId` | `uniqueidentifier` | NO | PK, FK -> `AspNetUsers.Id` (`Cascade`) |
| `AcademicYear` | `tinyint` | NO | Check: `AcademicYear BETWEEN 1 AND 5` |
| `Semester` | `tinyint` | NO | Check: `Semester IN (1, 2)` |
| `CollegeDetails` | `nvarchar(250)` | NO | |
| `CurrentStreakDays` | `int` | NO | Default `0` |
| `LastLearningDateUtc` | `date` | YES | Used for learning streak calculation |

#### 4. `RefreshTokens`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `UserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Cascade`), Indexed |
| `TokenHash` | `nvarchar(128)` | NO | Unique Index (SHA-256 hex) |
| `ExpiresAtUtc` | `datetime2` | NO | |
| `CreatedAtUtc` | `datetime2` | NO | |
| `RevokedAtUtc` | `datetime2` | YES | |
| `ReplacedByTokenHash` | `nvarchar(128)` | YES | Rotation chain tracking |
| `CreatedByIp` | `nvarchar(64)` | YES | |

#### 5. `AuditLogs`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `bigint` | NO | PK, Identity |
| `ActorUserId` | `uniqueidentifier` | YES | FK -> `AspNetUsers.Id` (`SetNull`), Indexed |
| `Action` | `nvarchar(100)` | NO | e.g., `UserStatusChanged`, `MaterialApproved` |
| `EntityType` | `nvarchar(100)` | NO | |
| `EntityId` | `nvarchar(100)` | NO | |
| `DetailsJson` | `nvarchar(max)` | YES | |
| `IpAddress` | `nvarchar(64)` | YES | |
| `OccurredAtUtc` | `datetime2` | NO | Indexed |

---

### Group B: Academic Structure

#### 6. `Tracks`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `Name` | `nvarchar(150)` | NO | Unique Index |
| `Description` | `nvarchar(2000)` | NO | |
| `CategoryLabel` | `nvarchar(50)` | NO | Default `'Core track'` (UI badge e.g., `Core track`, `Elective`) |
| `CreatedAtUtc` | `datetime2` | NO | |

#### 7. `StudentTracks` (Junction: `Students` *-* `Tracks`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `StudentId` | `uniqueidentifier` | NO | PK (composite), FK -> `StudentProfiles.StudentId` (`Cascade`) |
| `TrackId` | `uniqueidentifier` | NO | PK (composite), FK -> `Tracks.Id` (`Cascade`), Indexed |
| `JoinedAtUtc` | `datetime2` | NO | |

#### 8. `Courses`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `TrackId` | `uniqueidentifier` | NO | FK -> `Tracks.Id` (`Restrict`), Indexed |
| `Code` | `nvarchar(30)` | NO | **Unique Index** (`UQ_Courses_Code`) |
| `Title` | `nvarchar(200)` | NO | |
| `Description` | `nvarchar(2000)` | NO | |
| `CreditHours` | `decimal(4,1)` | NO | Check: `CreditHours > 0` |
| `EstimatedMinutes` | `int` | NO | Default `0` (supports UI estimated time display) |
| `AcademicYear` | `tinyint` | NO | Check: `AcademicYear BETWEEN 1 AND 5` |
| `Semester` | `tinyint` | NO | Check: `Semester IN (1, 2)` |
| `CreatedAtUtc` | `datetime2` | NO | |

#### 9. `CourseInstructors` (Assignment: `Courses` *-* `Instructors`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `CourseId` | `uniqueidentifier` | NO | PK (composite), FK -> `Courses.Id` (`Cascade`) |
| `InstructorId` | `uniqueidentifier` | NO | PK (composite), FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `AssignedAtUtc` | `datetime2` | NO | |

#### 10. `Chapters`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `Number` | `int` | NO | Check: `Number >= 1`, Unique `(CourseId, Number)` |
| `Title` | `nvarchar(200)` | NO | |

#### 11. `Enrollments` (Junction: `Students` *-* `Courses`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `StudentId` | `uniqueidentifier` | NO | FK -> `StudentProfiles.StudentId` (`Cascade`) |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `EnrollmentDateUtc` | `datetime2` | NO | |
| `IsActive` | `bit` | NO | Default `1` |
- **Filtered Unique Index**: `UX_Enrollments_Active` on `(StudentId, CourseId) WHERE IsActive = 1` prevents duplicate active enrollments while preserving historical drops if ever deactivated.

---

### Group C: Learning Content & Progress

#### 12. `Materials`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `ChapterId` | `uniqueidentifier` | YES | FK -> `Chapters.Id` (`NoAction` to avoid SQL Server multiple cascade paths), Indexed |
| `UploadedByUserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `Title` | `nvarchar(200)` | NO | |
| `Type` | `nvarchar(30)` | NO | Check: `'Lecture'`, `'Syllabus'`, `'PastExam'`, `'Reference'`, `'CodeTemplate'` |
| `AccessLevel` | `nvarchar(20)` | NO | Check: `'Free'`, `'Premium'` |
| `StoragePathOrUrl` | `nvarchar(1000)` | NO | Internal safe file key or external URL |
| `OriginalFileName` | `nvarchar(255)` | YES | |
| `ContentType` | `nvarchar(100)` | YES | |
| `FileSizeBytes` | `bigint` | YES | |
| `IsExternalLink` | `bit` | NO | |
| `Status` | `nvarchar(20)` | NO | Check: `'Pending'`, `'Approved'`, `'Cancelled'` |
| `ViewCount` | `int` | NO | Default `0` |
| `DownloadCount` | `int` | NO | Default `0` |
| `CreatedAtUtc` | `datetime2` | NO | |
- **Composite Index**: `IX_Materials_Filter` on `(CourseId, Status, AccessLevel, Type)` for fast server-side filtering.

#### 13. `Tags`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `Name` | `nvarchar(80)` | NO | **Unique Index** (`UX_Tags_Name`) |

#### 14. `MaterialTags` (Junction: `Materials` *-* `Tags`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `MaterialId` | `uniqueidentifier` | NO | PK (composite), FK -> `Materials.Id` (`Cascade`) |
| `TagId` | `uniqueidentifier` | NO | PK (composite), FK -> `Tags.Id` (`Cascade`), Indexed |

#### 15. `StudentMaterials` (Junction: `Students` *-* `Materials`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `StudentId` | `uniqueidentifier` | NO | PK (composite), FK -> `StudentProfiles.StudentId` (`Cascade`) |
| `MaterialId` | `uniqueidentifier` | NO | PK (composite), FK -> `Materials.Id` (`Cascade`), Indexed |
| `IsBookmarked` | `bit` | NO | Default `0` |
| `IsCompleted` | `bit` | NO | Default `0` |
| `CompletedAtUtc` | `datetime2` | YES | |
| `UpdatedAtUtc` | `datetime2` | NO | |

---

### Group D: Assessment (Question Bank & Quizzes)

#### 16. `Questions`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `ChapterId` | `uniqueidentifier` | YES | FK -> `Chapters.Id` (`NoAction`), Indexed |
| `CreatedByUserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `Text` | `nvarchar(2000)` | NO | |
| `Difficulty` | `nvarchar(20)` | NO | Check: `'Easy'`, `'Medium'`, `'Hard'` |
| `Explanation` | `nvarchar(2000)` | YES | Never returned to students before attempt submission |
| `Status` | `nvarchar(20)` | NO | Check: `'Draft'`, `'Approved'` |
| `CreatedAtUtc` | `datetime2` | NO | |
- **Composite Index**: `IX_Questions_Filter` on `(CourseId, Status, Difficulty, ChapterId)`.

#### 17. `Choices`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `QuestionId` | `uniqueidentifier` | NO | FK -> `Questions.Id` (`Cascade`), Indexed |
| `Text` | `nvarchar(1000)` | NO | |
| `IsCorrect` | `bit` | NO | Application service enforces 3–5 choices & >= 1 `IsCorrect = 1` |
| `DisplayOrder` | `int` | NO | Default `1` |

#### 18. `Quizzes`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `CreatedByUserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `Title` | `nvarchar(200)` | NO | |
| `Kind` | `nvarchar(20)` | NO | Check: `'Official'`, `'Practice'` |
| `Difficulty` | `nvarchar(20)` | NO | Check: `'Easy'`, `'Medium'`, `'Hard'` |
| `TimeLimitMinutes` | `int` | NO | Check: `TimeLimitMinutes > 0` |
| `IsPublished` | `bit` | NO | Default `0`; service blocks publish if `QuizQuestions.Count == 0` |
| `PublishDateUtc` | `datetime2` | YES | |
| `CreatedAtUtc` | `datetime2` | NO | |
- **Composite Index**: `IX_Quizzes_Filter` on `(CourseId, IsPublished, Kind, Difficulty)`.

#### 19. `QuizQuestions` (Junction: `Quizzes` *-* `Questions`)
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `QuizId` | `uniqueidentifier` | NO | PK (composite), FK -> `Quizzes.Id` (`Cascade`) |
| `QuestionId` | `uniqueidentifier` | NO | PK (composite), FK -> `Questions.Id` (`Restrict`), Indexed |
| `Order` | `int` | NO | Unique `(QuizId, Order)` |

#### 20. `Attempts`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `StudentId` | `uniqueidentifier` | NO | FK -> `StudentProfiles.StudentId` (`Cascade`) |
| `QuizId` | `uniqueidentifier` | NO | FK -> `Quizzes.Id` (`Restrict`), Indexed |
| `StartTimeUtc` | `datetime2` | NO | |
| `ExpiresAtUtc` | `datetime2` | NO | `StartTimeUtc + Quiz.TimeLimitMinutes` |
| `SubmitTimeUtc` | `datetime2` | YES | |
| `Score` | `decimal(5,2)` | YES | Range `0.00` to `100.00` |
| `Status` | `nvarchar(20)` | NO | Check: `'InProgress'`, `'Submitted'`, `'Expired'` |
- **Composite Index**: `IX_Attempts_Student_Quiz_Start` on `(StudentId, StartTimeUtc, QuizId)` for fast daily practice-attempt quota checks and history queries.

#### 21. `AttemptAnswers`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `AttemptId` | `uniqueidentifier` | NO | FK -> `Attempts.Id` (`Cascade`), Indexed |
| `QuestionId` | `uniqueidentifier` | NO | FK -> `Questions.Id` (`Restrict`), Indexed |
| `SelectedChoiceId` | `uniqueidentifier` | NO | FK -> `Choices.Id` (`NoAction`), Indexed |
| `IsCorrect` | `bit` | NO | Computed server-side only upon submission |
- **Unique Index**: `UX_AttemptAnswers_Attempt_Question_Choice` on `(AttemptId, QuestionId, SelectedChoiceId)` — supports both single-select and multi-select questions cleanly without duplicate choice entries per attempt!

---

### Group E: Practical Work

#### 22. `Exercises`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Cascade`), Indexed |
| `CreatedByUserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `Title` | `nvarchar(200)` | NO | |
| `Description` | `nvarchar(max)` | NO | |
| `Requirements` | `nvarchar(max)` | NO | |
| `DefaultLanguage` | `nvarchar(40)` | NO | e.g., `'TypeScript'`, `'CSharp'`, `'Python'` |
| `StarterCode` | `nvarchar(max)` | YES | |
| `CreatedAtUtc` | `datetime2` | NO | |

#### 23. `Submissions`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `StudentId` | `uniqueidentifier` | NO | FK -> `StudentProfiles.StudentId` (`Cascade`), Indexed |
| `CourseId` | `uniqueidentifier` | NO | FK -> `Courses.Id` (`Restrict`), Indexed |
| `ExerciseId` | `uniqueidentifier` | NO | FK -> `Exercises.Id` (`Restrict`), Indexed |
| `ExerciseTitle` | `nvarchar(200)` | NO | Snapshot/display per SRS §19 |
| `Language` | `nvarchar(40)` | NO | |
| `SourceCode` | `nvarchar(max)` | YES | Required if `FilePath` is null |
| `FilePath` | `nvarchar(500)` | YES | Private safe storage key for uploaded source file |
| `OriginalFileName` | `nvarchar(255)` | YES | |
| `Notes` | `nvarchar(2000)` | YES | |
| `Status` | `nvarchar(30)` | NO | Check: `'Submitted'`, `'UnderReview'`, `'Accepted'`, `'Rejected'`, `'NeedsRevision'` |
| `AttemptNumber` | `int` | NO | Auto-incremented per `(StudentId, ExerciseId)` |
| `SubmittedAtUtc` | `datetime2` | NO | |
- **Unique Index**: `UX_Submissions_Student_Exercise_Attempt` on `(StudentId, ExerciseId, AttemptNumber)`.
- **Composite Index**: `IX_Submissions_Status_Course` on `(CourseId, Status, SubmittedAtUtc)`.

#### 24. `SubmissionReviews`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `SubmissionId` | `uniqueidentifier` | NO | FK -> `Submissions.Id` (`Cascade`), Indexed |
| `InstructorId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Restrict`), Indexed |
| `Score` | `decimal(5,2)` | NO | Check: `Score BETWEEN 0 AND 100` |
| `Comments` | `nvarchar(4000)` | NO | |
| `ResultStatus` | `nvarchar(30)` | NO | `'Accepted'`, `'Rejected'`, `'NeedsRevision'` |
| `ReviewDateUtc` | `datetime2` | NO | |

---

### Group F: Engagement & Advertising

#### 25. `Notifications`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `UserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Cascade`) |
| `Type` | `nvarchar(50)` | NO | e.g., `'Review'`, `'Subscription'`, `'Payment'`, `'Material'`, `'System'` |
| `Title` | `nvarchar(200)` | NO | |
| `Body` | `nvarchar(2000)` | NO | |
| `IsRead` | `bit` | NO | Default `0` |
| `CreatedAtUtc` | `datetime2` | NO | |
- **Composite Index**: `IX_Notifications_User_Read_Date` on `(UserId, IsRead, CreatedAtUtc DESC)`.

#### 26. `AdCampaigns`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `TrackId` | `uniqueidentifier` | NO | FK -> `Tracks.Id` (`Cascade`), Indexed |
| `Title` | `nvarchar(200)` | NO | |
| `Description` | `nvarchar(1000)` | NO | |
| `TargetUrl` | `nvarchar(500)` | YES | |
| `Status` | `nvarchar(20)` | NO | Check: `'Draft'`, `'Active'`, `'Paused'`, `'Ended'` |
| `StartDateUtc` | `datetime2` | NO | |
| `EndDateUtc` | `datetime2` | NO | Check: `EndDateUtc > StartDateUtc` |
| `CreatedAtUtc` | `datetime2` | NO | |

#### 27. `AdEvents`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `AdCampaignId` | `uniqueidentifier` | NO | FK -> `AdCampaigns.Id` (`Cascade`), Indexed |
| `UserId` | `uniqueidentifier` | NO | FK -> `AspNetUsers.Id` (`Cascade`), Indexed |
| `EventType` | `nvarchar(20)` | NO | Check: `'Impression'`, `'Click'` |
| `OccurredAtUtc` | `datetime2` | NO | |

---

### Group G: Commercial (Plans, Subscriptions, Payments)

#### 28. `Plans`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `Name` | `nvarchar(100)` | NO | Unique Index (e.g., `'Free'`, `'Premium'`) |
| `Description` | `nvarchar(1000)` | YES | |
| `Tier` | `nvarchar(20)` | NO | Check: `'Free'`, `'Premium'` |
| `PriceInEgp` | `decimal(10,2)` | NO | Check: `PriceInEgp >= 0` |
| `DailyPracticeAttempts` | `int` | NO | Check: `DailyPracticeAttempts >= 0` (configurable limit when `IsUnlimitedPractice = 0`) |
| `IsUnlimitedPractice` | `bit` | NO | Default `0` (configurable unlimited practice flag for Premium seed) |
| `DurationDays` | `int` | NO | Default `30` |
| `IsActive` | `bit` | NO | Default `1` |
| `CreatedAtUtc` | `datetime2` | NO | |

#### 29. `Subscriptions`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `StudentId` | `uniqueidentifier` | NO | FK -> `StudentProfiles.StudentId` (`Cascade`) |
| `PlanId` | `uniqueidentifier` | NO | FK -> `Plans.Id` (`Restrict`), Indexed |
| `StartDateUtc` | `datetime2` | NO | |
| `EndDateUtc` | `datetime2` | NO | Check: `EndDateUtc > StartDateUtc` |
| `Status` | `nvarchar(20)` | NO | Check: `'PendingPayment'`, `'Active'`, `'Cancelled'`, `'Expired'` |
| `CancelAtPeriodEnd` | `bit` | NO | Default `0` (supports UI: *"You'll keep Pro access until the end of your billing cycle"*) |
| `CancelledAtUtc` | `datetime2` | YES | |
| `CreatedAtUtc` | `datetime2` | NO | |
- **SQL Server Filtered Unique Index**: `UX_Subscriptions_OneActivePerStudent` on `(StudentId) WHERE Status = 'Active'` enforces SRS §23 & §32 at database level: *"A Student can have only one Active Subscription."*

#### 30. `Payments`
| Column | SQL Type | Null | Constraints / Notes |
| :--- | :--- | :--- | :--- |
| `Id` | `uniqueidentifier` | NO | PK |
| `SubscriptionId` | `uniqueidentifier` | NO | FK -> `Subscriptions.Id` (`Restrict`), Indexed |
| `Provider` | `nvarchar(50)` | NO | e.g., `'SandboxSimulator'`, `'Paymob'`, `'Fawry'` |
| `ProviderTransactionRef` | `nvarchar(150)` | YES | Unique filtered index when not null |
| `Amount` | `decimal(10,2)` | NO | Check: `Amount >= 0` |
| `Currency` | `nvarchar(10)` | NO | Default `'EGP'` |
| `Status` | `nvarchar(20)` | NO | Check: `'Pending'`, `'Paid'`, `'Failed'`, `'Refunded'`, `'Cancelled'` |
| `ReceiptNumber` | `nvarchar(60)` | YES | Generated upon `Paid` confirmation |
| `PaidDateUtc` | `datetime2` | YES | |
| `CreatedAtUtc` | `datetime2` | NO | |

---

## 2. Delete Behavior & SQL Server Cascade-Path Rules

Microsoft SQL Server rejects migrations that introduce multiple cascade delete paths to the same child table. Therefore:
- **Cascade** is restricted strictly to parent-owned compositional children (`StudentProfiles`, `Chapters`, `MaterialTags`, `StudentMaterials`, `Choices`, `QuizQuestions` from `Quiz`, `AttemptAnswers` from `Attempt`, `SubmissionReviews` from `Submission`, `Notifications`, `AdEvents` from `AdCampaign`).
- **Restrict / NoAction** is enforced on cross-module links and historical audit/financial records (`Tracks -> Courses`, `Courses -> Submissions`, `Questions -> QuizQuestions`, `Quizzes -> Attempts`, `Plans -> Subscriptions`, `Subscriptions -> Payments`, `AspNetUsers -> Materials/Questions/Quizzes/Reviews`).
- Deactivating a user sets `Status = Inactive` instead of hard-deleting historical academic, quiz, or payment records.

## 3. State Transition Rules (Database + Domain Enforced)

| Entity | Allowed Transitions |
| :--- | :--- |
| `Subscription.Status` | `PendingPayment -> Active`, `PendingPayment -> Cancelled`, `Active -> Cancelled`, `Active -> Expired` |
| `Payment.Status` | `Pending -> Paid`, `Pending -> Failed`, `Pending -> Cancelled`, `Paid -> Refunded` |
| `Submission.Status` | `Submitted -> UnderReview`, `Submitted -> Accepted \| Rejected \| NeedsRevision`, `UnderReview -> Accepted \| Rejected \| NeedsRevision` |
| `Attempt.Status` | `InProgress -> Submitted`, `InProgress -> Expired` |
| `Material.Status` | `Pending -> Approved \| Cancelled` |
| `Question.Status` | `Draft -> Approved` |
