@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
set "ASPNETCORE_ENVIRONMENT=Development"
dotnet run --project MotoGarage.csproj --no-launch-profile -- --setup-admin
pause
