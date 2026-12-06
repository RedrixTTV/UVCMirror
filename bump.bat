@echo off
rem Bumps the version in version.txt, which the app, build.bat and the installer all read.
rem   bump.bat          minor: 2.0.5 -> 2.1.0, and 2.9.x -> 3.0.0 (never 2.10.0)
rem   bump.bat patch    2.0.5 -> 2.0.6
rem   bump.bat major    2.0.5 -> 3.0.0
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File tools\bump-version.ps1 %1
