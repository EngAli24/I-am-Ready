# PROJECT_FILE_OWNERSHIP (full matrix)

Every one of the **166** source files of the original IAmReady project is listed below with exactly one primary owner and a category.

Categories:

* **Exclusive** - one member develops the file on their own branch without coordination (other members only read it).
* **Shared (region-split)** - the file contains code that belongs to several members. Each member edits **only their own region** (listed in the region table). The PR description must tag the other owners of the file.
* **Foundation (coordinated)** - cross-cutting file used by every module. Ali is custodian. Open an issue / ask in the PR before editing; keep the change minimal and additive.
* **Locked / generated** - EF Core migrations and the model snapshot. Only Ali generates them, only after entity changes are merged.

Region/method names are given instead of line numbers because line numbers move after the first merge.

## Counts

| Category | Ali | Basmala | Sama | Noura | Sameh | Total |
|---|---|---|---|---|---|---|
| Exclusive | 25 | 9 | 12 | 13 | 8 | 67 |
| Shared (region-split) | 22 | 2 | 1 | 2 | 3 | 30 |
| Foundation (coordinated) | 62 | 0 | 0 | 0 | 0 | 62 |
| Locked / generated | 7 | 0 | 0 | 0 | 0 | 7 |

## Region split of shared files

| File | Region | Owner |
|---|---|---|
| `backend/IAmReady.API/Controllers/PracticalAndReportingControllers.cs` | ExercisesController, SubmissionsController, ReviewsController, ReportsController, CreateSubmissionFormRequest | Sameh |
| `backend/IAmReady.API/Controllers/PracticalAndReportingControllers.cs` | DashboardsController.Student (GET api/dashboards/student) | Sama |
| `backend/IAmReady.API/Controllers/PracticalAndReportingControllers.cs` | DashboardsController.Admin (GET api/dashboards/admin) | Basmala |
| `backend/IAmReady.API/Controllers/PracticalAndReportingControllers.cs` | DashboardsController.Instructor (GET api/dashboards/instructor) | Sameh |
| `backend/IAmReady.Application/Common/Options/PlatformOptions.cs` | JwtOptions, CommercialSeedOptions, PaymentOptions | Ali |
| `backend/IAmReady.Application/Common/Options/PlatformOptions.cs` | StorageOptions, ProgressTrackingOptions, MaterialAccessOptions | Sama |
| `backend/IAmReady.Application/Features/Auth/AuthDtos.cs` | RegisterStudentRequest (identity fields), LoginRequest, AuthResponse, UserSummaryDto, CurrentUserDto, ActivePlanSummaryDto, validators | Ali |
| `backend/IAmReady.Application/Features/Auth/AuthDtos.cs` | StudentAcademicSummaryDto; academic fields of RegisterStudentRequest (CollegeDetails, AcademicYear, Semester, TrackIds) | Basmala |
| `backend/IAmReady.Application/Features/Practical/PracticalAndReportingDtos.cs` | ExerciseDto, UpsertExerciseRequest, Submission*/Review* DTOs, InstructorDashboardDto, all *Report* DTOs, IPracticalAndReportingService, validators | Sameh |
| `backend/IAmReady.Application/Features/Practical/PracticalAndReportingDtos.cs` | StudentDashboardDto, EarnedBadgeDto | Sama |
| `backend/IAmReady.Application/Features/Practical/PracticalAndReportingDtos.cs` | AdminDashboardDto | Basmala |
| `backend/IAmReady.Application/Features/Users/UserDtos.cs` | Everything except academic fields of UpdateProfileRequest | Ali |
| `backend/IAmReady.Application/Features/Users/UserDtos.cs` | Academic fields of UpdateProfileRequest / UserDetailDto | Basmala |
| `backend/IAmReady.Domain/Entities/Engagement/EngagementEntities.cs` | Notification | Noura |
| `backend/IAmReady.Domain/Entities/Engagement/EngagementEntities.cs` | AdCampaign, AdEvent | Ali |
| `backend/IAmReady.Domain/Entities/Identity/IdentityEntities.cs` | RefreshToken, AuditLog, StudentProfile identity key | Ali |
| `backend/IAmReady.Domain/Entities/Identity/IdentityEntities.cs` | StudentProfile academic info (AcademicYear, Semester, CollegeDetails, UpdateAcademicInfo) | Basmala |
| `backend/IAmReady.Domain/Enums/DomainEnums.cs` | UserRole, UserStatus, PlanTier, SubscriptionStatus, PaymentStatus, AdCampaignStatus, AdEventType | Ali |
| `backend/IAmReady.Domain/Enums/DomainEnums.cs` | MaterialType, MaterialAccessLevel, MaterialStatus | Sama |
| `backend/IAmReady.Domain/Enums/DomainEnums.cs` | QuestionDifficulty, QuestionStatus, QuizKind, AttemptStatus | Noura |
| `backend/IAmReady.Domain/Enums/DomainEnums.cs` | SubmissionStatus, ReviewResultStatus | Sameh |
| `backend/IAmReady.Domain/Events/DomainEvents.cs` | IDomainEvent, SubscriptionActivatedEvent, PaymentConfirmedEvent | Ali |
| `backend/IAmReady.Domain/Events/DomainEvents.cs` | MaterialStatusChangedEvent | Sama |
| `backend/IAmReady.Domain/Events/DomainEvents.cs` | QuizSubmittedEvent | Noura |
| `backend/IAmReady.Domain/Events/DomainEvents.cs` | SubmissionReviewedEvent | Sameh |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/EngagementConfigurations.cs` | NotificationConfiguration | Noura |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/EngagementConfigurations.cs` | AdCampaignConfiguration, AdEventConfiguration | Ali |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/IdentityConfigurations.cs` | ApplicationUserConfiguration, IdentityUserRoleSingleRoleConfiguration, RefreshTokenConfiguration, AuditLogConfiguration | Ali |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/IdentityConfigurations.cs` | StudentProfileConfiguration (academic columns) | Basmala |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedCoreAsync, EnsureSeedUserAsync (roles, users, plans, profiles) | Ali |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedSampleCurriculumInternalAsync: tracks/courses/chapters/enrollments block | Basmala |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedSampleCurriculumInternalAsync: tags/materials block | Sama |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedSampleCurriculumInternalAsync: questions/choices/quizzes/notifications block | Noura |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedSampleCurriculumInternalAsync: exercises block | Sameh |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | SeedSampleCurriculumInternalAsync: advertisement campaigns block | Ali |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | GetExercises/CreateExercise/UpdateExercise/DeleteExercise, CreateSubmission, GetMySubmissions, GetSubmissionsForReview, GetSubmissionById, file download, StartSubmissionReview, CreateReview, GetReviewsForSubmission | Sameh |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | GetStudentDashboardAsync | Sama |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | GetInstructorDashboardAsync | Sameh |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | GetAdminDashboardAsync | Basmala |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | GetAdminReportAsync, GetInstructorReportAsync, GetStudentReportAsync | Sameh |
| `backend/IAmReady.Infrastructure/Services/UserManagementService.cs` | User creation, role, status, photo | Ali |
| `backend/IAmReady.Infrastructure/Services/UserManagementService.cs` | Academic-information update block inside profile update | Basmala |
| `backend/IAmReady.Tests/Unit/DomainAndProgressUnitTests.cs` | PaymentAndSubscriptionStateTransitions_BlockInvalidTransitions | Ali |
| `backend/IAmReady.Tests/Unit/DomainAndProgressUnitTests.cs` | ConfigurableProgressStrategy_ComputesWeightedAndNormalizedProgress | Sama |
| `backend/IAmReady.Tests/Unit/DomainAndProgressUnitTests.cs` | SubmissionAndQuestionRules_EnforceDomainInvariants | Sameh / Noura |
| `frontend/iamready-web/src/app/router.tsx` | Auth + Users + Subscriptions + Advertisements routes | Ali |
| `frontend/iamready-web/src/app/router.tsx` | Courses routes (MyLearning, CourseDetail, InstructorCourses, AdminAcademics, AdminDashboard) | Basmala |
| `frontend/iamready-web/src/app/router.tsx` | Materials + StudentOverview + Achievements routes | Sama |
| `frontend/iamready-web/src/app/router.tsx` | Quizzes + Notifications routes | Noura |
| `frontend/iamready-web/src/app/router.tsx` | Practical + Submissions + Instructor dashboard/reports + AdminReports routes | Sameh |
| `frontend/iamready-web/src/features/courses/pages/CourseDetailPage.tsx` | Course/enrollment/chapter display | Basmala |
| `frontend/iamready-web/src/features/courses/pages/CourseDetailPage.tsx` | Materials list, download, bookmark, complete, progress bar | Sama |
| `frontend/iamready-web/src/features/courses/pages/InstructorCoursesPage.tsx` | Courses/chapters | Basmala |
| `frontend/iamready-web/src/features/courses/pages/InstructorCoursesPage.tsx` | Materials/tags | Sama |
| `frontend/iamready-web/src/features/courses/pages/InstructorCoursesPage.tsx` | Exercises | Sameh |
| `frontend/iamready-web/src/features/materials/pages/AdminApprovalsPage.tsx` | Materials/tags approval | Sama |
| `frontend/iamready-web/src/features/materials/pages/AdminApprovalsPage.tsx` | Questions approval | Noura |
| `frontend/iamready-web/src/test/platform.test.tsx` | theme, i18n, login validation, registration validation, route guard, UI primitives, token refresh single-flight | Ali |
| `frontend/iamready-web/src/test/platform.test.tsx` | PracticalWorkPage test | Sameh |
| `frontend/iamready-web/src/test/platform.test.tsx` | QuizResultPage/QuizBuilderPage test | Noura |
| `frontend/iamready-web/src/test/platform.test.tsx` | Achievements/Modal test | Sama |
| `frontend/iamready-web/src/types/api.ts` | UserRole..UserStatus, PlanTier..PaymentStatus, AdCampaignStatus, PagedResult, UserSummary, CurrentUser, ActivePlanSummary, AuthResponse, PlanDto, SubscriptionDto, PaymentDto, PaymentReceipt, SubscriptionCheckoutResponse, AdCampaignDto | Ali |
| `frontend/iamready-web/src/types/api.ts` | StudentAcademicSummary, TrackSummary, StudentTrackProgress, CourseSummary, ChapterDto, CourseDetail, EnrollmentDto, AdminDashboardDto | Basmala |
| `frontend/iamready-web/src/types/api.ts` | MaterialType..MaterialStatus, TagDto, MaterialDto, CourseProgressDto, StudentDashboardDto | Sama |
| `frontend/iamready-web/src/types/api.ts` | QuestionDifficulty..AttemptStatus, ChoiceDto..QuizAttemptResult, NotificationDto | Noura |
| `frontend/iamready-web/src/types/api.ts` | SubmissionStatus, ReviewResultStatus, ExerciseDto, Submission*/Review* types, InstructorDashboardDto | Sameh |

## Full file matrix

| File | Category | Primary owner | Co-owners / dependents | Notes |
|---|---|---|---|---|
| `.env.example` | Foundation (coordinated) | Ali | - | Environment template (placeholders only). |
| `.gitignore` | Foundation (coordinated) | Ali | - | Repository ignore rules. Keeps bin/obj/node_modules/.env/storage out of Git. |
| `I_Am_Ready_SRS_.pdf` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Requirements specification (read-only reference). |
| `README.md` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Project README. Contains an older team table (spells 'Basma', lists Ads under Ali). Not edited; update only by agreement. |
| `TEST_ACCOUNTS.txt` | Foundation (coordinated) | Ali | - | Development-only demo accounts. Never reuse in production. |
| `backend/.env.example` | Foundation (coordinated) | Ali | - | Environment template (placeholders only). |
| `backend/IAmReady.API/Authorization/ActiveUserRequirement.cs` | Exclusive | Ali | Basmala, Sama, Noura, Sameh | Active-user authorization handler used by every policy. |
| `backend/IAmReady.API/Controllers/AcademicControllers.cs` | Exclusive | Basmala | - | TracksController, CoursesController, ChaptersController, EnrollmentsController. |
| `backend/IAmReady.API/Controllers/AssessmentControllers.cs` | Exclusive | Noura | - | QuestionsController, ChoicesController, QuizzesController, QuizAttemptsController, NotificationsController. |
| `backend/IAmReady.API/Controllers/AuthAndUsersControllers.cs` | Exclusive | Ali | - | AuthController (api/auth), UsersController (api/users), RolesController (api/roles). |
| `backend/IAmReady.API/Controllers/CommercialAndAdsControllers.cs` | Exclusive | Ali | - | PlansController, SubscriptionsController, PaymentsController (Ali); AdvertisementsController (custodian: Ali, not in brief). |
| `backend/IAmReady.API/Controllers/ContentControllers.cs` | Exclusive | Sama | - | MaterialsController (incl. download), TagsController, ProgressController (bookmark/complete/course progress). |
| `backend/IAmReady.API/Controllers/PracticalAndReportingControllers.cs` | Shared (region-split) | Sameh | Sama, Basmala | One file, three owners. ExercisesController/SubmissionsController/ReviewsController/ReportsController/CreateSubmissionFormRequest = Sameh. DashboardsController: action Student = Sama, action Admin = Basmala, action Instructor = Sameh. |
| `backend/IAmReady.API/IAmReady.API.csproj` | Foundation (coordinated) | Ali | - | Project files / NuGet dependencies. New packages need Ali's approval. |
| `backend/IAmReady.API/IAmReady.API.csproj.user` | Foundation (coordinated) | Ali | - | Per-developer VS file (git-ignored by *.user). Shipped inside the original ZIP, left untouched. |
| `backend/IAmReady.API/IAmReady.API.http` | Foundation (coordinated) | Ali | - | Request samples. |
| `backend/IAmReady.API/Middleware/ExceptionHandlingMiddleware.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Maps Domain exceptions to HTTP errors for ALL modules. Changing mappings changes every API's error contract. |
| `backend/IAmReady.API/Program.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Composition root: JWT, authorization policies (RequireAdmin/RequireInstructorOrAdmin/RequireStudent), CORS, rate limiting, Swagger, migrate+seed. Authorization & Security = Ali. |
| `backend/IAmReady.API/Properties/launchSettings.json` | Foundation (coordinated) | Ali | - | Launch profile. |
| `backend/IAmReady.API/Security/JwtConfigurationValidator.cs` | Exclusive | Ali | - | Startup JWT validation. |
| `backend/IAmReady.API/appsettings.Development.json` | Foundation (coordinated) | Ali | - | Dev-only settings incl. a clearly labelled local-dev JWT key. Not for production. |
| `backend/IAmReady.API/appsettings.json` | Foundation (coordinated) | Ali | Sama, Sameh | Base settings (empty secrets). Storage/ProgressTracking/MaterialAccess sections are consumed by Sama; Payment/CommercialSeed by Ali. |
| `backend/IAmReady.Application/Common/Interfaces/ICoreInterfaces.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | IUnitOfWork, ICurrentUserService, IDateTimeProvider, IDomainEventDispatcher, IAuditLogService - used by all services. |
| `backend/IAmReady.Application/Common/Interfaces/ILocalFileStorageAdapter.cs` | Exclusive | Sama | Ali, Basmala, Sameh | File Management contract; consumed by Users (profile photo), Academic, Practical (submission files). |
| `backend/IAmReady.Application/Common/Models/PagedResult.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Shared paging contract used by every list endpoint. |
| `backend/IAmReady.Application/Common/Options/PlatformOptions.cs` | Shared (region-split) | Ali | Sama, Sameh | Options classes. JwtOptions/CommercialSeedOptions/PaymentOptions = Ali; StorageOptions/ProgressTrackingOptions/MaterialAccessOptions = Sama. |
| `backend/IAmReady.Application/Common/Options/PlatformOptionsMarker.cs` | Foundation (coordinated) | Ali | - | Assembly marker for validator/options scanning. |
| `backend/IAmReady.Application/Features/Academic/AcademicDtos.cs` | Exclusive | Basmala | Sama, Noura, Sameh | Track/Course/Chapter/Enrollment DTOs. IEnrollmentQueryService and ICourseAuthorizationService are consumed by Sama, Noura and Sameh (contract-protected). |
| `backend/IAmReady.Application/Features/Advertisements/AdvertisementDtos.cs` | Exclusive | Ali | - | Ads DTOs/service contract. Ads are not in the five-member brief; Ali is custodian per the original README. |
| `backend/IAmReady.Application/Features/Assessment/AssessmentDtos.cs` | Exclusive | Noura | - | Question/Choice/Quiz/Attempt/Notification DTOs. |
| `backend/IAmReady.Application/Features/Auth/AuthDtos.cs` | Shared (region-split) | Ali | Basmala | Register/Login/Auth DTOs + validators (Ali). StudentAcademicSummaryDto and academic fields of RegisterStudentRequest carry Student Academic Information (Basmala data). ActivePlanSummaryDto = plans (Ali). |
| `backend/IAmReady.Application/Features/Auth/IIdentityServices.cs` | Exclusive | Ali | - | IAuthService, IUserManagementService. |
| `backend/IAmReady.Application/Features/Commercial/CommercialDtos.cs` | Exclusive | Ali | Sama, Noura, Sameh | Plans/Subscriptions/Payments DTOs; ISubscriptionAccessService consumed by Sama and Noura, ICommercialService by Sameh (contract-protected). |
| `backend/IAmReady.Application/Features/Content/ContentDtos.cs` | Exclusive | Sama | Sameh | Material/Tag/Progress DTOs. IProgressService consumed by Sameh (contract-protected). |
| `backend/IAmReady.Application/Features/Practical/PracticalAndReportingDtos.cs` | Shared (region-split) | Sameh | Sama, Basmala | Exercise/Submission/Review/Report DTOs (Sameh). StudentDashboardDto + EarnedBadgeDto = Sama; AdminDashboardDto = Basmala. |
| `backend/IAmReady.Application/Features/Users/UserDtos.cs` | Shared (region-split) | Ali | Basmala | User admin DTOs (Ali). UpdateProfileRequest contains academic information fields (Basmala). |
| `backend/IAmReady.Application/IAmReady.Application.csproj` | Foundation (coordinated) | Ali | - | Project files / NuGet dependencies. New packages need Ali's approval. |
| `backend/IAmReady.Domain/Common/DomainException.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Domain exception types mapped by ExceptionHandlingMiddleware. |
| `backend/IAmReady.Domain/Entities/Academic/AcademicEntities.cs` | Exclusive | Basmala | Sama, Noura, Sameh | Track, StudentTrack, Course, CourseInstructor, Chapter, Enrollment. |
| `backend/IAmReady.Domain/Entities/Assessment/AssessmentEntities.cs` | Exclusive | Noura | Sameh | Question, Choice, Quiz, QuizQuestion, Attempt, AttemptAnswer. |
| `backend/IAmReady.Domain/Entities/Commercial/CommercialEntities.cs` | Exclusive | Ali | Sama, Noura, Sameh | Plan, Subscription, Payment. |
| `backend/IAmReady.Domain/Entities/Content/ContentEntities.cs` | Exclusive | Sama | Sameh | Material, Tag, MaterialTag, StudentMaterial. |
| `backend/IAmReady.Domain/Entities/Engagement/EngagementEntities.cs` | Shared (region-split) | Noura | Ali | Notification (Noura) shares a file with AdCampaign/AdEvent (Ali, custodian). |
| `backend/IAmReady.Domain/Entities/Identity/IdentityEntities.cs` | Shared (region-split) | Ali | Basmala, Sama, Sameh | StudentProfile, RefreshToken, AuditLog. StudentProfile.AcademicYear/Semester/CollegeDetails/UpdateAcademicInfo = Student Academic Information (Basmala); CurrentStreakDays/RecordLearningActivity are called by Sama, Noura and Sameh services. |
| `backend/IAmReady.Domain/Entities/Practical/PracticalEntities.cs` | Exclusive | Sameh | - | Exercise, Submission, SubmissionReview. |
| `backend/IAmReady.Domain/Enums/DomainEnums.cs` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Enums stored as strings in DB (CHECK constraints) - never rename values. |
| `backend/IAmReady.Domain/Events/DomainEvents.cs` | Shared (region-split) | Ali | Sama, Noura, Sameh | Domain events. |
| `backend/IAmReady.Domain/IAmReady.Domain.csproj` | Foundation (coordinated) | Ali | - | Project files / NuGet dependencies. New packages need Ali's approval. |
| `backend/IAmReady.Infrastructure/DependencyInjection.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Service registrations. A member who adds a service adds ONE registration line in their module block and tells Ali. |
| `backend/IAmReady.Infrastructure/IAmReady.Infrastructure.csproj` | Foundation (coordinated) | Ali | - | Project files / NuGet dependencies. New packages need Ali's approval. |
| `backend/IAmReady.Infrastructure/Identity/ApplicationUser.cs` | Exclusive | Ali | - | ApplicationUser, JwtTokenService. |
| `backend/IAmReady.Infrastructure/Identity/JwtTokenService.cs` | Exclusive | Ali | - | ApplicationUser, JwtTokenService. |
| `backend/IAmReady.Infrastructure/Persistence/AppDbContext.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Single DbContext. DbSet blocks per module. Only Ali edits; others request changes via issue/PR comment. |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/AcademicConfigurations.cs` | Exclusive | Basmala | Ali | Academic mappings. Any schema change needs Ali (migration owner). |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/AssessmentConfigurations.cs` | Exclusive | Noura | Ali | Assessment mappings. Any schema change needs Ali. |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/CommercialConfigurations.cs` | Exclusive | Ali | - | Plan/Subscription/Payment mappings. Schema changes require Ali. |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/ContentConfigurations.cs` | Exclusive | Sama | Ali | Content mappings. Any schema change needs Ali. |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/EngagementConfigurations.cs` | Shared (region-split) | Noura | Ali | NotificationConfiguration (Noura); AdCampaignConfiguration/AdEventConfiguration (Ali custodian). |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/IdentityConfigurations.cs` | Shared (region-split) | Ali | Basmala | Identity/StudentProfile/RefreshToken/AuditLog mappings. StudentProfileConfiguration academic columns = Basmala (request through Ali). |
| `backend/IAmReady.Infrastructure/Persistence/Configurations/PracticalConfigurations.cs` | Exclusive | Sameh | Ali | Practical mappings. Any schema change needs Ali. |
| `backend/IAmReady.Infrastructure/Persistence/DatabaseSeeder.cs` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | SeedCoreAsync/EnsureSeedUserAsync (roles, demo users, plans) = Ali. SeedSampleCurriculumInternalAsync holds sample data of every module - each member edits only their module's block. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261130175052_InitialIAmReadySchema.Designer.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261130175052_InitialIAmReadySchema.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261206181155_AddPaymentIdempotencyKey.Designer.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261206181155_AddPaymentIdempotencyKey.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261210140903_AddVersioningSnapshotsAndConcurrencyTokens.Designer.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/20261210140903_AddVersioningSnapshotsAndConcurrencyTokens.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs` | Locked / generated | Ali | - | EF Core migrations + model snapshot. Generated by Ali ONLY after entity PRs are merged. Never hand-edit; never rename tables/columns. |
| `backend/IAmReady.Infrastructure/Persistence/PersistenceServices.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | UnitOfWork, AuditLogService, DomainEventDispatcher - transactions/audit/events for all modules. |
| `backend/IAmReady.Infrastructure/Services/AcademicService.cs` | Exclusive | Basmala | Sama, Noura, Sameh | Tracks/Courses/Chapters/Enrollments + IEnrollmentQueryService + ICourseAuthorizationService (consumed by Sama, Noura, Sameh). |
| `backend/IAmReady.Infrastructure/Services/AssessmentAndNotificationService.cs` | Exclusive | Noura | Sameh | Question bank, quizzes, attempts, answers, notifications. |
| `backend/IAmReady.Infrastructure/Services/AuthService.cs` | Exclusive | Ali | Basmala | Registration/login/refresh/logout/me. Registration collects student academic info (Basmala data). |
| `backend/IAmReady.Infrastructure/Services/CommercialAndAdsServices.cs` | Exclusive | Ali | Sama, Noura, Sameh | SandboxPaymentSimulatorStrategy, PaymentProviderFactory, SubscriptionAccessService (consumed by Sama/Noura), CommercialService, AdvertisementService (custodian Ali). |
| `backend/IAmReady.Infrastructure/Services/MaterialAndProgressService.cs` | Exclusive | Sama | Sameh | Materials, Tags, bookmarks, completion, course progress, ConfigurableWeightedProgressStrategy (formula weights consumed by Sameh's dashboards). |
| `backend/IAmReady.Infrastructure/Services/PracticalAndReportingService.cs` | Shared (region-split) | Sameh | Sama, Basmala | Exercises/Submissions/Reviews/Reports (Sameh). GetStudentDashboardAsync = Sama; GetAdminDashboardAsync = Basmala; GetInstructorDashboardAsync = Sameh. |
| `backend/IAmReady.Infrastructure/Services/UserManagementService.cs` | Shared (region-split) | Ali | Basmala | User CRUD/roles/status/profile/photo (Ali). The profile-update block that calls StudentProfile.UpdateAcademicInfo = Student Academic Information (Basmala). |
| `backend/IAmReady.Infrastructure/Storage/LocalFileStorageAdapter.cs` | Exclusive | Sama | Ali, Basmala, Sameh | File Management implementation (path-safety hardened). Consumed by Users, Academic, Practical. |
| `backend/IAmReady.Tests/IAmReady.Tests.csproj` | Foundation (coordinated) | Ali | - | Project files / NuGet dependencies. New packages need Ali's approval. |
| `backend/IAmReady.Tests/Integration/AcademicModuleTests.cs` | Exclusive | Basmala | - | Academic tests. |
| `backend/IAmReady.Tests/Integration/AssessmentSecurityAndExpirationTests.cs` | Exclusive | Noura | - | Assessment security/expiry tests. |
| `backend/IAmReady.Tests/Integration/AuthUsersRolesTests.cs` | Exclusive | Ali | - | Auth/users/roles tests. |
| `backend/IAmReady.Tests/Integration/CommercialAndAdsTests.cs` | Exclusive | Ali | - | Plans/subscriptions/payments(/ads) tests. |
| `backend/IAmReady.Tests/Integration/HealthCheckTests.cs` | Exclusive | Ali | - | Health endpoint test. |
| `backend/IAmReady.Tests/Integration/MaterialsAndFilesTests.cs` | Exclusive | Sama | - | Materials/files tests. |
| `backend/IAmReady.Tests/Integration/NfrAndRegressionTests.cs` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Cross-module NFR/regression tests (integrity, URL safety, pagination, concurrency). Treat as integration gate; append new tests, do not alter existing assertions. |
| `backend/IAmReady.Tests/Integration/PracticalAndReportingTests.cs` | Exclusive | Sameh | - | Practical/reporting tests. |
| `backend/IAmReady.Tests/Integration/QuizAndNotificationTests.cs` | Exclusive | Noura | - | Quiz/notification tests. |
| `backend/IAmReady.Tests/Integration/TestWebApplicationFactory.cs` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Shared test host used by every integration test. |
| `backend/IAmReady.Tests/Security/FileStorageSecurityTests.cs` | Exclusive | Sama | - | File storage security tests. |
| `backend/IAmReady.Tests/Security/JwtAndAuthHardeningTests.cs` | Exclusive | Ali | - | JWT/auth hardening tests. |
| `backend/IAmReady.Tests/Unit/DomainAndProgressUnitTests.cs` | Shared (region-split) | Ali | Sama, Noura, Sameh | Three unit tests from three modules. |
| `backend/IAmReady.slnx` | Foundation (coordinated) | Ali | - | Solution file. |
| `docs/DEMO_ACCOUNTS.md` | Foundation (coordinated) | Ali | - | Development accounts doc. |
| `docs/PRODUCTION_DEPLOYMENT.md` | Foundation (coordinated) | Ali | - | Deployment doc. |
| `docs/api/api-contracts.md` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | API contract doc; one section per controller group. Edit only your module's sections; contract changes need co-owner notice. |
| `docs/architecture/authorization-matrix.md` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Role/policy matrix (Authorization & Security). |
| `docs/architecture/design-system.md` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend/design-system architecture docs. |
| `docs/architecture/frontend-architecture.md` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend/design-system architecture docs. |
| `docs/architecture/team-integration-plan.md` | Foundation (coordinated) | Ali | - | Pre-existing plan; its branch names differ from the branch names mandated for this delivery (see GITHUB_INTEGRATION_GUIDE.md). Left untouched. |
| `docs/database/database-design.md` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Database design/ERD/SQL script. Ali owns (Database Architecture & Integration). Schema doc changes ship in the same PR as the entity change, approved by Ali. |
| `docs/database/erd.mmd` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Database design/ERD/SQL script. Ali owns (Database Architecture & Integration). Schema doc changes ship in the same PR as the entity change, approved by Ali. |
| `docs/database/schema.sql` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Database design/ERD/SQL script. Ali owns (Database Architecture & Integration). Schema doc changes ship in the same PR as the entity change, approved by Ali. |
| `docs/deployment/deployment-guide.md` | Foundation (coordinated) | Ali | - | Deployment doc. |
| `docs/final/FINAL-REPAIR-REPORT.md` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Final reports of the original project (historical). |
| `docs/final/FINAL-TEST-REPORT.md` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Final reports of the original project (historical). |
| `docs/final/SRS-TRACEABILITY-REPORT.md` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Final reports of the original project (historical). |
| `docs/requirements/requirements-traceability.md` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Requirement traceability (FR-xx per module). |
| `frontend/iamready-web/eslint.config.js` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/index.html` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/package-lock.json` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/package.json` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/src/app/App.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | App providers. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/app/router.tsx` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Route table; one lazy import + one Route per page. Each member touches only their own page lines. |
| `frontend/iamready-web/src/components/navigation/RouteGuards.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Auth/Role route guards (Authorization). Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/components/ui/UiPrimitives.module.css` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Shared UI styles. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/components/ui/UiPrimitives.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Shared UI primitives. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/components/ui/UserAvatar.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Avatar. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/features/advertisements/pages/AdminCampaignsPage.tsx` | Exclusive | Ali | - | AdminCampaignsPage (Ads: custodian Ali, not in brief). |
| `frontend/iamready-web/src/features/auth/AuthContext.tsx` | Exclusive | Ali | - | Login, Register, AuthContext. |
| `frontend/iamready-web/src/features/auth/pages/LoginPage.tsx` | Exclusive | Ali | - | Login, Register, AuthContext. |
| `frontend/iamready-web/src/features/auth/pages/RegisterPage.tsx` | Exclusive | Ali | - | Login, Register, AuthContext. |
| `frontend/iamready-web/src/features/courses/pages/AdminAcademicsPage.tsx` | Exclusive | Basmala | - | Track/course/chapter admin. |
| `frontend/iamready-web/src/features/courses/pages/CourseDetailPage.tsx` | Shared (region-split) | Basmala | Sama | Course page (Basmala) embeds material list, download, bookmark and complete actions (Sama's APIs). |
| `frontend/iamready-web/src/features/courses/pages/InstructorCoursesPage.tsx` | Shared (region-split) | Basmala | Sama, Sameh | Instructor course workspace (Basmala) with material/tag upload (Sama) and exercise management (Sameh) tabs, and instructor dashboard data. |
| `frontend/iamready-web/src/features/courses/pages/MyLearningPage.tsx` | Exclusive | Basmala | - | Student course enrollment/tracks view. |
| `frontend/iamready-web/src/features/dashboards/pages/AchievementsPage.tsx` | Exclusive | Sama | - | Student badges/achievements (StudentDashboardDto). |
| `frontend/iamready-web/src/features/dashboards/pages/AdminDashboardPage.tsx` | Exclusive | Basmala | - | Admin Academic Dashboard. |
| `frontend/iamready-web/src/features/dashboards/pages/AdminReportsPage.tsx` | Exclusive | Sameh | Basmala | Admin reports (reads /tracks from Basmala's API). |
| `frontend/iamready-web/src/features/dashboards/pages/InstructorDashboardPage.tsx` | Exclusive | Sameh | - | Instructor Dashboard. |
| `frontend/iamready-web/src/features/dashboards/pages/InstructorReportsPage.tsx` | Exclusive | Sameh | - | Instructor reports. |
| `frontend/iamready-web/src/features/dashboards/pages/StudentOverviewPage.tsx` | Exclusive | Sama | Basmala, Ali | Student Dashboard; also renders tracks/my (Basmala API) and ad campaigns/events (Ali API). |
| `frontend/iamready-web/src/features/exercises/pages/PracticalWorkPage.tsx` | Exclusive | Sameh | - | PracticalWorkPage (code submission). |
| `frontend/iamready-web/src/features/materials/pages/AdminApprovalsPage.tsx` | Shared (region-split) | Sama | Noura | Admin approvals: materials tab (Sama) and questions tab (Noura). |
| `frontend/iamready-web/src/features/materials/pages/ResourceLibraryPage.tsx` | Exclusive | Sama | Basmala | Resource library with search/filter (reads /courses). |
| `frontend/iamready-web/src/features/notifications/pages/NotificationsPage.tsx` | Exclusive | Noura | - | NotificationsPage. |
| `frontend/iamready-web/src/features/quizzes/pages/QuestionBankPage.tsx` | Exclusive | Noura | Basmala | QuestionBank, QuizBuilder, QuizRunner, QuizResult, QuizzesList (read /courses). |
| `frontend/iamready-web/src/features/quizzes/pages/QuizBuilderPage.tsx` | Exclusive | Noura | Basmala | QuestionBank, QuizBuilder, QuizRunner, QuizResult, QuizzesList (read /courses). |
| `frontend/iamready-web/src/features/quizzes/pages/QuizResultPage.tsx` | Exclusive | Noura | Basmala | QuestionBank, QuizBuilder, QuizRunner, QuizResult, QuizzesList (read /courses). |
| `frontend/iamready-web/src/features/quizzes/pages/QuizRunnerPage.tsx` | Exclusive | Noura | Basmala | QuestionBank, QuizBuilder, QuizRunner, QuizResult, QuizzesList (read /courses). |
| `frontend/iamready-web/src/features/quizzes/pages/QuizzesListPage.tsx` | Exclusive | Noura | Basmala | QuestionBank, QuizBuilder, QuizRunner, QuizResult, QuizzesList (read /courses). |
| `frontend/iamready-web/src/features/submissions/pages/InstructorSubmissionsPage.tsx` | Exclusive | Sameh | - | InstructorSubmissionsPage (review). |
| `frontend/iamready-web/src/features/subscriptions/pages/AdminCommercialPage.tsx` | Exclusive | Ali | - | SubscriptionManagementPage, AdminCommercialPage. |
| `frontend/iamready-web/src/features/subscriptions/pages/SubscriptionManagementPage.tsx` | Exclusive | Ali | - | SubscriptionManagementPage, AdminCommercialPage. |
| `frontend/iamready-web/src/features/users/pages/AdminUsersPage.tsx` | Exclusive | Ali | Basmala | AdminUsersPage, ProfileSettingsPage (profile includes academic info fields = Basmala). |
| `frontend/iamready-web/src/features/users/pages/ProfileSettingsPage.tsx` | Exclusive | Ali | Basmala | AdminUsersPage, ProfileSettingsPage (profile includes academic info fields = Basmala). |
| `frontend/iamready-web/src/hooks/useTheme.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Theme. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/i18n/I18nContext.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | i18n provider. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/i18n/translations.ts` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Flat en/ar key maps (~690 lines each). HIGH merge-conflict risk: add new keys grouped under your feature and ALWAYS add both en and ar; never reorder or reformat existing keys. |
| `frontend/iamready-web/src/layouts/AppShell.module.css` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Shell styles. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/layouts/AppShell.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Role-based navigation shell (links to every module's pages). Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/layouts/AuthLayout.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Auth layout. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/main.tsx` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Entry point. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/services/apiClient.ts` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | HTTP client, token refresh single-flight, error handling for ALL features. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/styles/global.css` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Global styles. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/styles/tokens.css` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Design tokens. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/test/platform.test.tsx` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Frontend tests across modules. |
| `frontend/iamready-web/src/test/setup.ts` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Vitest setup. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/types/api.ts` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | TypeScript mirror of backend DTOs; one block per module. Keep 1:1 with backend DTOs. |
| `frontend/iamready-web/src/utils/formatters.ts` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Formatters. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/src/vite-env.d.ts` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Vite typings. Shared foundation; coordinate with Ali. |
| `frontend/iamready-web/tsconfig.json` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/tsconfig.tsbuildinfo` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `frontend/iamready-web/vite.config.ts` | Foundation (coordinated) | Ali | Basmala, Sama, Noura, Sameh | Frontend build/dependency config. New npm packages need Ali's approval (single lockfile). |
| `start_iamready.bat` | Foundation (coordinated) | Ali | - | Windows launcher for API + frontend. |
| `tests/e2e/run_e2e.py` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Cross-module Playwright E2E. Each member may extend checks for own module only; Ali reviews. |
| `tests/e2e/verify_platform.py` | Shared (region-split) | Ali | Basmala, Sama, Noura, Sameh | Cross-module Playwright E2E. Each member may extend checks for own module only; Ali reviews. |

## Cross-module contracts (do not change signatures without notifying the consumers)

| Contract | Defined in (owner) | Consumed by |
|---|---|---|
| `ICourseAuthorizationService`, `IEnrollmentQueryService`, `IAcademicService` | `AcademicDtos.cs` / `AcademicService.cs` (Basmala) | Sama, Noura, Sameh |
| `ISubscriptionAccessService` | `CommercialDtos.cs` / `CommercialAndAdsServices.cs` (Ali) | Sama, Noura |
| `ICommercialService` | `CommercialDtos.cs` (Ali) | Sameh |
| `ILocalFileStorageAdapter`, `StorageOptions` | `ILocalFileStorageAdapter.cs`, `LocalFileStorageAdapter.cs` (Sama) | Ali (profile photo), Basmala, Sameh (submission files) |
| `IProgressService`, `IProgressCalculationStrategy` | `ContentDtos.cs` / `MaterialAndProgressService.cs` (Sama) | Sameh |
| `ICurrentUserService`, `IUnitOfWork`, `IAuditLogService`, `IDomainEventDispatcher`, `IDateTimeProvider` | `ICoreInterfaces.cs` / `PersistenceServices.cs` (Ali) | all |
| Authorization policies `RequireAdmin`, `RequireInstructorOrAdmin`, `RequireStudent` | `Program.cs` (Ali) | all controllers |
| `PagedResult<T>`, `PagedQuery` | `PagedResult.cs` (Ali) | all list endpoints |
| `AppDbContext` DbSets and EF migrations | `AppDbContext.cs`, `Migrations/` (Ali) | all |
| Domain events (`QuizSubmittedEvent`, `SubmissionReviewedEvent`, `MaterialStatusChangedEvent`, ...) | `DomainEvents.cs` (region owners) | handlers across modules |

## Items needing a team decision (not decided by this delivery)

1. **Advertisement campaigns/events** (`AdvertisementsController`, `AdvertisementService`, `AdCampaign`, `AdEvent`, `AdminCampaignsPage`) do not appear in the five responsibility lists of the brief. They are kept untouched and Ali is listed as *custodian* because the original README assigns them to him. No responsibility has been added to anyone.
2. **Dashboards** are implemented in one service/controller (`PracticalAndReportingService`, `DashboardsController`) although the brief splits them (Student Dashboard = Sama, Admin Academic Dashboard = Basmala, Instructor Dashboard = Sameh). They are therefore marked *Shared (region-split)* at method level instead of being moved. Nothing was moved or split into new files.
3. **Student Academic Information** (`StudentProfile` academic fields) lives in Ali's identity entity/DTO files; it is marked as Basmala's region inside shared files.
4. The original README writes the name **Basma**; this delivery uses **Basmala** as requested.
