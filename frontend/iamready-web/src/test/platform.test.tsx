import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ProtectedRoute, RoleRedirect, RoleRoute } from '../components/navigation/RouteGuards';
import { EmptyState, ErrorBanner, Modal, ProgressBar, Skeleton, StatusPill, ToastProvider } from '../components/ui/UiPrimitives';
import * as AuthModule from '../features/auth/AuthContext';
import LoginPage from '../features/auth/pages/LoginPage';
import RegisterPage from '../features/auth/pages/RegisterPage';
import AchievementsPage from '../features/dashboards/pages/AchievementsPage';
import PracticalWorkPage from '../features/exercises/pages/PracticalWorkPage';
import { ThemeProvider, useTheme } from '../hooks/useTheme';
import { I18nProvider, useI18n } from '../i18n/I18nContext';
import { apiClient } from '../services/apiClient';
import type { CurrentUser } from '../types/api';

function ThemeAndLocaleProbe() {
  const { theme, toggleTheme } = useTheme();
  const { locale, dir, toggleLocale, t, formatCurrency } = useI18n();
  return (
    <div>
      <span data-testid="theme-val">{theme}</span>
      <span data-testid="locale-val">{locale}</span>
      <span data-testid="dir-val">{dir}</span>
      <span data-testid="welcome-val">{t('welcomeBack')}</span>
      <span data-testid="currency-val">{formatCurrency(250)}</span>
      <button onClick={toggleTheme}>Switch Theme</button>
      <button onClick={toggleLocale}>Switch Language</button>
    </div>
  );
}

function renderWithProviders(ui: React.ReactNode, initialEntries: string[] = ['/']) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={qc}>
      <ThemeProvider>
        <I18nProvider>
          <ToastProvider>
            <MemoryRouter initialEntries={initialEntries}>{ui}</MemoryRouter>
          </ToastProvider>
        </I18nProvider>
      </ThemeProvider>
    </QueryClientProvider>,
  );
}

afterEach(() => {
  vi.restoreAllMocks();
});

describe('I AM READY Frontend Platform', () => {
  it('toggles dark/light theme and persists choice in localStorage', () => {
    renderWithProviders(<ThemeAndLocaleProbe />);
    expect(screen.getByTestId('theme-val')).toHaveTextContent('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');

    fireEvent.click(screen.getByRole('button', { name: 'Switch Theme' }));
    expect(screen.getByTestId('theme-val')).toHaveTextContent('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(window.localStorage.getItem('iamready.theme.v1')).toBe('light');
  });

  it('switches between English LTR and Arabic RTL with localized labels and currency formatting', () => {
    renderWithProviders(<ThemeAndLocaleProbe />);
    expect(screen.getByTestId('locale-val')).toHaveTextContent('en');
    expect(screen.getByTestId('dir-val')).toHaveTextContent('ltr');
    expect(document.documentElement.dir).toBe('ltr');
    expect(screen.getByTestId('currency-val')).toHaveTextContent('EGP 250.00');

    fireEvent.click(screen.getByRole('button', { name: 'Switch Language' }));
    expect(screen.getByTestId('locale-val')).toHaveTextContent('ar');
    expect(screen.getByTestId('dir-val')).toHaveTextContent('rtl');
    expect(document.documentElement.dir).toBe('rtl');
    expect(document.documentElement.lang).toBe('ar');
    expect(screen.getByTestId('welcome-val')).toHaveTextContent('مرحباً بعودتك');
    expect(screen.getByTestId('currency-val')).toHaveTextContent('ج.م');
    expect(window.localStorage.getItem('iamready.lang.v1')).toBe('ar');
  });

  it('validates login email and password with Zod before submitting', async () => {
    const loginSpy = vi.fn();
    vi.spyOn(AuthModule, 'useAuth').mockReturnValue({
      user: null,
      isLoading: false,
      isAuthenticated: false,
      login: loginSpy,
      registerStudent: vi.fn(),
      logout: vi.fn(),
      refreshUser: vi.fn(),
    });

    renderWithProviders(<LoginPage />, ['/login']);
    fireEvent.change(screen.getByLabelText('Email address'), { target: { value: 'bad-email' } });
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => {
      expect(screen.getByText('Enter a valid email address')).toBeInTheDocument();
      expect(screen.getByText('Password is required')).toBeInTheDocument();
    });
    expect(loginSpy).not.toHaveBeenCalled();
  });

  it('validates student registration password strength and provides academic year/semester options', async () => {
    const registerSpy = vi.fn();
    vi.spyOn(AuthModule, 'useAuth').mockReturnValue({
      user: null,
      isLoading: false,
      isAuthenticated: false,
      login: vi.fn(),
      registerStudent: registerSpy,
      logout: vi.fn(),
      refreshUser: vi.fn(),
    });

    renderWithProviders(<RegisterPage />, ['/register']);
    expect(screen.getByLabelText('Academic year')).toBeInTheDocument();
    expect(screen.getByLabelText('Semester')).toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Year 4' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Semester 2' })).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Password'), { target: { value: 'short' } });
    fireEvent.click(screen.getByRole('button', { name: 'Create account' }));

    await waitFor(() => {
      expect(screen.getByText('Password must be at least 8 characters')).toBeInTheDocument();
    });
    expect(registerSpy).not.toHaveBeenCalled();
  });

  it('enforces role route guard and prevents Student from entering Admin routes', () => {
    const mockStudent: CurrentUser = {
      id: 'stu-1',
      firstName: 'Nadia',
      lastName: 'Hassan',
      email: 'student@iamready.local',
      role: 'Student',
      status: 'Active',
      studentProfile: {
        academicYear: 3,
        semester: 1,
        collegeDetails: 'CS',
        currentStreakDays: 2,
        trackIds: [],
      },
    };

    vi.spyOn(AuthModule, 'useAuth').mockReturnValue({
      user: mockStudent,
      isLoading: false,
      isAuthenticated: true,
      login: vi.fn(),
      registerStudent: vi.fn(),
      logout: vi.fn(),
      refreshUser: vi.fn(),
    });

    renderWithProviders(
      <Routes>
        <Route path="/login" element={<div>Login View</div>} />
        <Route path="/app" element={<ProtectedRoute />}>
          <Route index element={<RoleRedirect />} />
          <Route element={<RoleRoute allowedRoles={['Student']} />}>
            <Route path="student/overview" element={<div>Student Overview Area</div>} />
          </Route>
          <Route element={<RoleRoute allowedRoles={['Admin']} />}>
            <Route path="admin/dashboard" element={<div>Forbidden Admin Area</div>} />
          </Route>
        </Route>
      </Routes>,
      ['/app/admin/dashboard'],
    );

    expect(screen.queryByText('Forbidden Admin Area')).not.toBeInTheDocument();
    expect(screen.getByText('Student Overview Area')).toBeInTheDocument();
  });

  it('renders PracticalWorkPage with CodeMirror 6 editor, language selection, and review feedback', async () => {
    vi.spyOn(apiClient, 'get').mockImplementation(async (url: string) => {
      if (url.startsWith('/exercises')) {
        return {
          data: {
            items: [
              {
                id: 'ex-1',
                courseId: 'c-1',
                courseCode: 'CS301',
                courseTitle: 'Frontend Dev',
                createdByUserId: 'inst-1',
                title: 'Queue Exercise',
                description: 'Implement FIFO queue',
                requirements: 'Preserve insertion order',
                defaultLanguage: 'TypeScript',
                starterCode: 'export class Queue {}',
                submissionsCount: 1,
                createdAtUtc: '2026-11-30T10:00:00Z',
              },
            ],
            page: 1,
            pageSize: 50,
            totalCount: 1,
            totalPages: 1,
          },
        };
      }
      if (url.startsWith('/submissions/my')) {
        return {
          data: {
            items: [
              {
                id: 'sub-1',
                studentId: 'stu-1',
                studentName: 'Alex',
                courseId: 'c-1',
                courseCode: 'CS301',
                exerciseId: 'ex-1',
                exerciseTitle: 'Queue Exercise',
                language: 'TypeScript',
                status: 'Accepted',
                attemptNumber: 1,
                latestScore: 95,
                submittedAtUtc: '2026-11-30T11:00:00Z',
              },
            ],
            page: 1,
            pageSize: 20,
            totalCount: 1,
            totalPages: 1,
          },
        };
      }
      return {
        data: {
          id: 'sub-1',
          studentId: 'stu-1',
          studentName: 'Alex',
          courseId: 'c-1',
          courseCode: 'CS301',
          exerciseId: 'ex-1',
          exerciseTitle: 'Queue Exercise',
          language: 'TypeScript',
          sourceCode: 'export class Queue {}',
          hasUploadedFile: false,
          status: 'Accepted',
          attemptNumber: 1,
          submittedAtUtc: '2026-11-30T11:00:00Z',
          reviews: [
            {
              id: 'rev-1',
              submissionId: 'sub-1',
              instructorId: 'inst-1',
              instructorName: 'Dr. Nadia',
              score: 95,
              comments: 'Well-typed FIFO queue.',
              resultStatus: 'Accepted',
              reviewDateUtc: '2026-11-30T12:00:00Z',
            },
          ],
        },
      };
    });

    renderWithProviders(<PracticalWorkPage />);

    await waitFor(() => {
      expect(screen.getByTestId('codemirror-wrapper')).toBeInTheDocument();
      expect(screen.getByLabelText('Programming language')).toBeInTheDocument();
      expect(screen.getByText('Well-typed FIFO queue.')).toBeInTheDocument();
      expect(screen.getByText('Score: 95%')).toBeInTheDocument();
    });
  });

  it('renders accessible ProgressBar, StatusPill, EmptyState, Skeleton, and ErrorBanner retry', () => {
    const retrySpy = vi.fn();
    render(
      <div>
        <ProgressBar value={68} tone="success" />
        <StatusPill status="Approved" />
        <StatusPill status="Pending" />
        <StatusPill status="Rejected" />
        <EmptyState title="No items" description="Nothing found." />
        <ErrorBanner message="Network failed" onRetry={retrySpy} />
        <Skeleton height={40} />
      </div>,
    );

    const bar = screen.getByRole('progressbar');
    expect(bar).toHaveAttribute('aria-valuenow', '68');
    expect(screen.getByText('Approved')).toBeInTheDocument();
    expect(screen.getByText('Pending')).toBeInTheDocument();
    expect(screen.getByText('Rejected')).toBeInTheDocument();
    expect(screen.getByText('No items')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(retrySpy).toHaveBeenCalledTimes(1);
  });

  it('localizes StatusPill labels into Arabic when locale is set to ar', () => {
    window.localStorage.setItem('iamready.lang.v1', 'ar');
    renderWithProviders(
      <div>
        <StatusPill status="Approved" />
        <StatusPill status="Pending" />
        <StatusPill status="Rejected" />
      </div>,
    );
    expect(screen.getByText('معتمد')).toBeInTheDocument();
    expect(screen.getByText('قيد المراجعة')).toBeInTheDocument();
    expect(screen.getByText('مرفوض')).toBeInTheDocument();
    window.localStorage.setItem('iamready.lang.v1', 'en');
  });

  it('closes Modal on Escape key for keyboard accessibility and translates Achievements badges in Arabic', async () => {
    const closeSpy = vi.fn();
    render(
      <Modal open title="Accessibility Dialog" onClose={closeSpy}>
        <div>Dialog body</div>
      </Modal>,
    );
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(closeSpy).toHaveBeenCalledTimes(1);

    vi.spyOn(apiClient, 'get').mockResolvedValueOnce({
      data: {
        overallProgressPercent: 60,
        activeTracksCount: 1,
        completedMaterialsCount: 2,
        learningStreakDays: 7,
        activeTracks: [],
        enrolledCourses: [],
        availableQuizzes: [],
        recentAttempts: [],
        recentSubmissions: [],
        currentSubscription: null,
        unreadNotificationsCount: 0,
        badges: [
          { code: 'first_lesson', title: 'First Step', description: 'Completed your first learning material', isUnlocked: true },
          { code: 'first_deploy', title: 'First Deploy', description: 'Got a practical programming submission accepted', isUnlocked: false },
        ],
      },
    });

    window.localStorage.setItem('iamready.lang.v1', 'ar');
    renderWithProviders(<AchievementsPage />);
    await waitFor(() => {
      expect(screen.getByText('الخطوة الأولى')).toBeInTheDocument();
      expect(screen.getByText('أول نشر برمجي')).toBeInTheDocument();
    });
    window.localStorage.setItem('iamready.lang.v1', 'en');
  });

  it('deduplicates concurrent refreshAccessTokenSingleFlight calls during StrictMode mount', async () => {
    const axiosMod = await import('axios');
    const postSpy = vi.spyOn(axiosMod.default, 'post').mockResolvedValueOnce({
      data: {
        accessToken: 'fresh-jwt',
        expiresAtUtc: '2026-12-31T00:00:00Z',
        user: {
          id: 'u-1',
          firstName: 'Nadia',
          lastName: 'Hassan',
          email: 'student@iamready.local',
          role: 'Student',
          status: 'Active',
        },
      },
    });

    const { refreshAccessTokenSingleFlight } = await import('../services/apiClient');
    const [r1, r2] = await Promise.all([refreshAccessTokenSingleFlight(), refreshAccessTokenSingleFlight()]);

    expect(r1).toBe('fresh-jwt');
    expect(r2).toBe('fresh-jwt');
    expect(postSpy).toHaveBeenCalledTimes(1);
  });

  it('renders QuizResultPage choice breakdown and QuizBuilderPage assigned question prefill', async () => {
    const { default: QuizResultPage } = await import('../features/quizzes/pages/QuizResultPage');
    const { default: QuizBuilderPage } = await import('../features/quizzes/pages/QuizBuilderPage');

    vi.spyOn(apiClient, 'get').mockImplementation(async (url: string) => {
      if (url.startsWith('/quiz-attempts/att-1')) {
        return {
          data: {
            attemptId: 'att-1',
            quizId: 'qz-1',
            quizTitle: 'DSA Checkpoint',
            kind: 'Practice',
            startTimeUtc: '2026-12-10T10:00:00Z',
            expiresAtUtc: '2026-12-10T10:15:00Z',
            submitTimeUtc: '2026-12-10T10:04:00Z',
            score: 100,
            status: 'Submitted',
            quizVersion: 2,
            questionResults: [
              {
                questionId: 'q-1',
                questionText: 'What is FIFO?',
                explanation: 'First In First Out',
                selectedChoiceIds: ['c-1'],
                correctChoiceIds: ['c-1'],
                isCorrect: true,
                choices: [
                  { choiceId: 'c-1', text: 'Queue order', isSelected: true, isCorrect: true },
                  { choiceId: 'c-2', text: 'Stack order', isSelected: false, isCorrect: false },
                ],
              },
            ],
          },
        };
      }
      if (url.startsWith('/courses')) {
        return { data: { items: [{ id: 'c-1', code: 'CS201', title: 'DSA' }], page: 1, pageSize: 50, totalCount: 1, totalPages: 1 } };
      }
      if (url === '/quizzes/qz-1') {
        return {
          data: {
            id: 'qz-1',
            courseId: 'c-1',
            courseCode: 'CS201',
            courseTitle: 'DSA',
            title: 'DSA Quiz',
            kind: 'Practice',
            difficulty: 'Easy',
            timeLimitMinutes: 15,
            isPublished: false,
            questionCount: 1,
            createdAtUtc: '2026-12-10T10:00:00Z',
            version: 2,
            questions: [{ questionId: 'q-1', order: 1, text: 'What is FIFO?', difficulty: 'Easy', allowMultiple: false, choices: [] }],
          },
        };
      }
      if (url.startsWith('/quizzes?')) {
        return {
          data: {
            items: [{
              id: 'qz-1',
              courseId: 'c-1',
              courseCode: 'CS201',
              courseTitle: 'DSA',
              title: 'DSA Quiz',
              kind: 'Practice',
              difficulty: 'Easy',
              timeLimitMinutes: 15,
              isPublished: false,
              questionCount: 1,
              createdAtUtc: '2026-12-10T10:00:00Z',
              version: 2,
            }],
            page: 1,
            pageSize: 50,
            totalCount: 1,
            totalPages: 1,
          },
        };
      }
      return {
        data: {
          items: [
            { id: 'q-1', courseId: 'c-1', courseCode: 'CS201', text: 'What is FIFO?', difficulty: 'Easy', status: 'Approved', choiceCount: 2, createdAtUtc: '2026-12-10T10:00:00Z' },
          ],
          page: 1,
          pageSize: 50,
          totalCount: 1,
          totalPages: 1,
        },
      };
    });

    renderWithProviders(
      <Routes>
        <Route path="/app/student/quizzes/attempts/:attemptId" element={<QuizResultPage />} />
      </Routes>,
      ['/app/student/quizzes/attempts/att-1'],
    );

    await waitFor(() => {
      expect(screen.getByText('Queue order')).toBeInTheDocument();
      expect(screen.getByText('Your choice')).toBeInTheDocument();
      expect(screen.getByText('v2')).toBeInTheDocument();
    });

    renderWithProviders(<QuizBuilderPage />);
    await waitFor(() => expect(screen.getByText('DSA Quiz')).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Questions' }));
    await waitFor(() => {
      const checkbox = screen.getByRole('checkbox') as HTMLInputElement;
      expect(checkbox.checked).toBe(true);
    });
  });
});
