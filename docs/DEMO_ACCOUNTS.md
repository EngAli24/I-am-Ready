# I AM READY — Development Seed & Demo Accounts Guide

> **Security Guarantee:** Test accounts are seeded **exclusively in `Development`** (`if (app.Environment.IsDevelopment())` in `backend/IAmReady.API/Program.cs`). Never seed demo credentials or enable `Payment:SandboxEnabled` in `Production`.

---

## 1. Seeded Development Accounts (`DatabaseSeeder.cs`)

| Role | Email | Password | Permissions / Initial Seeded State |
|---|---|---|---|
| **Admin** | `admin@iamready.local` | `Admin#12345` | Full platform governance (`Users`, `Roles`, `Tracks`, `Courses`, `Instructor Assignments`, `Material/Question Approvals`, `Quizzes`, `Plans`, `Subscriptions`, `Payments`, `AdCampaigns`, `Reports`) |
| **Instructor** | `instructor@iamready.local` | `Instructor#12345` | Assigned courses (`CourseInstructors`), chapters, materials (upload `Pending`), Question Bank, Quiz Builder, Submissions review queue, Instructor Reports |
| **Student** | `student@iamready.local` | `Student#12345` | Academic profile, joined tracks, enrolled sample courses, materials/progress, quizzes & attempts, CodeMirror 6 practical submissions, notifications, Free plan (`0 EGP`, `3` daily practice attempts) upgradable via `SandboxSimulator` |

Public `/register` always creates `Student` accounts with ASP.NET Core Identity password hashing (`PBKDF2`) and assigns the active `Free` plan.

---

## 2. Starting Backend, Database & Frontend Locally

### Step 1: Database Migration (SQL Server LocalDB)
Ensure `(localdb)\MSSQLLocalDB` is running, then apply forward EF Core migrations safely:

```powershell
dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API
```

### Step 2: Run Backend API (`http://localhost:5050`)
```powershell
dotnet run --project backend/IAmReady.API --no-launch-profile --urls http://localhost:5050
```
- `Health Check`: `http://localhost:5050/health`
- `Swagger UI (Development only)`: `http://localhost:5050/swagger`
- `JWT Signing Key`: Stored for local dev in `appsettings.Development.json` and `.NET User Secrets` (`dotnet user-secrets set "Jwt:SigningKey" "..." --project backend/IAmReady.API`).

### Step 3: Run React Frontend (`http://localhost:5173`)
```powershell
cd frontend/iamready-web
npm install
npm run dev
```

---

## 3. Role-by-Role Walkthrough

- **Student Walkthrough:** Sign in as `student@iamready.local` -> switch `Dark/Light` theme or `EN/عربي` (`LTR/RTL`) in the topbar -> inspect track progress on Overview -> browse/enroll in **My Learning** -> mark/download materials in **Resource Library** -> complete a **Quiz** -> submit typed code in CodeMirror 6 under **Practical Work** -> upgrade to `Premium` (`250 EGP / 30 days`) on **Pro Plan / Subscription Management** using **Confirm Paid (Sandbox)** and open the generated receipt.
- **Instructor Walkthrough:** Sign in as `instructor@iamready.local` -> manage chapters/materials/exercises for assigned courses in **My Courses** -> author questions in **Question Bank** -> assemble & publish quizzes in **Quizzes** -> review student submissions (`Accepted` / `NeedsRevision` / `Rejected`) in **Submissions** -> inspect **Reports**.
- **Admin Walkthrough:** Sign in as `admin@iamready.local` -> inspect metrics in **Dashboard** -> filter **System Reports** by Track and Date -> govern users/roles/statuses in **Users & Roles** -> manage **Tracks & Courses** -> approve materials & questions in **Approvals** -> configure **Plans & Billing** and **Campaigns**.

---

## 4. Repeatable Seed / Disposable LocalDB Reset (Dev Only)

`DatabaseSeeder.SeedCoreAsync` is idempotent across restarts (existing users, roles, plans, and tracks are preserved without duplication). Only if resetting a **disposable local developer LocalDB** (never in Production):

```powershell
dotnet ef database drop --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API --force
dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API
```
Restart `IAmReady.API` under `ASPNETCORE_ENVIRONMENT=Development` to re-create all roles, plans, accounts, and sample curriculum cleanly.
