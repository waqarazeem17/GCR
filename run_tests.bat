@echo off
cd /d "%~dp0"
dotnet build
if errorlevel 1 exit /b 1
dotnet run --project ChatTester --no-build
