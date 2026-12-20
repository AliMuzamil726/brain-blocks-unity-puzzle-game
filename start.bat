@echo off
setlocal
title BRAIN BLOCKS
cd /d "%~dp0"

echo ============================================
echo   BRAIN BLOCKS - Windows Launcher
echo ============================================
echo.

rem 1) If a Windows build exists, run the game directly.
if exist "Builds\Windows\BrainBlocks.exe" (
    echo Starting built game: Builds\Windows\BrainBlocks.exe
    start "" "Builds\Windows\BrainBlocks.exe"
    exit /b 0
)

rem 2) Otherwise open the project in Unity 2022.3 LTS if installed.
set "UNITY_EXE="
for %%V in (2022.3.20f1 2022.3.21f1 2022.3.22f1 2022.3.30f1 2022.3.40f1 2022.3.50f1) do (
    if exist "C:\Program Files\Unity\Hub\Editor\%%V\Editor\Unity.exe" set "UNITY_EXE=C:\Program Files\Unity\Hub\Editor\%%V\Editor\Unity.exe"
)
if defined UNITY_EXE (
    echo No build found yet. Opening project in Unity:
    echo   %UNITY_EXE%
    echo.
    echo In Unity: menu "Brain Blocks" -^> Setup URP Pipeline Asset,
    echo then "Create Main Scene", then press Play.
    echo To make the .exe: "Brain Blocks" -^> Build Windows EXE.
    start "" "%UNITY_EXE%" -projectPath "%CD%"
    exit /b 0
)

rem 3) Unity Hub fallback.
if exist "C:\Program Files\Unity Hub\Unity Hub.exe" (
    echo Unity 2022.3 editor not found, opening Unity Hub.
    echo Install Unity 2022.3 LTS, then Open this folder as a project:
    echo   %CD%
    start "" "C:\Program Files\Unity Hub\Unity Hub.exe"
    pause
    exit /b 0
)

echo Unity was not found on this PC.
echo.
echo Please install:
echo   1. Unity Hub        https://unity.com/download
echo   2. Unity 2022.3 LTS with "Windows Build Support" module
echo Then double-click this start.bat again, or open this folder
echo as a project from Unity Hub:
echo   %CD%
echo.
pause
endlocal
