@echo off
rem Removes PLC-Framework. Asks what to remove before touching anything.
rem
rem Bypass, because the default execution policy is Restricted and a script opened from a
rem share counts as remote. It applies to THIS invocation only and changes nothing on the
rem machine.
rem
rem Run as administrator to remove the machine-wide parts - the applications under
rem Program Files and the V20 Add-In inside TIA's own installation. Without elevation the
rem per-user parts still go, and the rest is reported rather than half-done.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
set "code=%ERRORLEVEL%"

rem Opened from Explorer the window closes with the script, and what it said goes with it.
rem With switches it was typed or called by something, which must not be left waiting.
if "%~1"=="" pause
exit /b %code%
