@echo off
setlocal
if exist "%~dp0sdk\dotnet.exe" set "DOTNET_ROOT=%~dp0sdk"
if exist "%~dp0sdk\dotnet.exe" set "PATH=%~dp0sdk;%PATH%"
dotnet.exe %*
exit /b %ERRORLEVEL%
