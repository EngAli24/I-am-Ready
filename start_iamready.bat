@echo off
title I Am Ready - Launcher
cd /d "%~dp0"

echo ===================================================
echo        Starting I Am Ready Platform...
echo ===================================================

echo [1/5] Starting SQL Server LocalDB...
sqllocaldb start MSSQLLocalDB

echo [2/5] Setting Development Environment...
set "ASPNETCORE_ENVIRONMENT=Development"

echo [3/5] Restoring Backend Packages...
dotnet restore backend/IAmReady.slnx

echo [4/5] Updating Database...
dotnet ef database update --project backend/IAmReady.Infrastructure --startup-project backend/IAmReady.API

echo [5/5] Starting Backend API (5050) and Frontend Web (5173)...
start "IAmReady Backend API" cmd /k "set "ASPNETCORE_ENVIRONMENT=Development" && dotnet run --project backend/IAmReady.API --no-launch-profile --urls http://localhost:5050"

cd frontend\iamready-web
if not exist "node_modules" (
    call npm install
)
start "IAmReady Frontend Web" cmd /k "npm run dev"

timeout /t 6 /nobreak >nul
start http://localhost:5173

echo ===================================================
echo All services started! Keep the opened windows running.
echo ===================================================
pause