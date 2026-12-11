# I AM READY — Final Engineering Repair Report

## 1. Defects Found & Root Causes

1. **Vulnerable Transitive Dependency (`NU1903`) & EF Tool Version Skew**
   - **Root Cause**: `Microsoft.Bcl.Cryptography` `10.0.2` was resolved transitively with known advisory `GHSA-jhxf-6qff-p2jg`; global `dotnet-ef` was `10.0.15` while runtime packages were `10.0.16`.
   - **Repair**: Added explicit `Microsoft.Bcl.Cryptography` `10.0.16` package reference in `IAmReady.Infrastructure.csproj` and updated global `dotnet-ef` to `11.0.1`.
2. **Non-Atomic Refresh Token Rotation & React `<StrictMode>` Double-Refresh Race**
   - **Root Cause**: `AuthService.RefreshAsync` rotated refresh tokens without a DB transaction or lock, while `AuthContext.tsx` called `/auth/refresh` directly instead of `refreshAccessTokenSingleFlight()`, causing `<StrictMode>` double mounts to race and revoke tokens.
   - **Repair**: Wrapped `RefreshAsync` in `_uow.ExecuteInTransactionAsync` + `sp_getapplock` (`auth-refresh:{hash}`), added `RefreshToken.RowVersion`, and updated `AuthContext.tsx` to use `refreshAccessTokenSingleFlight()` + `onAuthExpired`.
3. **Stale JWT Claims & Algorithm/Lifetime Validation Gaps**
   - **Root Cause**: `ActiveUserRequirement` checked user active status without verifying the JWT `role` claim against `AspNetUserRoles`; role updates left refresh tokens active; JWT validation did not pin `HmacSha256` or positive lifetimes.
   - **Repair**: Updated `ActiveUserRequirement` to fail on DB role mismatch, revoked active `RefreshTokens` on role change, blocked admin self-deactivation/self-demotion, pinned `HmacSha256`, and validated `AccessTokenMinutes > 0` / `RefreshTokenDays > 0`.
4. **Missing Assessment Versioning, Snapshot Grading & Concurrent Submit Controls**
   - **Root Cause**: Editing a quiz mutated the live question list without versioning or snapshotting active attempts, and concurrent `POST /quiz-attempts/{id}/submit` calls had no per-attempt lock or `RowVersion` conflict mapping.
   - **Repair**: Added `Quiz.Version`, `Quiz.BumpVersion()`, `Attempt.QuizVersion`, `Attempt.QuestionSnapshotJson`, and `RowVersion` tokens (migration `20261210140903_AddVersioningSnapshotsAndConcurrencyTokens`); serialized `SubmitAttemptAsync` with `sp_getapplock`; graded and rendered from the attempt snapshot; mapped `DbUpdateConcurrencyException` to `409 Conflict`.
5. **Unnecessary `ProductionGateway` & Webhook Complexity vs. Mock-Only Requirement**
   - **Root Cause**: `ProductionPaymentGatewayStrategy`, `ProcessWebhookAsync`, and `[HttpPost("webhook/{provider}")]` remained wired alongside `SandboxSimulator`, and `appsettings.json` defaulted `SandboxEnabled` to `false`.
   - **Repair**: Removed `ProductionPaymentGatewayStrategy`, `ProductionGatewayOptions`, and the external webhook endpoint/contract; kept `SandboxSimulator` as the sole simulated payment provider with `SandboxEnabled: true`.
6. **Paid Content & Campaign Targeting Leaks**
   - **Root Cause**: `MaterialAndProgressService.MapMaterialsAsync` exposed `ExternalUrl` on `Premium` materials to Free students; `AdvertisementService.GetCampaignsAsync` ignored student enrolled tracks when `trackId` was omitted; `StudentOverviewPage.tsx` fell back to `campaigns.items[0]`.
   - **Repair**: Redacted `ExternalUrl` for non-Premium students on `Premium` materials; restricted instructor material listing; filtered student campaigns to `StudentTracks`; removed the untargeted frontend fallback.
7. **Progress Counting, Enrollment & Practical Submission Concurrency**
   - **Root Cause**: `GetMyTracksAsync` and `GetCourseProgressAsync` counted non-submitted/unpublished quiz attempts; `EnrollAsync` and `CreateSubmissionAsync` lacked `sp_getapplock` serialization; `CreateSubmissionAsync` could leave orphan files on DB failure.
   - **Repair**: Filtered progress quiz counts to `AttemptStatus.Submitted && a.Quiz.IsPublished`; serialized `EnrollAsync` and `CreateSubmissionAsync` with `sp_getapplock`; added DB-failure file cleanup and extended null-byte/MIME upload checks in `LocalFileStorageAdapter`.
8. **Frontend Workflow, Validation, RTL & Responsive Gaps**
   - **Root Cause**: `QuizBuilderPage` reset `selectedQuestionIds` on open; `QuizRunnerPage` allowed StrictMode double-start and timer/manual submit races; `QuizResultPage` didn't render choice breakdowns; `SubscriptionManagementPage` lacked `Idempotency-Key`, Pending payment resume, and Renew; `AdminCommercialPage` hardcoded refund reason; directional icons didn't mirror in RTL; multiple forms lacked client-side validation and delete/deactivate confirmations.
   - **Repair**: Fixed all listed React/CSS issues across 18 frontend files with full EN/AR translation parity.

---

## 2. Files Changed

- **Backend**: `IAmReady.Infrastructure.csproj`, `appsettings.json`, `PlatformOptions.cs`, `IdentityEntities.cs`, `AssessmentEntities.cs`, `CommercialEntities.cs`, `PracticalEntities.cs`, `UserDtos.cs`, `AssessmentDtos.cs`, `AdvertisementDtos.cs`, `CommercialDtos.cs`, `DependencyInjection.cs`, `Persistence/Configurations/{Identity,Assessment,Commercial,Practical}Configurations.cs`, `Persistence/Migrations/20261210140903_AddVersioningSnapshotsAndConcurrencyTokens*`, `LocalFileStorageAdapter.cs`, `Services/{AuthService,UserManagementService,AcademicService,MaterialAndProgressService,AssessmentAndNotificationService,PracticalAndReportingService,CommercialAndAdsServices}.cs`, `API/Program.cs`, `API/Security/JwtConfigurationValidator.cs`, `API/Authorization/ActiveUserRequirement.cs`, `API/Middleware/ExceptionHandlingMiddleware.cs`, `API/Controllers/CommercialAndAdsControllers.cs`.
- **Tests**: `JwtAndAuthHardeningTests.cs`, `AssessmentSecurityAndExpirationTests.cs`, `MaterialsAndFilesTests.cs`, `AcademicModuleTests.cs`, `CommercialAndAdsTests.cs`, `src/test/platform.test.tsx`.
- **Frontend**: `types/api.ts`, `services/apiClient.ts`, `features/auth/AuthContext.tsx`, `i18n/translations.ts`, `components/ui/UiPrimitives.module.css`, `layouts/AppShell.module.css`, `layouts/AuthLayout.tsx`, `QuizBuilderPage.tsx`, `QuizRunnerPage.tsx`, `QuizResultPage.tsx`, `QuizzesListPage.tsx`, `QuestionBankPage.tsx`, `PracticalWorkPage.tsx`, `InstructorSubmissionsPage.tsx`, `InstructorCoursesPage.tsx`, `SubscriptionManagementPage.tsx`, `AdminCommercialPage.tsx`, `StudentOverviewPage.tsx`, `AdminCampaignsPage.tsx`, `CourseDetailPage.tsx`, `MyLearningPage.tsx`, `AdminAcademicsPage.tsx`, `AdminUsersPage.tsx`, `AdminApprovalsPage.tsx`.
- **Docs**: `README.md`, `docs/database/schema.sql`, `docs/requirements/requirements-traceability.md`, `docs/final/{SRS-TRACEABILITY-REPORT,FINAL-REPAIR-REPORT,FINAL-TEST-REPORT}.md`.

---

## 3. What Was Not Changed & Why

- **Clean Architecture & Entity Naming**: Preserved the 5-project layout (`Domain`, `Application`, `Infrastructure`, `API`, `Tests`), existing REST routes, and visual design tokens/components to avoid breaking API consumers or UI identity.
- **No Real Payment Gateway / No AI**: Intentionally excluded per SRS §40 and the mock-only payment requirement.

---

## 4. Known Limitations

- Practical exercises store and review submitted source code and files without executing untrusted user code on the server.
- Payments operate strictly in simulated mode (`SandboxSimulator`).
