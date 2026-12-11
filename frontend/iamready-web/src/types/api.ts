export type UserRole = 'Student' | 'Instructor' | 'Admin';
export type UserStatus = 'Active' | 'Inactive';
export type MaterialType = 'Lecture' | 'Syllabus' | 'PastExam' | 'Reference' | 'CodeTemplate';
export type MaterialAccessLevel = 'Free' | 'Premium';
export type MaterialStatus = 'Pending' | 'Approved' | 'Cancelled';
export type QuestionDifficulty = 'Easy' | 'Medium' | 'Hard';
export type QuestionStatus = 'Draft' | 'Approved';
export type QuizKind = 'Official' | 'Practice';
export type AttemptStatus = 'InProgress' | 'Submitted' | 'Expired';
export type SubmissionStatus = 'Submitted' | 'UnderReview' | 'Accepted' | 'Rejected' | 'NeedsRevision';
export type ReviewResultStatus = 'Accepted' | 'Rejected' | 'NeedsRevision';
export type PlanTier = 'Free' | 'Premium';
export type SubscriptionStatus = 'PendingPayment' | 'Active' | 'Cancelled' | 'Expired';
export type PaymentStatus = 'Pending' | 'Paid' | 'Failed' | 'Refunded' | 'Cancelled';
export type AdCampaignStatus = 'Draft' | 'Active' | 'Paused' | 'Ended';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  nextCursor?: string | null;
}

export interface UserSummary {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string | null;
  role: UserRole;
  status: UserStatus;
  collegeDetails?: string | null;
  photoUrl?: string | null;
  createdAtUtc: string;
}

export interface StudentAcademicSummary {
  academicYear: number;
  semester: number;
  collegeDetails: string;
  currentStreakDays: number;
  trackIds: string[];
}

export interface ActivePlanSummary {
  subscriptionId: string;
  planId: string;
  planName: string;
  tier: PlanTier;
  priceInEgp: number;
  dailyPracticeAttempts: number;
  isUnlimitedPractice: boolean;
  startDateUtc: string;
  endDateUtc: string;
  cancelAtPeriodEnd: boolean;
}

export interface CurrentUser {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber?: string | null;
  role: UserRole;
  status: UserStatus;
  collegeDetails?: string | null;
  photoUrl?: string | null;
  studentProfile?: StudentAcademicSummary | null;
  activeSubscription?: ActivePlanSummary | null;
}

export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: UserSummary;
}

export interface TrackSummary {
  id: string;
  name: string;
  description: string;
  categoryLabel: string;
  courseCount: number;
  createdAtUtc: string;
}

export interface StudentTrackProgress {
  trackId: string;
  trackName: string;
  categoryLabel: string;
  completedActivities: number;
  totalActivities: number;
  progressPercent: number;
  joinedAtUtc: string;
}

export interface CourseSummary {
  id: string;
  trackId: string;
  trackName: string;
  code: string;
  title: string;
  description: string;
  creditHours: number;
  estimatedMinutes: number;
  academicYear: number;
  semester: number;
  chapterCount: number;
  enrolledStudentsCount: number;
  isEnrolled: boolean;
}

export interface ChapterDto {
  id: string;
  courseId: string;
  number: number;
  title: string;
  materialCount: number;
}

export interface CourseDetail extends CourseSummary {
  instructors: { id: string; fullName: string; email: string }[];
  chapters: ChapterDto[];
}

export interface EnrollmentDto {
  id: string;
  studentId: string;
  studentName: string;
  courseId: string;
  courseCode: string;
  courseTitle: string;
  trackName: string;
  enrollmentDateUtc: string;
  isActive: boolean;
}

export interface TagDto {
  id: string;
  name: string;
  materialCount: number;
}

export interface MaterialDto {
  id: string;
  courseId: string;
  courseCode: string;
  courseTitle: string;
  chapterId?: string | null;
  chapterTitle?: string | null;
  uploadedByUserId: string;
  uploadedByName: string;
  title: string;
  type: MaterialType;
  accessLevel: MaterialAccessLevel;
  isExternalLink: boolean;
  externalUrl?: string | null;
  originalFileName?: string | null;
  fileSizeBytes?: number | null;
  status: MaterialStatus;
  viewCount: number;
  downloadCount: number;
  isBookmarked: boolean;
  isCompleted: boolean;
  tags: TagDto[];
  createdAtUtc: string;
}

export interface CourseProgressDto {
  courseId: string;
  completedMaterials: number;
  totalMaterials: number;
  materialsPercent: number;
  completedQuizzes: number;
  totalQuizzes: number;
  quizzesPercent: number;
  acceptedExercises: number;
  totalExercises: number;
  exercisesPercent: number;
  overallPercent: number;
}

export interface ChoiceDto {
  id: string;
  text: string;
  isCorrect: boolean;
  displayOrder: number;
}

export interface StudentChoiceDto {
  id: string;
  text: string;
  displayOrder: number;
}

export interface QuestionDto {
  id: string;
  courseId: string;
  courseCode: string;
  chapterId?: string | null;
  chapterTitle?: string | null;
  text: string;
  difficulty: QuestionDifficulty;
  status: QuestionStatus;
  choiceCount: number;
  createdAtUtc: string;
}

export interface QuestionDetail extends QuestionDto {
  explanation?: string | null;
  choices: ChoiceDto[];
}

export interface QuizSummary {
  id: string;
  courseId: string;
  courseCode: string;
  courseTitle: string;
  title: string;
  kind: QuizKind;
  difficulty: QuestionDifficulty;
  timeLimitMinutes: number;
  isPublished: boolean;
  publishDateUtc?: string | null;
  questionCount: number;
  createdAtUtc: string;
  version?: number;
}

export interface QuizQuestionItem {
  questionId: string;
  order: number;
  text: string;
  difficulty: QuestionDifficulty;
  allowMultiple: boolean;
  choices: StudentChoiceDto[];
}

export interface QuizDetail extends QuizSummary {
  questions: QuizQuestionItem[];
}

export interface ActiveQuizAttempt {
  attemptId: string;
  quizId: string;
  quizTitle: string;
  kind: QuizKind;
  timeLimitMinutes: number;
  startTimeUtc: string;
  expiresAtUtc: string;
  remainingDailyPracticeAttempts: number;
  isUnlimitedPractice: boolean;
  questions: QuizQuestionItem[];
  quizVersion?: number;
}

export interface QuizAttemptSummary {
  attemptId: string;
  quizId: string;
  quizTitle: string;
  courseCode: string;
  kind: QuizKind;
  startTimeUtc: string;
  submitTimeUtc?: string | null;
  score?: number | null;
  status: AttemptStatus;
}

export interface QuizAttemptResult {
  attemptId: string;
  quizId: string;
  quizTitle: string;
  kind: QuizKind;
  startTimeUtc: string;
  expiresAtUtc: string;
  submitTimeUtc?: string | null;
  score?: number | null;
  status: AttemptStatus;
  quizVersion?: number;
  questionResults: {
    questionId: string;
    questionText: string;
    explanation?: string | null;
    selectedChoiceIds: string[];
    correctChoiceIds: string[];
    isCorrect: boolean;
    choices?: {
      choiceId: string;
      text: string;
      isSelected: boolean;
      isCorrect: boolean;
    }[] | null;
  }[];
}

export interface NotificationDto {
  id: string;
  userId: string;
  type: string;
  title: string;
  body: string;
  isRead: boolean;
  createdAtUtc: string;
}

export interface ExerciseDto {
  id: string;
  courseId: string;
  courseCode: string;
  courseTitle: string;
  createdByUserId: string;
  title: string;
  description: string;
  requirements: string;
  defaultLanguage: string;
  starterCode?: string | null;
  submissionCount: number;
  createdAtUtc: string;
}

export interface SubmissionReviewDto {
  id: string;
  submissionId: string;
  instructorId: string;
  instructorName: string;
  score: number;
  comments: string;
  resultStatus: ReviewResultStatus;
  reviewDateUtc: string;
}

export interface SubmissionSummary {
  id: string;
  studentId: string;
  studentName: string;
  courseId: string;
  courseCode: string;
  exerciseId: string;
  exerciseTitle: string;
  language: string;
  status: SubmissionStatus;
  attemptNumber: number;
  latestScore?: number | null;
  submittedAtUtc: string;
}

export interface SubmissionDetail extends SubmissionSummary {
  sourceCode?: string | null;
  originalFileName?: string | null;
  hasUploadedFile: boolean;
  notes?: string | null;
  reviews: SubmissionReviewDto[];
}

export interface PlanDto {
  id: string;
  name: string;
  description?: string | null;
  tier: PlanTier;
  priceInEgp: number;
  dailyPracticeAttempts: number;
  isUnlimitedPractice: boolean;
  durationDays: number;
  isActive: boolean;
  createdAtUtc: string;
}

export interface SubscriptionDto {
  id: string;
  studentId: string;
  studentName: string;
  planId: string;
  planName: string;
  planTier: PlanTier;
  planPriceInEgp: number;
  dailyPracticeAttempts: number;
  isUnlimitedPractice: boolean;
  startDateUtc: string;
  endDateUtc: string;
  status: SubscriptionStatus;
  cancelAtPeriodEnd: boolean;
  cancelledAtUtc?: string | null;
  createdAtUtc: string;
}

export interface PaymentDto {
  id: string;
  subscriptionId: string;
  studentId: string;
  planName: string;
  provider: string;
  providerTransactionRef?: string | null;
  amount: number;
  currency: string;
  status: PaymentStatus;
  receiptNumber?: string | null;
  paidDateUtc?: string | null;
  createdAtUtc: string;
}

export interface PaymentReceipt {
  receiptNumber: string;
  paymentId: string;
  subscriptionId: string;
  studentName: string;
  studentEmail: string;
  planName: string;
  amount: number;
  currency: string;
  provider: string;
  providerTransactionRef?: string | null;
  paidDateUtc: string;
}

export interface SubscriptionCheckoutResponse {
  subscription: SubscriptionDto;
  payment: PaymentDto & { studentName: string };
  checkoutAction: {
    mode: string;
    provider: string;
    instructions: string;
    requiresExplicitConfirmation: boolean;
  };
}

export interface AdCampaignDto {
  id: string;
  trackId: string;
  trackName: string;
  title: string;
  description: string;
  targetUrl?: string | null;
  status: AdCampaignStatus;
  startDateUtc: string;
  endDateUtc: string;
  impressionCount: number;
  clickCount: number;
  createdAtUtc: string;
}

export interface StudentDashboardDto {
  overallProgressPercent: number;
  activeTracksCount: number;
  completedMaterialsCount: number;
  learningStreakDays: number;
  activeTracks: StudentTrackProgress[];
  enrolledCourses: CourseSummary[];
  availableQuizzes: QuizSummary[];
  recentAttempts: QuizAttemptSummary[];
  recentSubmissions: SubmissionSummary[];
  currentSubscription?: SubscriptionDto | null;
  unreadNotificationsCount: number;
  badges: { code: string; title: string; description: string; isUnlocked: boolean }[];
}

export interface InstructorDashboardDto {
  myCourses: CourseSummary[];
  myMaterialsCount: number;
  myQuestionsCount: number;
  myQuizzesCount: number;
  pendingSubmissionsCount: number;
  reviewedSubmissionsCount: number;
  pendingSubmissionsQueue: SubmissionSummary[];
}

export interface AdminDashboardDto {
  totalStudents: number;
  totalInstructors: number;
  totalCourses: number;
  totalTracks: number;
  totalMaterials: number;
  totalQuizzes: number;
  totalSubmissions: number;
  activeSubscriptions: number;
  totalPayments: number;
  totalPaidRevenueEgp: number;
}
