# I AM READY — Production Deployment & Operations Guide

**Branch:** `repair/security-hardening-qa`  
**Stack:** ASP.NET Core 10 LTS Web API (`net10.0`), Entity Framework Core 10, SQL Server 2019+/LocalDB, React 19 + TypeScript + Vite SPA

---

## 1. Prerequisites

- **.NET 10 Runtime / SDK** (`net10.0` target framework) and `dotnet-ef` CLI for migrations
- **Microsoft SQL Server** (2019+ or Azure SQL; SQL Server LocalDB `(localdb)\MSSQLLocalDB` for local development)
- **Node.js 20+** and `npm` (to build the static SPA bundle)
- **Reverse Proxy / TLS Termination** (IIS, Nginx, Caddy, Azure App Service, or cloud load balancer)

---

## 2. Production Configuration & Secret Injection

`backend/IAmReady.API/appsettings.json` intentionally omits database connection strings, JWT signing keys, and CORS origins, and sets `Payment:SandboxEnabled = false`. Never commit secrets into `appsettings.json` or `.env` files.

Inject the following environment variables (or secret-vault bindings) in Production:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=Server=<SQL_HOST>;Database=IAmReadyDb;User Id=<DB_USER>;Password=<DB_PASS>;Encrypt=True;TrustServerCertificate=False
Jwt__SigningKey=<CRYPTOGRAPHICALLY_RANDOM_SECRET_AT_LEAST_32_CHARS>
Jwt__Issuer=IAmReady.API
Jwt__Audience=IAmReady.Web
Jwt__AccessTokenMinutes=15
Jwt__RefreshTokenDays=7
Cors__AllowedOrigins__0=https://<YOUR_FRONTEND_ORIGIN>
Payment__SandboxEnabled=false
Storage__RootPath=<PERSISTENT_VOLUME_OUTSIDE_WEBROOT>
```

> **Startup Fail-Fast Enforcement:** `JwtConfigurationValidator` rejects missing keys, keys shorter than 32 UTF-8 bytes, placeholder keys, and low-entropy repeated keys on startup outside `Development`/`Testing`. Refresh cookies enforce `HttpOnly = true`, `Secure = true`, and `SameSite = Lax`, plus `Origin`/`Referer` CSRF verification against `Cors:AllowedOrigins`.

---

## 3. Database Migration & Initial Setup

Run EF Core forward migrations safely (never run destructive SQL or reset a populated database):

```powershell
dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API
```

In `Development`, `DatabaseSeeder` automatically seeds default roles (`Admin`, `Instructor`, `Student`), demo accounts (`TEST_ACCOUNTS.txt`), plans (`Free` = 0 EGP, `Premium` = 250 EGP / 30 days), sample courses/materials/quizzes/exercises, and sample ad campaigns. In `Production`, create administrative users securely and configure your real `IPaymentProviderStrategy` implementation before accepting paid checkouts.

---

## 4. Build & Publish Steps

### Backend API
```powershell
dotnet restore backend/IAmReady.slnx
dotnet publish backend/IAmReady.API/IAmReady.API.csproj -c Release -o ./publish/api
```

### Frontend SPA
```powershell
cd frontend/iamready-web
npm ci
npm run build
```
Serve the static assets from `frontend/iamready-web/dist/` over HTTPS and reverse-proxy `/api` and `/health` to the ASP.NET Core API origin (or configure `VITE_API_BASE_URL` cleanly and include the frontend origin in `Cors__AllowedOrigins`).

---

## 5. Health Check & Operational Verification

- **Liveness / Health Endpoint:** `GET /health` returns HTTP `200 OK` when the API and SQL Server connection are healthy.
- **Security Headers:** Ensure your reverse proxy preserves or enforces HTTPS, HSTS, and `X-Content-Type-Options: nosniff` (material downloads also emit `nosniff` directly from the API).
- **Backup & Recovery:** Schedule automated SQL Server full/differential backups alongside backups of `Storage:RootPath` where uploaded materials, user avatars, and code submission files reside.
