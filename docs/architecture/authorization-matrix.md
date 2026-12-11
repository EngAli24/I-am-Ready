# I AM READY — Authorization Matrix (RBAC + Ownership)

All permissions are **enforced strictly on the backend** via ASP.NET Core `[Authorize(Policy = ...)]`, active account verification (`Status == Active`), and service-layer ownership/assignment checks. Frontend route guards and sidebar hiding are UX conveniences only and never trusted for security.

---

## 1. Roles & Policies

- **`Student`**: Enrolled learner. Access restricted to own profile, tracks, enrollments, approved learning resources (respecting `Free`/`Premium` plan), published quizzes, own attempts, own code submissions, own reviews, own subscriptions/payments, and own notifications.
- **`Instructor`**: Academic staff. Access restricted to assigned courses (`CourseInstructors`) and items they created, plus reviewing student submissions within assigned courses. Cannot alter system roles, approve other instructors' materials (Admin-only), or manage plans/payments.
- **`Admin`**: Platform administrator. Full governance over users, roles, account status, tracks, courses, instructor assignments, material/question approvals, quizzes, plans, subscriptions, payments/refunds, advertisements, and system-wide reports.

---

## 2. Operation-by-Operation Permission Matrix

| Module | Operation | Student | Instructor | Admin | Backend Enforcement Rule |
| :--- | :--- | :---: | :---: | :---: | :--- |
| **Auth** | Register (`Student` role only) | Public | Public | Public | Public registration hardcodes `Student` role |
| **Auth** | Login / Refresh / Logout | Own | Own | Own | Checks `Status == Active`; revokes token on logout/deactivation |
| **Users** | View all users / create user / change role / activate-deactivate | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Users** | View & edit own profile / upload avatar | Own | Own | Yes | `userId == currentUserId` (or Admin) |
| **Roles** | List system roles | No | No | Yes | `[Authorize(Roles = "Admin")]` |
| **Tracks** | Browse & view tracks | Yes | Yes | Yes | `[Authorize]` |
| **Tracks** | Create / Edit / Delete Track | No | No | Yes | `[Authorize(Roles = "Admin")]` |
| **Tracks** | Join / Update my Tracks (`StudentTracks`) | Own | No | No | `[Authorize(Roles = "Student")]` |
| **Courses** | Browse & view courses | Yes | Yes | Yes | `[Authorize]` |
| **Courses** | Create course | No | Yes | Yes | `[Authorize(Roles = "Instructor,Admin")]`; auto-assigns creator if Instructor |
| **Courses** | Edit course | No | Assigned | Yes | Admin OR Instructor assigned in `CourseInstructors` |
| **Courses** | Delete course / Assign instructors | No | No | Yes | `[Authorize(Roles = "Admin")]` |
| **Chapters** | View course chapters | Yes | Yes | Yes | `[Authorize]` |
| **Chapters** | Create / Edit / Delete chapter | No | Assigned | Yes | Admin OR Assigned Instructor |
| **Enrollment** | Enroll in course / Drop own enrollment | Own | No | Yes | Student for self only; prevents duplicate active enrollment |
| **Enrollment** | View course enrollments | No | Assigned | Yes | Admin OR Assigned Instructor |
| **Materials** | Search & view `Approved` materials | Yes | Yes | Yes | Students see `Approved` only; Instructors/Admin also see `Pending`/`Cancelled` |
| **Materials** | Download / stream material file | Configurable / Pro | Assigned | Yes | Must be `Approved`; if `Premium`, student must hold `Active` `Premium` subscription (`EndDateUtc > UtcNow`). Course enrollment check is driven by configurable `MaterialAccessOptions` (default `false` for Resource Library browsing, `true` if restricted to enrolled courses). |
| **Materials** | Upload / Edit material | No | Assigned | Yes | Instructor uploads with `Status = Pending`; Admin may publish `Approved` |
| **Materials** | Approve material (`Pending -> Approved`) | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Materials** | Cancel material (`Pending -> Cancelled`) | No | Uploader | Yes | Admin OR Uploader Instructor |
| **Tags** | View tags | Yes | Yes | Yes | `[Authorize]` |
| **Tags** | Create tag | No | Yes | Yes | `[Authorize(Roles = "Instructor,Admin")]` |
| **Tags** | Edit / Delete tag | No | No | Yes | `[Authorize(Roles = "Admin")]` |
| **Progress** | Bookmark / Mark material completed | Own | No | No | `[Authorize(Roles = "Student")]`; per-student `StudentMaterials` |
| **Questions** | View Question Bank & `IsCorrect` flags | No | Assigned | Yes | `[Authorize(Roles = "Instructor,Admin")]` |
| **Questions** | Create / Edit Question & Choices (3–5) | No | Assigned | Yes | Instructor creates `Draft`; cannot edit if locked by active attempts |
| **Questions** | Approve Question (`Draft -> Approved`) | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Quizzes** | View published quizzes (without answer keys) | Yes | Yes | Yes | Students never receive `Choice.IsCorrect` or `Explanation` pre-submit |
| **Quizzes** | Create / Edit / Add Questions / Publish Quiz | No | Assigned | Yes | Must have >= 1 question before publish |
| **Quiz Attempts** | Start & Submit Quiz Attempt | Enrolled | No | No | Checks enrollment + active plan daily practice attempt quota |
| **Quiz Attempts** | View Attempt Result & Answer Explanations | Own | Assigned | Yes | Explanations/correct flags visible only when `Status != InProgress` |
| **Exercises** | View programming exercises | Yes | Yes | Yes | `[Authorize]` |
| **Exercises** | Create / Edit / Delete exercise | No | Assigned | Yes | Admin OR Assigned Instructor |
| **Submissions** | Submit code / upload source file | Enrolled | No | No | Student must be enrolled in course; safe file validation |
| **Submissions** | View submission & source file | Own | Assigned | Yes | Student (own) OR Assigned Instructor OR Admin |
| **Reviews** | Mark UnderReview / Create Review (Score + Comments) | No | Assigned | Yes | `[Authorize(Roles = "Instructor,Admin")]`; sets review & notifies student |
| **Notifications** | View & mark own notifications read | Own | Own | Own | Filtered strictly by `UserId == currentUserId` |
| **Notifications** | Create manual notification | No | Yes | Yes | `[Authorize(Roles = "Instructor,Admin")]` |
| **Plans** | View active plans | Yes | Yes | Yes | `[Authorize]` |
| **Plans** | Create / Edit / Activate / Deactivate / Delete Plan | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Subscriptions** | View own subscription & history | Own | No | Yes | Student (own) or Admin |
| **Subscriptions** | Subscribe / Upgrade / Renew / Cancel | Own | No | No | Student initiates; activation occurs only after payment confirmation |
| **Subscriptions** | View all / Admin status override | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Payments** | View own payment history & receipt | Own | No | Yes | Student (own) or Admin |
| **Payments** | Confirm sandbox payment (`Pending -> Paid/Failed/Cancelled`) | Own | No | Yes | Validates ownership & state transition; server-side provider verification |
| **Payments** | View all payments / Issue Refund (`Paid -> Refunded`) | No | No | Yes | `[Authorize(Roles = "Admin")]` + AuditLog |
| **Advertisements** | View active track campaigns & record events | Yes | Yes | Yes | Events record authenticated `UserId` |
| **Advertisements** | Create / Edit / Delete campaigns & view event stats | No | No | Yes | `[Authorize(Roles = "Admin")]` |
| **Dashboards** | Student / Instructor / Admin Dashboards | Student | Instructor | Admin | Separate endpoints strictly restricted to matching role |
| **Reports** | Student / Instructor / Admin Reports | Own | Assigned | All | Strict role & ownership scoping |
