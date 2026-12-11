# I AM READY — Five-Member Team Integration Plan

This plan coordinates parallel development across the five team members so all modules merge into **one integrated ASP.NET Core + React + SQL Server platform** with zero conflicting schemas, DTOs, or UI designs.

---

## 1. Team Ownership Matrix

| Member | Owned Backend Modules & Entities | Owned Frontend Features | Shared Responsibilities |
| :--- | :--- | :--- | :--- |
| **Member 1 – Ali Mostafa Hood Helmy** *(Architecture & Integration Lead)* | `ApplicationUser`, `StudentProfile`, `RefreshToken`, `AuditLog`, `Plan`, `Subscription`, `Payment`, `AdCampaign`, `AdEvent` (`Auth`, `Users`, `Roles`, `Plans`, `Subscriptions`, `Payments`, `Advertisements`), Solution Foundation, DI, Middleware | `auth`, `users` (`ProfileSettings`, `AdminUsers`, `AdminRoles`), `subscriptions`, `payments`, `advertisements`, `AppShell`, `tokens.css`, `apiClient.ts` | Owns `AppDbContext` migrations coordination, shared DTO contracts, `IAmReady.Domain` base abstractions, and PR merge gate |
| **Member 2 – Basma** | `Track`, `StudentTrack`, `Course`, `CourseInstructor`, `Chapter`, `Enrollment` (`Tracks`, `Courses`, `Chapters`, `Enrollments`) | `tracks`, `courses` (`MyLearning`, `CourseDetail`, `AdminAcademics`) | Exposes `IEnrollmentQueryService` & `ICourseAuthorizationService` for Members 3, 4, 5 |
| **Member 3 – Sama** | `Material`, `Tag`, `MaterialTag`, `StudentMaterial`, `ILocalFileStorageAdapter` (`Materials`, `Tags`, `Progress` material endpoints) | `materials` (`ResourceLibrary`, `MaterialUploadModal`, `AdminApprovalsPage` material tab, `TagManager`) | Exposes `IMaterialProgressService` & file storage helpers (used by Member 5 for code file uploads) |
| **Member 4 – Noura** | `Question`, `Choice`, `Quiz`, `QuizQuestion`, `Attempt`, `AttemptAnswer`, `Notification` | `quizzes` (`QuizzesList`, `QuizRunner`, `QuizResult`, `QuestionBank`, `QuizBuilder`), `notifications` | Consumes `ISubscriptionAccessService` (Member 1) for daily practice limits & emits/handles `Notification` domain events |
| **Member 5 – Sameh** | `Exercise`, `Submission`, `SubmissionReview`, `ProgressTracking` (`CourseProgress` formula), `Dashboards`, `Reports` | `exercises`, `submissions` (`PracticalWork`, `InstructorSubmissions`, `ReviewDrawer`), `dashboards` (`StudentOverview`, `Achievements`, `InstructorDashboard`, `AdminDashboard`), `reports` | Consumes progress/quiz/submission read services across Members 1–4 for unified Dashboards and Reports |

---

## 2. Shared Entity & Contract Governance

1. **Single `AppDbContext` & Single Migration Owner**:
   - Entity classes and Fluent API `IEntityTypeConfiguration<T>` files are split cleanly by module (`Infrastructure/Persistence/Configurations/<Module>/`).
   - Only **Member 1 (Integration Lead)** generates/commits consolidated EF Core migrations after entity configuration PRs pass build & schema review—preventing conflicting migration snapshot histories.
2. **No Duplicate Entities or Auth Systems**:
   - Every module references `ApplicationUser.Id` (`Guid`) and `StudentProfile.StudentId` (`Guid`). No module defines separate `Student` or `User` tables.
3. **Contract-First Integration**:
   - All DTOs live in `IAmReady.Application/Features/<Module>/DTOs/` and match `docs/api/api-contracts.md`.
   - Frontend TypeScript types in `src/features/<module>/types/` mirror backend DTOs 1:1.
4. **Shared Design System**:
   - All frontend pages consume `AppShell`, `src/styles/tokens.css`, and `src/components/ui/*`. No module introduces standalone CSS color palettes or separate layout shells.

---

## 3. Cross-Module Integration Dependencies

```text
Phase 3 Foundation (Member 1)
   ├──► Member 2 (Tracks, Courses, Chapters, Enrollments)
   │       ├──► Member 3 (Materials, Tags, Material Progress, Files)
   │       ├──► Member 4 (Question Bank, Quizzes, Attempts, Notifications)
   │       └──► Member 5 (Exercises, Submissions, Reviews)
   └──► Member 1 (Plans, Subscriptions, Payments) ──► Member 3 (Premium Material Access) & Member 4 (Practice Attempt Quota)
                                                           └──► Member 5 (Unified Dashboards, Progress Formula, Reports)
```

---

## 4. Branch Strategy, Merge Rules & Conflict Resolution

- **Branch Naming**:
  - `main` — protected, always green (build + unit/integration tests + frontend build).
  - `integration` — pre-release integration branch where feature branches merge.
  - `feat/m1-auth-commercial`, `feat/m2-academics`, `feat/m3-materials-library`, `feat/m4-assessment-notifications`, `feat/m5-practical-reports`.
- **Integration Sequence (Waves)**:
  - **Wave 1 (Foundation)**: Member 1 merges solution skeleton, Identity/JWT, `AppDbContext` base, `UnitOfWork`, `tokens.css`, `AppShell`, `apiClient`.
  - **Wave 2 (Core Academic)**: Member 2 merges Tracks/Courses/Chapters/Enrollments -> Member 1 runs consolidated Migration #2.
  - **Wave 3 (Content, Assessment, Practical & Commercial in parallel)**: Members 3, 4, 5, and 1 (Commercial) implement against Wave 2 contracts -> Migration #3 consolidated -> Frontend feature wiring.
  - **Wave 4 (Dashboards, Reports, Ads & E2E)**: Member 5 integrates Dashboards & Reports; full Playwright E2E and security verification on `integration` -> merge to `main`.
- **Merge Rules**:
  - Zero direct pushes to `main`.
  - Every PR requires: (1) green `dotnet test` + `npm run build`, (2) DTO/API contract parity check against `docs/api/api-contracts.md`, (3) RBAC policy check against `docs/architecture/authorization-matrix.md`, and (4) Integration Lead approval for any shared `Domain` or `Persistence/Configurations` change.
- **Conflict Resolution**:
  - Cross-module read dependencies go through Application interfaces (`ISubscriptionAccessService`, `IEnrollmentQueryService`), never direct cross-module repository coupling.
  - Any schema adjustment requires updating `docs/database/database-design.md` and `docs/database/erd.mmd` in the same PR.
