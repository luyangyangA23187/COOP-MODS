@echo off
setlocal
node "%~dp0tools\coop.mjs" %*
exit /b %ERRORLEVEL%
