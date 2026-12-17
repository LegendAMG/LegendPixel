@echo off
cd /d "%~dp0"
taskkill /im LegendPixel.exe >nul 2>nul
timeout /t 2 /nobreak >nul
taskkill /f /im LegendPixel.exe >nul 2>nul
dotnet publish -c Release -v q -nologo -o "%~dp0..\App"
if errorlevel 1 (echo. & echo La construction a echoue, regarde les lignes rouges ci-dessus. & pause & exit /b 1)
start "" "%~dp0..\App\LegendPixel.exe"
