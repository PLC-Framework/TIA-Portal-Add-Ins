@echo off
rem Installs PLC-Framework without touching the machine's execution policy.
rem
rem Windows blocks .ps1 files twice over: the default policy is Restricted, and a script
rem opened from a share counts as remote even when the policy allows local ones. Bypass
rem clears both for THIS invocation only - nothing is changed for anything else, and the
rem bypass itself needs no elevation.
rem
rem RUN THIS AS ADMINISTRATOR. Not for the bypass above, but because the applications go under
rem Program Files and V20's Add-In folder is inside TIA's own installation. An elevated session
rem cannot see a mapped drive - it belongs to the logon session that made it - so from a share,
rem open this file by its UNC path.
rem
rem %* passes the switches through, -ToolsOnly for instance.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0step2-deploy-vm.ps1" %*
set "code=%ERRORLEVEL%"

rem Opened from Explorer the window closes with the script, and what it said goes with it.
rem With switches it was typed or called by something, which must not be left waiting.
if "%~1"=="" pause
exit /b %code%
