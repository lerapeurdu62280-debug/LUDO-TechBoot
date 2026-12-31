@echo off
fsutil dirty query %systemdrive% >nul 2>&1 || (powershell -NoProfile -WindowStyle Hidden -Command "Start-Process '%~f0' -Verb RunAs -WindowStyle Hidden" & exit /b)
start "" powershell -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "%~dp0Verifier.ps1"
