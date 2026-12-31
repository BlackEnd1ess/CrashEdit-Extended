@echo off
cd /d "%~dp0"

echo ========================================
echo   CrashEdit-Extended - Build Tool
echo ========================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo ERROR: .NET 8 SDK is not installed or not in PATH.
    pause
    exit /b 1
)

dotnet --version
dotnet build CrashEdit\CrashEdit.csproj -c Release

if errorlevel 1 (
    echo.
    echo ERROR: Build failed.
    pause
    exit /b 1
)

echo.
echo Build completed successfully!
echo.
echo Output directory:
echo CrashEdit\bin\Release\net8.0-windows\
echo.
pause