# I AM READY — REST API Contracts

**Base Path:** `/api`  
**Content Type:** `application/json` (except file uploads `multipart/form-data` and file downloads `FileStreamResult`)  
**Authentication:** Bearer JWT Access Token (`Authorization: Bearer <token>`) + `HttpOnly` Refresh Token Cookie (`iamready_refresh`)  
**Swagger / OpenAPI:** Enabled in Development/Staging at `/swagger` with JWT Bearer security definition.

---

## 0. Shared Envelopes & Pagination Contracts

### `PagedResult<T>`
```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 142,
  "totalPages": 8,
  "nextCursor": "2026-11-30T10:15:00Z|guid"
}
```
- Standard query params on paginated lists: `page` (default `1`), `pageSize` (default `20`, max `100`), `cursor` (optional keyset cursor for large tables like Materials, Questions, Submissions, Payments, AuditLogs), `search`, `sortBy`, `sortDir` (`asc` | `desc`).

### `ApiError` (RFC 7807 `ProblemDetails`)
```json
{
  "type": "https://iamready.dev/errors/conflict",
  "title": "Conflict",
  "status": 409,
  "detail": "Student is already enrolled in this course.",
  "traceId": "00-abc...",
  "errors": { "courseId": ["Duplicate active enrollment is not allowed."] }
}
```

---

## 1. Auth & Users & Roles (Member 1)

### `/api/auth`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | `RegisterStudentRequest` (`firstName`, `lastName`, `email`, `password`, `phoneNumber?`, `collegeDetails`, `academicYear` 1–5, `semester` 1–2, `trackIds[]?`) | `AuthResponse` (`accessToken`, `expiresAtUtc`, `user`: `UserSummaryDto`) + `Set-Cookie` refresh | `201`, `400`, `409` (email exists) |
| `POST` | `/api/auth/login` | Public | `LoginRequest` (`email`, `password`) | `AuthResponse` + `Set-Cookie` refresh | `200`, `400`, `401`, `403` (Inactive), `429` |
| `POST` | `/api/auth/refresh` | Cookie | *(reads `iamready_refresh` cookie)* | `AuthResponse` + rotated `Set-Cookie` | `200`, `401`, `403` |
| `POST` | `/api/auth/logout` | Authenticated | *(reads cookie)* | `204 No Content` + clears cookie | `204` |
| `GET` | `/api/auth/me` | Authenticated | — | `CurrentUserDto` (user + role + `studentProfile?` + active plan summary) | `200`, `401` |

### `/api/users`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/users` | `Admin` | Query: `role?`, `status?`, `search?`, `page`, `pageSize` | `PagedResult<UserSummaryDto>` | `200`, `401`, `403` |
| `GET` | `/api/users/{id}` | `Admin` or Self | — | `UserDetailDto` | `200`, `403`, `404` |
| `POST` | `/api/users` | `Admin` | `CreateUserRequest` (`firstName`, `lastName`, `email`, `password`, `role` [`Student`\|`Instructor`\|`Admin`], `phoneNumber?`, `collegeDetails?`, `academicYear?`, `semester?`) | `UserDetailDto` | `201`, `400`, `409` |
| `PUT` | `/api/users/me/profile` | Authenticated | `UpdateProfileRequest` (`firstName`, `lastName`, `phoneNumber?`, `collegeDetails?`, `academicYear?`, `semester?`) | `CurrentUserDto` | `200`, `400` |
| `POST` | `/api/users/me/photo` | Authenticated | `multipart/form-data` (`file`: jpg/png/webp, <= 2MB) | `{ photoUrl: string }` | `200`, `400` |
| `GET` | `/api/users/{id}/photo` | Authenticated | — | `FileStreamResult` | `200`, `404` |
| `PATCH` | `/api/users/{id}/status` | `Admin` | `UpdateUserStatusRequest` (`status`: `Active` \| `Inactive`) | `UserSummaryDto` (revokes refresh tokens if `Inactive`) | `200`, `400`, `404` |
| `PUT` | `/api/users/{id}/role` | `Admin` | `UpdateUserRoleRequest` (`role`: `Student` \| `Instructor` \| `Admin`) | `UserSummaryDto` | `200`, `400`, `404` |

### `/api/roles`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/roles` | `Admin` | — | `RoleDto[]` (`id`, `name`, `userCount`) | `200`, `403` |

---

## 2. Tracks, Courses, Chapters, Academic Info & Enrollments (Member 2)

### `/api/tracks`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/tracks` | Authenticated | Query: `search?`, `page`, `pageSize` | `PagedResult<TrackSummaryDto>` | `200` |
| `GET` | `/api/tracks/{id}` | Authenticated | — | `TrackDetailDto` (includes `courses[]`) | `200`, `404` |
| `POST` | `/api/tracks` | `Admin` | `UpsertTrackRequest` (`name`, `description`, `categoryLabel`) | `TrackDetailDto` | `201`, `400`, `409` |
| `PUT` | `/api/tracks/{id}` | `Admin` | `UpsertTrackRequest` | `TrackDetailDto` | `200`, `400`, `404`, `409` |
| `DELETE` | `/api/tracks/{id}` | `Admin` | — | `204` (blocked `409` if courses exist) | `204`, `404`, `409` |
| `GET` | `/api/tracks/my` | `Student` | — | `StudentTrackProgressDto[]` | `200` |
| `PUT` | `/api/tracks/my` | `Student` | `UpdateStudentTracksRequest` (`trackIds[]`) | `StudentTrackProgressDto[]` | `200`, `400` |

### `/api/courses`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/courses` | Authenticated | Query: `code?`, `title?`, `trackId?`, `academicYear?`, `semester?`, `search?`, `page`, `pageSize` | `PagedResult<CourseSummaryDto>` | `200` |
| `GET` | `/api/courses/{id}` | Authenticated | — | `CourseDetailDto` (chapters, instructors, student progress if enrolled) | `200`, `404` |
| `POST` | `/api/courses` | `Admin`, `Instructor` | `UpsertCourseRequest` (`trackId`, `code`, `title`, `description`, `creditHours`, `estimatedMinutes`, `academicYear` 1–5, `semester` 1–2, `instructorIds[]?`) | `CourseDetailDto` | `201`, `400`, `409` (duplicate `code`) |
| `PUT` | `/api/courses/{id}` | `Admin`, Assigned `Instructor` | `UpsertCourseRequest` | `CourseDetailDto` | `200`, `400`, `403`, `404`, `409` |
| `DELETE` | `/api/courses/{id}` | `Admin` | — | `204` | `204`, `404`, `409` |
| `PUT` | `/api/courses/{id}/instructors` | `Admin` | `AssignInstructorsRequest` (`instructorIds[]`) | `CourseDetailDto` | `200`, `400`, `404` |

### `/api/chapters`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/courses/{courseId}/chapters` | Authenticated | — | `ChapterDto[]` (ordered by `number`) | `200`, `404` |
| `POST` | `/api/chapters` | `Admin`, Assigned `Instructor` | `CreateChapterRequest` (`courseId`, `number` >= 1, `title`) | `ChapterDto` | `201`, `400`, `403`, `409` |
| `PUT` | `/api/chapters/{id}` | `Admin`, Assigned `Instructor` | `UpdateChapterRequest` (`number` >= 1, `title`) | `ChapterDto` | `200`, `400`, `403`, `404`, `409` |
| `DELETE` | `/api/chapters/{id}` | `Admin`, Assigned `Instructor` | — | `204` | `204`, `403`, `404` |

### `/api/enrollments`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/enrollments/my` | `Student` | Query: `trackId?`, `page`, `pageSize` | `PagedResult<EnrollmentDto>` | `200` |
| `GET` | `/api/enrollments` | `Admin`, `Instructor` | Query: `courseId?`, `studentId?`, `isActive?`, `page`, `pageSize` | `PagedResult<EnrollmentDto>` | `200`, `403` |
| `POST` | `/api/enrollments` | `Student` (self) or `Admin` | `EnrollCourseRequest` (`courseId`, `studentId?` admin-only) | `EnrollmentDto` | `201`, `400`, `409` (duplicate active) |
| `DELETE` | `/api/enrollments/{id}` | `Student` (own) or `Admin` | — | `204` (sets `IsActive = false`) | `204`, `403`, `404` |

---

## 3. Materials, Tags, Material Progress & Files (Member 3)

### `/api/materials`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/materials` | Authenticated | Query: `courseId?`, `chapterId?`, `type?`, `accessLevel?`, `tagIds[]?`, `status?`, `bookmarkedOnly?`, `search?`, `page`, `pageSize` | `PagedResult<MaterialDto>` (Students only see `Approved` materials unless Admin/Instructor) | `200` |
| `GET` | `/api/materials/{id}` | Authenticated | — | `MaterialDetailDto` (increments `viewCount` on student open) | `200`, `403`, `404` |
| `POST` | `/api/materials` | `Instructor`, `Admin` | `multipart/form-data`: `courseId`, `chapterId?`, `title`, `type`, `accessLevel`, `externalUrl?`, `file?`, `tagIds[]?` | `MaterialDetailDto` (Instructor creates `Pending`; Admin may set `Approved`) | `201`, `400`, `403` |
| `PUT` | `/api/materials/{id}` | `Admin`, Uploader/Assigned `Instructor` | `UpdateMaterialRequest` (`title`, `chapterId?`, `type`, `accessLevel`, `externalUrl?`, `tagIds[]?`) | `MaterialDetailDto` | `200`, `400`, `403`, `404` |
| `PATCH` | `/api/materials/{id}/approve` | `Admin` | — | `MaterialDetailDto` (`Pending -> Approved`) | `200`, `403`, `404`, `409` |
| `PATCH` | `/api/materials/{id}/cancel` | `Admin`, Uploader `Instructor` | `CancelMaterialRequest` (`reason?`) | `MaterialDetailDto` (`Pending -> Cancelled`) | `200`, `403`, `404`, `409` |
| `DELETE` | `/api/materials/{id}` | `Admin`, Uploader `Instructor` (if `Pending`) | — | `204` | `204`, `403`, `404` |
| `GET` | `/api/materials/{id}/download` | Authenticated | — | `FileStreamResult` (enforces `Approved`, enrollment or track access, and active `Premium` subscription if `AccessLevel == Premium`; increments `downloadCount`) | `200`, `403`, `404` |

### `/api/tags`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/tags` | Authenticated | Query: `search?` | `TagDto[]` | `200` |
| `POST` | `/api/tags` | `Admin`, `Instructor` | `UpsertTagRequest` (`name`) | `TagDto` | `201`, `400`, `409` |
| `PUT` | `/api/tags/{id}` | `Admin` | `UpsertTagRequest` (`name`) | `TagDto` | `200`, `404`, `409` |
| `DELETE` | `/api/tags/{id}` | `Admin` | — | `204` | `204`, `404` |

### `/api/progress`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `PUT` | `/api/progress/materials/{materialId}/bookmark` | `Student` | `ToggleStateRequest` (`value`: bool) | `StudentMaterialProgressDto` | `200`, `403`, `404` |
| `PUT` | `/api/progress/materials/{materialId}/complete` | `Student` | `ToggleStateRequest` (`value`: bool) | `StudentMaterialProgressDto` | `200`, `403`, `404` |
| `GET` | `/api/progress/materials/bookmarked` | `Student` | Query: `page`, `pageSize` | `PagedResult<MaterialDto>` | `200` |
| `GET` | `/api/progress/materials/completed` | `Student` | Query: `page`, `pageSize` | `PagedResult<MaterialDto>` | `200` |
| `GET` | `/api/progress/courses/{courseId}` | `Student` | — | `CourseProgressDto` (material %, quiz %, exercise %, weighted overall %, formula weights) | `200`, `404` |
| `GET` | `/api/progress/tracks/{trackId}` | `Student` | — | `TrackProgressDto` | `200`, `404` |

---

## 4. Question Bank, Choices, Quizzes, Attempts & Notifications (Member 4)

### `/api/questions` & `/api/choices`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/questions` | `Instructor`, `Admin` | Query: `courseId?`, `chapterId?`, `difficulty?`, `status?`, `search?`, `page`, `pageSize` | `PagedResult<QuestionDto>` | `200`, `403` |
| `GET` | `/api/questions/{id}` | `Instructor`, `Admin` | — | `QuestionDetailDto` (includes `choices[]` with `isCorrect`) | `200`, `403`, `404` |
| `POST` | `/api/questions` | `Instructor`, `Admin` | `UpsertQuestionRequest` (`courseId`, `chapterId?`, `text`, `difficulty`, `explanation?`, `choices[]` [3–5 items, >= 1 `isCorrect`]) | `QuestionDetailDto` | `201`, `400`, `403` |
| `PUT` | `/api/questions/{id}` | `Admin`, Owner `Instructor` | `UpsertQuestionRequest` | `QuestionDetailDto` | `200`, `400`, `403`, `404` |
| `PATCH` | `/api/questions/{id}/approve` | `Admin` | — | `QuestionDetailDto` (`Draft -> Approved`) | `200`, `403`, `404` |
| `DELETE` | `/api/questions/{id}` | `Admin`, Owner `Instructor` | — | `204` (`409` if used in published quiz) | `204`, `403`, `404`, `409` |
| `POST` | `/api/questions/{questionId}/choices` | `Admin`, Owner `Instructor` | `UpsertChoiceRequest` (`text`, `isCorrect`, `displayOrder`) | `ChoiceDto` (rejects > 5 choices) | `201`, `400`, `403` |
| `PUT` | `/api/choices/{id}` | `Admin`, Owner `Instructor` | `UpsertChoiceRequest` | `ChoiceDto` | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/choices/{id}` | `Admin`, Owner `Instructor` | — | `204` (rejects if < 3 remain or 0 correct remain) | `204`, `400`, `403`, `404` |

### `/api/quizzes`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/quizzes` | Authenticated | Query: `courseId?`, `kind?`, `difficulty?`, `publishedOnly?`, `page`, `pageSize` | `PagedResult<QuizSummaryDto>` (Students only see `isPublished == true`) | `200` |
| `GET` | `/api/quizzes/{id}` | Authenticated | — | `QuizDetailDto` (no correct answers exposed to students) | `200`, `404` |
| `POST` | `/api/quizzes` | `Instructor`, `Admin` | `UpsertQuizRequest` (`courseId`, `title`, `kind`, `difficulty`, `timeLimitMinutes`) | `QuizDetailDto` | `201`, `400`, `403` |
| `PUT` | `/api/quizzes/{id}` | `Admin`, Owner `Instructor` | `UpsertQuizRequest` | `QuizDetailDto` | `200`, `400`, `403`, `404` |
| `POST` | `/api/quizzes/{id}/publish` | `Admin`, Owner `Instructor` | — | `QuizDetailDto` (`400` if 0 questions) | `200`, `400`, `403`, `404` |
| `PUT` | `/api/quizzes/{id}/questions` | `Admin`, Owner `Instructor` | `SetQuizQuestionsRequest` (`items[]`: `{ questionId, order }`) | `QuizDetailDto` | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/quizzes/{id}` | `Admin`, Owner `Instructor` | — | `204` | `204`, `403`, `404` |

### `/api/quiz-attempts`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/quiz-attempts/start` | `Student` | `StartQuizAttemptRequest` (`quizId`) | `ActiveQuizAttemptDto` (questions + choices **without `isCorrect` or `explanation`**, plus `expiresAtUtc`, `remainingDailyPracticeAttempts`) | `201`, `400`, `403` (not enrolled), `429` (daily practice limit reached) |
| `POST` | `/api/quiz-attempts/{attemptId}/submit` | `Student` (owner) | `SubmitQuizAttemptRequest` (`answers[]`: `{ questionId, selectedChoiceIds[] }`) | `QuizAttemptResultDto` (server-calculated `score`, `status`, per-question correctness & `explanation`) | `200`, `400`, `403`, `404`, `409` (already submitted/expired) |
| `GET` | `/api/quiz-attempts/my` | `Student` | Query: `quizId?`, `courseId?`, `page`, `pageSize` | `PagedResult<QuizAttemptSummaryDto>` | `200` |
| `GET` | `/api/quiz-attempts/{attemptId}` | `Student` (owner), `Instructor`, `Admin` | — | `QuizAttemptResultDto` (omits answers/explanations if `Status == InProgress`) | `200`, `403`, `404` |

### `/api/notifications`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/notifications` | Authenticated | Query: `unreadOnly?`, `page`, `pageSize` | `PagedResult<NotificationDto>` | `200` |
| `POST` | `/api/notifications` | `Admin`, `Instructor` | `CreateNotificationRequest` (`userId`, `type`, `title`, `body`) | `NotificationDto` | `201`, `400`, `403` |
| `PATCH` | `/api/notifications/{id}/read` | Authenticated (owner) | — | `NotificationDto` | `200`, `403`, `404` |
| `PATCH` | `/api/notifications/read-all` | Authenticated | — | `{ updatedCount: number }` | `200` |

---

## 5. Practical Work, Dashboards & Reporting (Member 5)

### `/api/exercises`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/exercises` | Authenticated | Query: `courseId?`, `search?`, `page`, `pageSize` | `PagedResult<ExerciseDto>` | `200` |
| `GET` | `/api/exercises/{id}` | Authenticated | — | `ExerciseDetailDto` | `200`, `404` |
| `POST` | `/api/exercises` | `Instructor`, `Admin` | `UpsertExerciseRequest` (`courseId`, `title`, `description`, `requirements`, `defaultLanguage`, `starterCode?`) | `ExerciseDetailDto` | `201`, `400`, `403` |
| `PUT` | `/api/exercises/{id}` | `Admin`, Assigned `Instructor` | `UpsertExerciseRequest` | `ExerciseDetailDto` | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/exercises/{id}` | `Admin`, Owner `Instructor` | — | `204` | `204`, `403`, `404` |

### `/api/submissions` & `/api/reviews`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/submissions` | `Student` | `multipart/form-data` or JSON: `exerciseId`, `language`, `sourceCode?`, `file?` (`.cs`, `.ts`, `.js`, `.py`, `.java`, `.cpp`, `.txt`, <= 1MB), `notes?` | `SubmissionDetailDto` (`attemptNumber` auto-assigned, `status = Submitted`) | `201`, `400`, `403` |
| `GET` | `/api/submissions/my` | `Student` | Query: `courseId?`, `exerciseId?`, `status?`, `page`, `pageSize` | `PagedResult<SubmissionSummaryDto>` | `200` |
| `GET` | `/api/submissions` | `Instructor`, `Admin` | Query: `courseId?`, `status?`, `studentId?`, `page`, `pageSize` | `PagedResult<SubmissionSummaryDto>` (Instructor scoped to assigned courses) | `200`, `403` |
| `GET` | `/api/submissions/{id}` | `Student` (owner), Assigned `Instructor`, `Admin` | — | `SubmissionDetailDto` (includes `reviews[]`) | `200`, `403`, `404` |
| `GET` | `/api/submissions/{id}/file` | `Student` (owner), Assigned `Instructor`, `Admin` | — | `FileStreamResult` | `200`, `403`, `404` |
| `PATCH` | `/api/submissions/{id}/start-review` | Assigned `Instructor`, `Admin` | — | `SubmissionDetailDto` (`Submitted -> UnderReview`) | `200`, `403`, `404`, `409` |
| `POST` | `/api/reviews` | Assigned `Instructor`, `Admin` | `CreateReviewRequest` (`submissionId`, `score` 0–100, `comments`, `resultStatus`: `Accepted` \| `Rejected` \| `NeedsRevision`) | `SubmissionReviewDto` (transitions submission & emits `SubmissionReviewedEvent` -> Notification) | `201`, `400`, `403`, `404`, `409` |
| `GET` | `/api/reviews/submission/{submissionId}` | `Student` (owner), Assigned `Instructor`, `Admin` | — | `SubmissionReviewDto[]` | `200`, `403`, `404` |

### `/api/dashboards`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/dashboards/student` | `Student` | — | `StudentDashboardDto` (overallProgress, activeTracksCount, completedMaterialsCount, streakDays, activeTracks[], recentCourses[], availableQuizzes[], recentAttempts[], recentSubmissions[], currentSubscription, unreadNotificationsCount, earnedBadges[]) | `200` |
| `GET` | `/api/dashboards/instructor` | `Instructor` | — | `InstructorDashboardDto` (myCourses, myMaterialsCount, myQuestionsCount, myQuizzesCount, pendingSubmissionsCount, reviewedSubmissionsCount, pendingSubmissionsQueue[]) | `200` |
| `GET` | `/api/dashboards/admin` | `Admin` | — | `AdminDashboardDto` (totalStudents, totalInstructors, totalCourses, totalTracks, totalMaterials, totalQuizzes, totalSubmissions, activeSubscriptions, totalPayments, totalRevenueEgp) | `200` |

### `/api/reports`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/reports/admin/overview` | `Admin` | Query: `fromUtc?`, `toUtc?`, `trackId?` | `AdminReportDto` (students, courseEnrollments, quizPerformance, submissionStats, subscriptionStats, paymentStats) | `200`, `403` |
| `GET` | `/api/reports/instructor/overview` | `Instructor`, `Admin` | Query: `courseId?` | `InstructorReportDto` (studentPerformance, quizResults, submissionScores, reviewHistory) | `200`, `403` |
| `GET` | `/api/reports/student/overview` | `Student` | — | `StudentReportDto` (courseProgress[], quizHistory[], submissionHistory[]) | `200` |

---

## 6. Commercial: Plans, Subscriptions, Payments (Member 1) & Advertisements

### `/api/plans`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/plans` | Authenticated | Query: `includeInactive?` (Admin only) | `PlanDto[]` | `200` |
| `POST` | `/api/plans` | `Admin` | `UpsertPlanRequest` (`name`, `description`, `tier` [`Free`\|`Premium`], `priceInEgp`, `dailyPracticeAttempts`, `isUnlimitedPractice`, `durationDays`) | `PlanDto` | `201`, `400`, `409` |
| `PUT` | `/api/plans/{id}` | `Admin` | `UpsertPlanRequest` | `PlanDto` | `200`, `400`, `404`, `409` |
| `PATCH` | `/api/plans/{id}/activate` | `Admin` | — | `PlanDto` | `200`, `404` |
| `PATCH` | `/api/plans/{id}/deactivate` | `Admin` | — | `PlanDto` | `200`, `404` |
| `DELETE` | `/api/plans/{id}` | `Admin` | — | `204` (`409` if subscriptions exist) | `204`, `404`, `409` |

### `/api/subscriptions`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/subscriptions/current` | `Student` | — | `SubscriptionDto` (or `null` if none) | `200` |
| `GET` | `/api/subscriptions/my-history` | `Student` | Query: `page`, `pageSize` | `PagedResult<SubscriptionDto>` | `200` |
| `GET` | `/api/subscriptions` | `Admin` | Query: `status?`, `studentId?`, `page`, `pageSize` | `PagedResult<SubscriptionDto>` | `200`, `403` |
| `POST` | `/api/subscriptions/subscribe` | `Student` | `SubscribeRequest` (`planId`, `provider` e.g. `SandboxSimulator`) | `SubscriptionCheckoutDto` (`subscription`, `payment`, `checkoutAction`) | `201`, `400`, `409` |
| `POST` | `/api/subscriptions/upgrade` | `Student` | `SubscribeRequest` (`planId`, `provider`) | `SubscriptionCheckoutDto` | `201`, `400`, `409` |
| `POST` | `/api/subscriptions/renew` | `Student` | `RenewSubscriptionRequest` (`provider`) | `SubscriptionCheckoutDto` | `201`, `400`, `409` |
| `POST` | `/api/subscriptions/cancel` | `Student` | — | `SubscriptionDto` (`cancelAtPeriodEnd = true` for paid period or immediate `Cancelled`) | `200`, `404`, `409` |
| `PATCH` | `/api/subscriptions/{id}/status` | `Admin` | `AdminUpdateSubscriptionStatusRequest` (`status`, `endDateUtc?`) | `SubscriptionDto` | `200`, `400`, `404`, `409` |

### `/api/payments`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/payments/my` | `Student` | Query: `page`, `pageSize` | `PagedResult<PaymentDto>` | `200` |
| `GET` | `/api/payments` | `Admin` | Query: `status?`, `provider?`, `page`, `pageSize` | `PagedResult<PaymentDto>` | `200`, `403` |
| `GET` | `/api/payments/{id}` | `Student` (owner), `Admin` | — | `PaymentDetailDto` | `200`, `403`, `404` |
| `GET` | `/api/payments/{id}/receipt` | `Student` (owner), `Admin` | — | `PaymentReceiptDto` (for `Paid` payments) | `200`, `403`, `404`, `409` |
| `POST` | `/api/payments/{id}/sandbox-confirm` | `Student` (owner) | `SandboxConfirmPaymentRequest` (`outcome`: `Paid` \| `Failed` \| `Cancelled`) | `PaymentDetailDto` (explicit sandbox simulator action; never auto-succeeds without confirmation) | `200`, `400`, `403`, `404`, `409` |
| `POST` | `/api/payments/webhook/{provider}` | Provider Signed Callback | `ProviderWebhookPayload` | `200 OK` | `200`, `400`, `401` |
| `POST` | `/api/payments/{id}/refund` | `Admin` | `RefundPaymentRequest` (`reason`) | `PaymentDetailDto` (`Paid -> Refunded`) | `200`, `400`, `403`, `404`, `409` |

### `/api/advertisements`
| Method | Endpoint | Auth / Role | Request DTO | Response DTO | Codes |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/advertisements/campaigns` | Authenticated | Query: `trackId?`, `status?`, `page`, `pageSize` (Students see `Active` within dates) | `PagedResult<AdCampaignDto>` | `200` |
| `POST` | `/api/advertisements/campaigns` | `Admin` | `UpsertAdCampaignRequest` (`trackId`, `title`, `description`, `targetUrl?`, `status`, `startDateUtc`, `endDateUtc`) | `AdCampaignDto` | `201`, `400`, `403` |
| `PUT` | `/api/advertisements/campaigns/{id}` | `Admin` | `UpsertAdCampaignRequest` | `AdCampaignDto` | `200`, `400`, `403`, `404` |
| `DELETE` | `/api/advertisements/campaigns/{id}` | `Admin` | — | `204` | `204`, `403`, `404` |
| `POST` | `/api/advertisements/events` | Authenticated | `RecordAdEventRequest` (`adCampaignId`, `eventType`: `Impression` \| `Click`) | `201` | `201`, `400`, `404` |
| `GET` | `/api/advertisements/campaigns/{id}/events` | `Admin` | Query: `page`, `pageSize` | `PagedResult<AdEventDto>` | `200`, `403`, `404` |
