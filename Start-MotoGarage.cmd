@echo off
setlocal
cd /d "%~dp0"
echo MotoGarage: http://localhost:5000
echo Keep this window open while you use the site.
set "ASPNETCORE_ENVIRONMENT=Development"
set "MotoGarage__OpenBrowser=1"
dotnet run --project MotoGarage.csproj --no-launch-profile --urls http://localhost:5000
if errorlevel 1 pause
