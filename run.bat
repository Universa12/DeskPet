@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
  echo .NET SDK not found. Install from https://dotnet.microsoft.com/download
  pause
  exit /b 1
)

dotnet run -c Release --project "%~dp0src\DeskPet.App\DeskPet.App.csproj"
set EXITCODE=%ERRORLEVEL%
if not %EXITCODE%==0 (
  echo.
  echo DeskPet exited with code %EXITCODE%.
  pause
)
exit /b %EXITCODE%
