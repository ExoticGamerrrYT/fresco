@echo off
rem Double-click to build dist\Fresco.exe (uses only what ships with Windows).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if errorlevel 1 pause
