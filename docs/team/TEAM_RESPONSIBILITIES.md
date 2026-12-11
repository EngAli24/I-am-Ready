# TEAM_RESPONSIBILITIES

Responsibilities are exactly as defined in the brief. Nothing was renamed, removed or expanded.

## Member 01 - Ali Mostafa Hood Helmy

**Module: Authentication & Business Management**

Responsibilities:

* User Registration & Login.
* User Management & Roles.
* Authorization & Security.
* Plans Management.
* Subscription Management.
* Payment Management.
* Database Architecture & Integration.

Main Responsibility: Establishing the system foundation, managing users and permissions, and implementing subscription and payment management.

Branch: `feature/ali-auth-business`  |  ZIP: `01_Ali_Mostafa_Hood_Helmy.zip`

Where this lives in the existing code:

* REST routes: api/auth; api/users; api/roles; api/plans; api/subscriptions; api/payments; (custodian, not in brief) api/advertisements
* Database entities: AspNetUsers/Roles/UserRoles (ApplicationUser, single-role mapping); StudentProfile (identity key; academic fields belong to Basmala); RefreshToken; AuditLog; Plan; Subscription; Payment; (custodian) AdCampaign, AdEvent
* Services: AuthService; UserManagementService; JwtTokenService; CommercialService; SubscriptionAccessService; PaymentProviderFactory / SandboxPaymentSimulatorStrategy; UnitOfWork / AuditLogService / DomainEventDispatcher; (custodian) AdvertisementService
* Frontend: features/auth (Login, Register, AuthContext); features/users (AdminUsers, ProfileSettings); features/subscriptions (SubscriptionManagement, AdminCommercial); features/advertisements (custodian); components/navigation/RouteGuards.tsx
* Tests: AuthUsersRolesTests; CommercialAndAdsTests; JwtConfigurationSecurityTests; AuthorizationAndIsolationRegressionTests; HealthCheckTests

## Member 02 - Basmala

**Module: Academic Structure Management**

Responsibilities:

* Track Management.
* Course Management.
* Chapter Management.
* Student Academic Information.
* Course Enrollment.
* Admin Academic Dashboard.

Main Responsibility: Building the academic structure of the platform and managing tracks, courses, and chapters.

Branch: `feature/basmala-academic`  |  ZIP: `02_Basmala.zip`

Where this lives in the existing code:

* REST routes: api/tracks (incl. tracks/my); api/courses; api/chapters; api/enrollments; api/dashboards/admin (action only)
* Database entities: Track; StudentTrack; Course; CourseInstructor; Chapter; Enrollment; StudentProfile academic fields (AcademicYear, Semester, CollegeDetails)
* Services: AcademicService (+ IEnrollmentQueryService, ICourseAuthorizationService); PracticalAndReportingService.GetAdminDashboardAsync (method only)
* Frontend: features/courses: MyLearningPage, AdminAcademicsPage (exclusive); CourseDetailPage and InstructorCoursesPage (primary, shared); features/dashboards: AdminDashboardPage
* Tests: AcademicModuleTests

## Member 03 - Sama

**Module: Learning Materials & Progress Management**

Responsibilities:

* Material Management.
* Material Tags.
* Student Material Progress.
* Bookmark Materials.
* Completed Materials.
* File Management.
* Search & Filtering.
* Student Dashboard.

Main Responsibility: Managing educational content, files, and student learning progress.

Branch: `feature/sama-learning-materials`  |  ZIP: `03_Sama.zip`

Where this lives in the existing code:

* REST routes: api/materials (incl. approve/cancel/download); api/tags; api/progress (bookmark, complete, bookmarked, completed, course progress); api/dashboards/student (action only)
* Database entities: Material; Tag; MaterialTag; StudentMaterial
* Services: MaterialAndProgressService (+ IMaterialService, IProgressService); ConfigurableWeightedProgressStrategy; LocalFileStorageAdapter (+ ILocalFileStorageAdapter); PracticalAndReportingService.GetStudentDashboardAsync (method only)
* Frontend: features/materials: ResourceLibraryPage (exclusive), AdminApprovalsPage (primary, shared with Noura); features/dashboards: StudentOverviewPage, AchievementsPage
* Tests: MaterialsAndFilesTests; FileStorageSecurityTests; DomainAndProgressUnitTests (progress test only)

## Member 04 - Noura

**Module: Question Bank & Quiz Management**

Responsibilities:

* Question Bank.
* Question Choices.
* Quiz Management.
* Quiz Questions.
* Quiz Attempts.
* Quiz Answers.
* Notifications.

Main Responsibility: Building the question bank and quiz system, recording student attempts, and managing quiz results.

Branch: `feature/noura-quiz`  |  ZIP: `04_Noura.zip`

Where this lives in the existing code:

* REST routes: api/questions; api/choices; api/quizzes; api/quiz-attempts; api/notifications
* Database entities: Question; Choice; Quiz; QuizQuestion; Attempt; AttemptAnswer; Notification
* Services: AssessmentAndNotificationService (+ IAssessmentService, INotificationService)
* Frontend: features/quizzes: QuestionBankPage, QuizBuilderPage, QuizRunnerPage, QuizResultPage, QuizzesListPage; features/notifications: NotificationsPage; features/materials/AdminApprovalsPage - questions tab (shared region)
* Tests: QuizAndNotificationTests; AssessmentSecurityAndExpirationTests; DomainAndProgressUnitTests (question rules)

## Member 05 - Sameh

**Module: Programming & Evaluation Management**

Responsibilities:

* Programming Exercises.
* Code Submission.
* Submission Review.
* Instructor Reviews.
* Instructor Dashboard.
* Reporting & Statistics.

Main Responsibility: Managing programming exercises, code submissions, code reviews, instructor evaluations, and student performance reporting.

Branch: `feature/sameh-programming`  |  ZIP: `05_Sameh.zip`

Where this lives in the existing code:

* REST routes: api/exercises; api/submissions (incl. file download, start-review); api/reviews; api/reports (admin/instructor/student overview); api/dashboards/instructor (action only)
* Database entities: Exercise; Submission; SubmissionReview
* Services: PracticalAndReportingService (exercise/submission/review/report/instructor-dashboard parts; IPracticalAndReportingService)
* Frontend: features/exercises: PracticalWorkPage; features/submissions: InstructorSubmissionsPage; features/dashboards: InstructorDashboardPage, InstructorReportsPage, AdminReportsPage
* Tests: PracticalAndReportingTests; DomainAndProgressUnitTests (submission rules)
