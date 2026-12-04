@echo off
setlocal
cd /d "%~dp0"

echo Publishing DeskPet (win-x64, framework-dependent)...
dotnet publish src\DeskPet.App\DeskPet.App.csproj -c Release -r win-x64 --self-contained false -o dist\DeskPet
if errorlevel 1 exit /b 1

echo.
echo Output: %cd%\dist\DeskPet
echo Run:    %cd%\dist\DeskPet\DeskPet.App.exe
echo.
echo Note: code signing / MSI installer intentionally out of scope for v1.0.
echo       Zip the dist\DeskPet folder for distribution.
endlocal
