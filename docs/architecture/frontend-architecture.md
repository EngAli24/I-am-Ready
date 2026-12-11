# I AM READY — Frontend Architecture

**Framework:** React 18+ + TypeScript + Vite  
**Server State:** TanStack Query v5  
**HTTP Client:** Axios with single-flight silent refresh interceptor  
**Forms & Validation:** React Hook Form + Zod  
**Routing:** React Router v7 (lazy-loaded route chunks per feature)  
**Icons:** Lucide React (`lucide-react`)  
**Styling:** Centralized CSS Custom Properties (`tokens.css`) + CSS Modules (`*.module.css`)

---

## 1. Directory & Feature Structure

```text
frontend/iamready-web/
├── index.html
├── package.json
├── vite.config.ts
└── src/
    ├── app/
    │   ├── App.tsx                  # QueryClientProvider, AuthProvider, ThemeProvider, ToastProvider
    │   ├── router.tsx               # Lazy-loaded routes + RoleRoute guards
    │   └── queryClient.ts           # TanStack Query defaults (staleTime, retry, error handling)
    ├── components/
    │   ├── ui/                      # Button, Card, DataTable, Badge, Input, Select, Textarea, Modal, ConfirmDialog, ProgressBar, Tabs, Skeleton, EmptyState, ErrorBanner, Toast
    │   ├── feedback/                # PageLoader, ErrorBoundary, StatusPill
    │   └── navigation/              # ProtectedRoute, RoleRoute, RoleRedirect
    ├── layouts/
    │   ├── AuthLayout.tsx           # Focused login/register shell preserving dark/light tokens
    │   ├── AppShell.tsx             # Persistent sidebar + top header + responsive drawer + main viewport
    │   └── sidebarNavConfig.ts      # Role-specific navigation groups (Student, Instructor, Admin)
    ├── features/
    │   ├── auth/                    # LoginPage, RegisterPage, authService, authStore (in-memory token)
    │   ├── users/                   # ProfileSettingsPage, AdminUsersPage, AdminRolesPage
    │   ├── tracks/                  # TracksManagementModal/Page, StudentTrackSelector
    │   ├── courses/                 # MyLearningPage, CourseDetailPage, AdminCoursesPage
    │   ├── materials/               # ResourceLibraryPage, MaterialUploadModal, AdminMaterialApprovalsPage, TagManager
    │   ├── quizzes/                 # QuizzesListPage, QuizRunnerPage, QuizResultPage, QuestionBankPage, QuizBuilderPage
    │   ├── exercises/               # PracticalWorkPage, ExerciseManagerPage
    │   ├── submissions/             # SubmissionHistory, InstructorReviewQueuePage, SubmissionReviewDrawer
    │   ├── subscriptions/           # SubscriptionManagementPage, PlanCatalogModal, AdminPlansSubscriptionsPage
    │   ├── payments/                # PaymentHistoryList, ReceiptModal, SandboxCheckoutDialog, AdminPaymentsPage
    │   ├── notifications/           # NotificationPopover, NotificationsPage
    │   ├── advertisements/          # AdBannerSlot (track-targeted), AdminCampaignsPage
    │   └── dashboards/              # StudentOverviewPage, AchievementsPage, InstructorDashboardPage, AdminDashboardPage, ReportsPage
    ├── hooks/                       # useTheme, useDebounce, usePagination, useDocumentTitle
    ├── services/
    │   ├── apiClient.ts             # Axios instance, Bearer injection, 401 refresh queue
    │   └── queryKeys.ts             # Centralized query key factory
    ├── types/                       # Shared TypeScript interfaces matching API DTOs (no excessive `any`)
    ├── utils/                       # formatCurrencyEgp, formatDateUtc, downloadBlob, errorParser
    └── styles/
        ├── tokens.css               # Light & Dark design tokens
        ├── global.css               # Reset, typography, scrollbar, focus rings
        └── utilities.css            # Layout helpers
```

Each feature folder adheres to a strict internal layout:
- `api/` or `*Service.ts` (typed Axios calls)
- `hooks/` (`useQuery` / `useMutation` wrappers with cache invalidation)
- `schemas/` (Zod validation schemas)
- `types/` (feature DTOs)
- `components/` (presentational + form components)
- `pages/` (route targets)

---

## 2. State Separation Strategy

1. **Authentication State (`AuthContext` — in-memory only)**:
   - Holds `accessToken` in a JavaScript module/ref + `currentUser` summary in React state.
   - **Never stores JWT access tokens or refresh tokens in `localStorage` or `sessionStorage`.**
   - On initial app load (`advanced-init-once` pattern), calls `POST /api/auth/refresh` (sending the `HttpOnly` cookie automatically via `withCredentials: true`). If valid, populates `accessToken` + `GET /api/auth/me`.
   - Axios response interceptor handles `401 Unauthorized` by queuing concurrent failed requests behind a single refresh promise (`single-flight refresh`) so parallel queries don't trigger token-reuse revocation!
2. **Server State (TanStack Query)**:
   - Manages all domain data (dashboards, tracks, courses, materials, quizzes, submissions, subscriptions, payments, notifications, reports).
   - Eliminates request waterfalls (`async-parallel` via concurrent `useQuery` hooks and server-aggregated dashboard DTOs).
   - Optimistic or instant invalidation on mutations (e.g., bookmark toggle, completion toggle, mark notification read, review submission).
3. **Local UI State**:
   - Component-local `useState` / `useReducer` for modals, tabs, accordion chapters, quiz countdown display, code editor buffer, and filter inputs (`useDeferredValue` / debounced search).
   - `ThemeContext` stores only `'dark' | 'light'` preference in `localStorage` (`iamready.theme`, versioned) and toggles `[data-theme="light"]` / `[data-theme="dark"]` on `document.documentElement`.

---

## 3. Routing & Role-Based Navigation

| Route | Allowed Roles | Component |
| :--- | :--- | :--- |
| `/login`, `/register` | Public (redirect if authenticated) | `LoginPage`, `RegisterPage` |
| `/app` | Authenticated | Redirects by role (`/app/student/overview`, `/app/instructor/dashboard`, `/app/admin/dashboard`) |
| `/app/student/overview` | `Student` | `StudentOverviewPage` |
| `/app/student/learning` | `Student` | `MyLearningPage` (Tracks + Enrolled Courses + Catalog) |
| `/app/student/learning/:courseId` | `Student` | `CourseDetailPage` (Chapters + Materials + Completion) |
| `/app/student/practical` | `Student` | `PracticalWorkPage` (Exercises + Code Editor + Submission Status & Review) |
| `/app/student/quizzes` | `Student` | `QuizzesListPage` |
| `/app/student/quizzes/:quizId/attempt` | `Student` | `QuizRunnerPage` (Timer + Multi/Single Select + Submit) |
| `/app/student/quizzes/attempts/:attemptId` | `Student` | `QuizResultPage` (Score + Explanations) |
| `/app/student/library` | `Student` | `ResourceLibraryPage` (Search, Type/Access/Tag filters, Bookmark, Download) |
| `/app/student/achievements` | `Student` | `AchievementsPage` (Progress summary, Badges, Completed Tracks) |
| `/app/student/subscription` | `Student` | `SubscriptionManagementPage` (Current Plan, Upgrade, Payment History, Receipt, Cancel) |
| `/app/instructor/dashboard` | `Instructor` | `InstructorDashboardPage` |
| `/app/instructor/courses` | `Instructor` | `InstructorCoursesPage` (Courses, Chapters, Materials, Exercises) |
| `/app/instructor/questions` | `Instructor` | `QuestionBankPage` |
| `/app/instructor/quizzes` | `Instructor` | `QuizBuilderPage` |
| `/app/instructor/submissions` | `Instructor` | `InstructorSubmissionsPage` (Queue + Code Viewer + Review Form) |
| `/app/instructor/reports` | `Instructor` | `InstructorReportsPage` |
| `/app/admin/dashboard` | `Admin` | `AdminDashboardPage` |
| `/app/admin/users` | `Admin` | `AdminUsersPage` (Users, Roles, Status) |
| `/app/admin/academics` | `Admin` | `AdminAcademicsPage` (Tracks, Courses, Chapters, Instructor Assignment) |
| `/app/admin/approvals` | `Admin` | `AdminApprovalsPage` (Material Approvals, Question Approvals, Tags) |
| `/app/admin/quizzes` | `Admin` | `AdminQuizzesPage` |
| `/app/admin/commercial` | `Admin` | `AdminCommercialPage` (Plans, Subscriptions, Payments, Refunds) |
| `/app/admin/campaigns` | `Admin` | `AdminCampaignsPage` (Advertisement Campaigns & Events) |
| `/app/admin/reports` | `Admin` | `AdminReportsPage` |
| `/app/profile` | All Authenticated | `ProfileSettingsPage` |
| `/app/notifications` | All Authenticated | `NotificationsPage` |

---

## 4. Performance Rules Applied (`vercel-react-best-practices`)

- **No barrel imports (`bundle-barrel-imports`)**: Direct component/icon imports (`import { BookOpen } from 'lucide-react'` or direct file paths; avoid re-exporting entire feature trees).
- **Route-level code splitting (`bundle-dynamic-imports`)**: Every page loaded via `React.lazy()` + `Suspense` with skeleton fallback.
- **No waterfall fetching (`async-parallel`)**: Dashboard and detail views use single aggregate endpoints or parallel TanStack queries.
- **Render optimization (`rerender-memo`, `rerender-derived-state`)**: Memoized table rows and choice cards; primitive dependencies in `useEffect`; ternary conditionals (`cond ? <A /> : null`) instead of `&&` on numeric counts.
- **List virtualization / server pagination (`data-pagination`)**: All large collections (materials, questions, submissions, payments, users) use server-side pagination and filtering.

---

## 5. Form Validation & Error Handling

- Every form uses `react-hook-form` with `@hookform/resolvers/zod`.
- Shared Zod rules mirror backend FluentValidation:
  - Email format, password policy (`>= 8` chars, upper, lower, digit, special char)
  - Academic Year (`1–5`), Semester (`1–2`)
  - Question choices count (`3–5`) and `>= 1` marked correct
  - Quiz `timeLimitMinutes > 0`
  - Review `score` (`0–100`) and non-empty `comments`
- Server `400 ValidationProblemDetails` field errors map back into `setError()` on the active form, while network/403/409/500 errors render accessible toast notifications + inline `ErrorBanner` with retry actions.
