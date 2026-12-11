# I AM READY — Academic & Practical Training Platform

Complete full-stack enterprise web platform built with **React + TypeScript + Vite**, **ASP.NET Core 10 LTS Web API**, **Entity Framework Core 10**, and **Microsoft SQL Server**, implementing Functional Requirements **FR-01 through FR-28**, advertisement campaigns/telemetry, and configurable progress tracking strictly without AI/ML features.

---

## Architecture Overview

Five-project Clean Architecture Modular Monolith:

- `backend/IAmReady.Domain` — Domain entities, enums, domain exceptions, and domain events.
- `backend/IAmReady.Application` — Use cases, DTOs, FluentValidation validators, configuration options, and service/repository contracts.
- `backend/IAmReady.Infrastructure` — EF Core 10 DbContext, SQL Server configurations & migrations, ASP.NET Core Identity, JWT + hashed rotating refresh tokens, hardened local file storage adapter, and domain services.
- `backend/IAmReady.API` — REST controllers, policy-based authorization + `ActiveUserRequirement`, startup JWT validator, CSRF origin guard on refresh/logout, exception middleware, OpenAPI/Swagger, health checks.
- `backend/IAmReady.Tests` — Unit, security, and `WebApplicationFactory` integration tests against SQL Server LocalDB.
- `frontend/iamready-web` — React 19 + TypeScript + Vite SPA with TanStack Query v5, React Hook Form + Zod, CodeMirror 6 code editor, full English LTR / Arabic RTL (`ar`/`en`) i18n, CSS Modules + design tokens (Dark & Light themes), ESLint, and Vitest tests.
- `tests/e2e` — Cross-platform Playwright full-stack browser verification (`run_e2e.py` + `verify_platform.py`).

### Five-Member Team Module Ownership

| Team Member | Assigned Modules |
|---|---|
| **Ali Mostafa Hood Helmy** | Authentication, Users, Roles, Plans, Subscriptions, Payments, Advertisement Campaigns, Architecture & Integration |
| **Basma** | Tracks, Courses, Chapters, Academic Information & Course Enrollment |
| **Sama** | Study Materials, Tags, Student Material Progress, File Management & Resource Library |
| **Noura** | Question Bank, Choices, Quizzes, Quiz Questions, Quiz Attempts, Quiz Answers & Notifications |
| **Sameh** | Programming Exercises, Code Submissions, Submission Reviews, Dashboards & Reporting |

---

## Prerequisites

- **.NET SDK 10+** (verified with .NET 11 SDK targeting `net10.0`) and `dotnet-ef` (`11.0.1`)
- **Microsoft SQL Server / SQL Server LocalDB** (`(localdb)\MSSQLLocalDB`)
- **Node.js 20+** and `npm`
- **Python 3 + Playwright** (optional, for full-stack browser E2E suite in `tests/e2e`)

---

## Local Setup & Run (Windows PowerShell)

### 1. Restore & Database Setup (SQL Server / LocalDB)

```powershell
dotnet restore backend/IAmReady.slnx
dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API
```

An idempotent SQL script matching all EF Core migrations is also provided at `docs/database/schema.sql`.

### 2. Configure Development JWT & Run Backend API (`http://localhost:5050`)

Development uses `appsettings.Development.json` (`Jwt:SigningKey` + LocalDB), or you can set User Secrets / environment variables explicitly:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet user-secrets set "Jwt:SigningKey" "LOCAL_DEV_ONLY_MIN_32_CHARS_DO_NOT_USE_IN_PROD_987654" --project backend/IAmReady.API
dotnet run --project backend/IAmReady.API --no-launch-profile --urls http://localhost:5050
```

- Health endpoint: `http://localhost:5050/health`
- Swagger UI (Development): `http://localhost:5050/swagger`
- In `Development`, `DatabaseSeeder` automatically seeds Roles, Plans (`Free` = 0 EGP / 3 daily practice attempts; `Premium` = 250 EGP / 30 days / unlimited practice), development accounts (`TEST_ACCOUNTS.txt`), tracks, courses, chapters, tags, materials, questions, quizzes, exercises, notifications, and advertisement campaigns.
- **Development Demo Accounts (`TEST_ACCOUNTS.txt`)**:
  - Admin: `admin@iamready.local` / `Admin#12345`
  - Instructor: `instructor@iamready.local` / `Instructor#12345`
  - Student: `student@iamready.local` / `Student#12345`
- Outside `Development`/`Testing`, `JwtConfigurationValidator` rejects missing/default signing keys and requires setting `Jwt__SigningKey` and `ConnectionStrings__DefaultConnection` via environment variables or a secrets manager.

### 3. Run Frontend Web App (`http://localhost:5173`)

```powershell
cd frontend/iamready-web
npm ci
npm run dev
```

Vite proxies `/api` and `/health` requests to `http://localhost:5050`.

---

## Payment Simulation (`SandboxSimulator`) & Known Limitations

- **Mock-Only Payment**: All subscription upgrades and renewals use the built-in `SandboxSimulator` provider (`Payment:SandboxEnabled = true`). No Stripe, PayPal, external gateway credentials, or real card details are used or required. Students confirm simulated `Paid`, `Failed`, or `Cancelled` outcomes directly in the Sandbox Checkout modal, and Admins can issue simulated refunds (`POST /api/payments/{id}/refund`).
- **Known Limitations**: Practical programming exercises store, inspect, and review submitted source code and file attachments without executing untrusted user code in a server-side runtime sandbox.

---

## Running Tests

### Backend Unit + SQL Server Integration Tests

```powershell
dotnet test backend/IAmReady.Tests/IAmReady.Tests.csproj --verbosity normal
```

### Frontend Unit/Component Tests & Production Build

```powershell
cd frontend/iamready-web
npm run lint
npm test
npm run build
```

---

## Key Configurable Business Rules (`backend/IAmReady.API/appsettings.json`)

1. **Progress Tracking Weights (`ProgressTracking`)**: Default initial business weights `MaterialsWeight=0.40`, `QuizzesWeight=0.30`, `ExercisesWeight=0.30`, normalized automatically when a course omits one or more activity types.
2. **Material Access Rules (`MaterialAccess`)**: `RequireCourseEnrollmentForFreeMaterials=false`, `RequireCourseEnrollmentForPremiumMaterials=false`. Students see only `Approved` materials; `Premium` materials additionally require an active `Premium` subscription.
3. **Subscription Seed Data (`CommercialSeed`)**: Seeded Free (`0 EGP`, `3` daily practice attempts) and Premium (`250 EGP / 30 days`) plans are development seed data and configurable via `CommercialSeed`.
4. **Payment Gateways (`Payment`)**: Mock-only simulated checkout (`SandboxSimulator`) with `SandboxEnabled=true`. No external payment gateway credentials or webhooks are required.
