import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { ProtectedRoute, RoleRedirect, RoleRoute } from '../components/navigation/RouteGuards';
import { Skeleton } from '../components/ui/UiPrimitives';

const LoginPage = lazy(() => import('../features/auth/pages/LoginPage'));
const RegisterPage = lazy(() => import('../features/auth/pages/RegisterPage'));

const StudentOverviewPage = lazy(() => import('../features/dashboards/pages/StudentOverviewPage'));
const MyLearningPage = lazy(() => import('../features/courses/pages/MyLearningPage'));
const CourseDetailPage = lazy(() => import('../features/courses/pages/CourseDetailPage'));
const PracticalWorkPage = lazy(() => import('../features/exercises/pages/PracticalWorkPage'));
const QuizzesListPage = lazy(() => import('../features/quizzes/pages/QuizzesListPage'));
const QuizRunnerPage = lazy(() => import('../features/quizzes/pages/QuizRunnerPage'));
const QuizResultPage = lazy(() => import('../features/quizzes/pages/QuizResultPage'));
const ResourceLibraryPage = lazy(() => import('../features/materials/pages/ResourceLibraryPage'));
const AchievementsPage = lazy(() => import('../features/dashboards/pages/AchievementsPage'));
const SubscriptionManagementPage = lazy(() => import('../features/subscriptions/pages/SubscriptionManagementPage'));

const InstructorDashboardPage = lazy(() => import('../features/dashboards/pages/InstructorDashboardPage'));
const InstructorCoursesPage = lazy(() => import('../features/courses/pages/InstructorCoursesPage'));
const QuestionBankPage = lazy(() => import('../features/quizzes/pages/QuestionBankPage'));
const QuizBuilderPage = lazy(() => import('../features/quizzes/pages/QuizBuilderPage'));
const InstructorSubmissionsPage = lazy(() => import('../features/submissions/pages/InstructorSubmissionsPage'));
const InstructorReportsPage = lazy(() => import('../features/dashboards/pages/InstructorReportsPage'));

const AdminDashboardPage = lazy(() => import('../features/dashboards/pages/AdminDashboardPage'));
const AdminUsersPage = lazy(() => import('../features/users/pages/AdminUsersPage'));
const AdminAcademicsPage = lazy(() => import('../features/courses/pages/AdminAcademicsPage'));
const AdminApprovalsPage = lazy(() => import('../features/materials/pages/AdminApprovalsPage'));
const AdminCommercialPage = lazy(() => import('../features/subscriptions/pages/AdminCommercialPage'));
const AdminCampaignsPage = lazy(() => import('../features/advertisements/pages/AdminCampaignsPage'));
const AdminReportsPage = lazy(() => import('../features/dashboards/pages/AdminReportsPage'));

const ProfileSettingsPage = lazy(() => import('../features/users/pages/ProfileSettingsPage'));
const NotificationsPage = lazy(() => import('../features/notifications/pages/NotificationsPage'));

function PageFallback() {
  return (
    <div style={{ padding: 24 }} className="stack-md">
      <Skeleton height={44} />
      <Skeleton height={220} />
    </div>
  );
}

export function AppRoutes() {
  return (
    <Suspense fallback={<PageFallback />}>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />

        <Route path="/app" element={<ProtectedRoute />}>
          <Route index element={<RoleRedirect />} />
          <Route path="profile" element={<ProfileSettingsPage />} />
          <Route path="notifications" element={<NotificationsPage />} />

          <Route element={<RoleRoute allowedRoles={['Student']} />}>
            <Route path="student/overview" element={<StudentOverviewPage />} />
            <Route path="student/learning" element={<MyLearningPage />} />
            <Route path="student/learning/:courseId" element={<CourseDetailPage />} />
            <Route path="student/practical" element={<PracticalWorkPage />} />
            <Route path="student/quizzes" element={<QuizzesListPage />} />
            <Route path="student/quizzes/:quizId/attempt" element={<QuizRunnerPage />} />
            <Route path="student/quizzes/attempts/:attemptId" element={<QuizResultPage />} />
            <Route path="student/library" element={<ResourceLibraryPage />} />
            <Route path="student/achievements" element={<AchievementsPage />} />
            <Route path="student/subscription" element={<SubscriptionManagementPage />} />
          </Route>

          <Route element={<RoleRoute allowedRoles={['Instructor']} />}>
            <Route path="instructor/dashboard" element={<InstructorDashboardPage />} />
            <Route path="instructor/courses" element={<InstructorCoursesPage />} />
            <Route path="instructor/questions" element={<QuestionBankPage />} />
            <Route path="instructor/quizzes" element={<QuizBuilderPage />} />
            <Route path="instructor/submissions" element={<InstructorSubmissionsPage />} />
            <Route path="instructor/reports" element={<InstructorReportsPage />} />
          </Route>

          <Route element={<RoleRoute allowedRoles={['Admin']} />}>
            <Route path="admin/dashboard" element={<AdminDashboardPage />} />
            <Route path="admin/users" element={<AdminUsersPage />} />
            <Route path="admin/academics" element={<AdminAcademicsPage />} />
            <Route path="admin/approvals" element={<AdminApprovalsPage />} />
            <Route path="admin/quizzes" element={<QuizBuilderPage />} />
            <Route path="admin/commercial" element={<AdminCommercialPage />} />
            <Route path="admin/campaigns" element={<AdminCampaignsPage />} />
            <Route path="admin/reports" element={<AdminReportsPage />} />
          </Route>
        </Route>

        <Route path="/" element={<Navigate to="/app" replace />} />
        <Route path="*" element={<Navigate to="/app" replace />} />
      </Routes>
    </Suspense>
  );
}
