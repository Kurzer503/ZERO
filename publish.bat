@echo off
REM ============================================================================
REM ZERO - publish script
REM Builds a self-contained, single-file win-x64 Release exe, same convention
REM as the rest of the family (Glimpse/TCW/Dice Goblin/TD-GRC-100).
REM
REM Run this from the ZERO project folder (double-click it, or run it from a
REM terminal opened there). The finished exe lands in:
REM   bin\Release\net8.0-windows\win-x64\publish\ZERO.exe
REM That's the single file to hand to a tester or attach to a GitHub Release.
REM ============================================================================

setlocal
cd /d "%~dp0"

echo Publishing ZERO (self-contained, single-file, win-x64, Release)...
echo.

dotnet publish ZERO.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

if errorlevel 1 (
    echo.
    echo Publish FAILED - see errors above.
    pause
    exit /b 1
)

echo.
echo Publish succeeded.
echo Output: bin\Release\net8.0-windows\win-x64\publish\ZERO.exe
echo.
pause
