@echo off
setlocal
cd /d "%~dp0"
title Graduation Selection - localhost:5288
echo Restore and build the .NET 8 application...
dotnet restore GraduationSelection.sln --locked-mode
if errorlevel 1 goto failed
echo Open http://localhost:5288 once the server is listening. Press Ctrl+C to stop.
dotnet run --project src\Selection.Web --no-restore --no-launch-profile --urls http://localhost:5288
if errorlevel 1 goto failed
exit /b 0
:failed
echo Check the .NET SDK, NuGet connection and SQL Server LocalDB. See README.md.
pause
exit /b 1
