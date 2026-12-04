@echo off
setlocal
cd /d "%~dp0"

set "SAVE_DIR=%APPDATA%\DeskPet"
set "SAVE_FILE=%SAVE_DIR%\save.json"

echo DeskPet — delete save
echo.
echo Close DeskPet first (tray - Exit), or the next launch may rewrite the file.
echo Folder: %SAVE_DIR%
echo.

if not exist "%SAVE_FILE%" (
  echo No save.json found. Nothing to delete.
  pause
  exit /b 0
)

choice /C YN /M "Delete save.json (progress / settings / discoveries)"
if errorlevel 2 (
  echo Cancelled.
  exit /b 0
)

del /f /q "%SAVE_FILE%"
if exist "%SAVE_FILE%" (
  echo Failed to delete. Is DeskPet still running?
  pause
  exit /b 1
)

echo Deleted: %SAVE_FILE%
echo Next launch starts a fresh pet + onboarding.
echo.
choice /C YN /M "Also delete logs folder"
if errorlevel 2 goto done
if exist "%SAVE_DIR%\logs\" (
  rmdir /s /q "%SAVE_DIR%\logs"
  echo Logs removed.
) else (
  echo No logs folder.
)

:done
echo.
pause
endlocal
