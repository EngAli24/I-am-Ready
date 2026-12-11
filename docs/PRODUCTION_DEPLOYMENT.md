# I AM READY — Production Deployment & Operations Guide

**Branch:** `repair/security-hardening-qa`  
**Backend Stack:** ASP.NET Core 10 (`net10.0`) Web API + Entity Framework Core 10 + Microsoft SQL Server  
**Frontend Stack:** React 19 + TypeScript + Vite SPA

---

## 1. Security Configuration & Secret Injection

`backend/IAmReady.API/appsettings.json` intentionally contains **no** database credentials, **no** JWT signing keys, **no** hardcoded CORS wildcards, and sets `Payment:SandboxEnabled = false`. Never commit `.env` or secret files into version control.

Configure the following environment variables (or secret manager bindings) in Production:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=Server=<SQL_SERVER_HOST>;Database=IAmReadyDb;User Id=<DB_USER>;Password=<DB_PASSWORD>;Encrypt=True;TrustServerCertificate=False
Jwt__SigningKey=<CRYPTOGRAPHICALLY_RANDOM_KEY_MIN_32_BYTES>
Jwt__Issuer=IAmReady.API
Jwt__Audience=IAmReady.Web
Jwt__AccessTokenMinutes=15
Jwt__RefreshTokenDays=7
Cors__AllowedOrigins__0=https://<FRONTEND_HTTPS_ORIGIN>
Payment__SandboxEnabled=false
Storage__RootPath=<PERSISTENT_OUTSIDE_WEBROOT_DIRECTORY>
```

### Built-In Startup & Runtime Enforcement
- **`JwtConfigurationValidator.Validate`:** Fails startup immediately in non-`Development`/non-`Testing` environments if `Jwt:SigningKey` is empty, shorter than 32 UTF-8 bytes, matches known placeholders, or fails entropy checks, or if `Jwt:Issuer`/`Jwt:Audience` are missing.
- **Cookies & CSRF:** Refresh cookies use `HttpOnly = true`, unconditional `Secure = true` outside `Development`/`Testing`, and `SameSite = SameSiteMode.Lax`; cookie-authenticated `POST /api/auth/refresh` and `POST /api/auth/logout` validate `Origin`/`Referer` against self and `Cors:AllowedOrigins`.
- **No Test Seeding in Production:** `DatabaseSeeder.SeedCoreAsync` and Swagger UI run strictly inside `if (app.Environment.IsDevelopment())`.

---

## 2. Database Migrations & Backup Strategy

1. Apply forward EF Core migrations safely before starting new application instances:
   ```powershell
   dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API
   ```
2. Maintain automated daily full backups and point-in-time transaction log backups for `IAmReadyDb`, paired with snapshots of `Storage:RootPath` (uploaded study materials, user photos, and code submission files).

---

## 3. Build, Publish & Reverse Proxy Setup

### Backend Publish
```powershell
dotnet restore backend/IAmReady.slnx
dotnet publish backend/IAmReady.API/IAmReady.API.csproj -c Release -o ./publish/api
```

### Frontend Production Build
```powershell
cd frontend/iamready-web
npm ci
npm run build
```

Serve `frontend/iamready-web/dist/` behind an HTTPS reverse proxy (IIS, Nginx, Caddy, or cloud ingress) forwarding `/api/*` and `/health` to Kestrel. Configure HTTPS redirection/HSTS at the proxy/TLS termination layer.

---

## 4. Verification & External Blockers Before Live Launch

- **Health Endpoint:** `GET /health` returns HTTP `200 OK` (`{"status":"Healthy"}`).
- **External Payment Provider Required for Live Paid Subscriptions:** The current codebase implements `IPaymentProviderFactory` / `IPaymentProviderStrategy` with `SandboxPaymentSimulatorStrategy` (explicitly disabled when `Payment:SandboxEnabled = false`). A live gateway adapter (with cryptographic webhook signature verification and idempotency checks) must be supplied with real merchant credentials prior to accepting live card/wallet payments.
- **Code Execution Scope:** Practical programming exercises store student source code/files for manual instructor grading (`SubmissionReviews`) without executing untrusted user code on the API server.
