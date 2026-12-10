@echo off
title P2P Tool Library - ASP.NET Core
cd /d "%~dp0"
echo ============================================
echo   P2P Tool Library - starting server...
echo ============================================
echo.
echo The application will apply pending EF Core migrations and seed demo data.
echo Make sure your configured SQL Server instance is running.
echo.
dotnet run --project P2PToolLibrary.PL\P2PToolLibrary.PL.csproj --launch-profile http
pause
