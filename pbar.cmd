@echo off
setlocal
if defined PBAR6_OWN_WINDOW title pbar asks you
if exist "%~dp0company\sdk\dotnet.exe" set "DOTNET_ROOT=%~dp0company\sdk"
if exist "%~dp0company\sdk\dotnet.exe" set "PATH=%~dp0company\sdk;%PATH%"
set "PBAR6_COPY=%TEMP%\pbar6-tool-%RANDOM%%RANDOM%"
mkdir "%PBAR6_COPY%"
dotnet build "%~dp0src\Pbar6.Tool" --nologo --verbosity quiet > "%PBAR6_COPY%\build.log" 2>&1 || (powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0src\Pbar6.Tool\show-build.ps1" "%PBAR6_COPY%\build.log" & rmdir /s /q "%PBAR6_COPY%" & (if defined PBAR6_OWN_WINDOW pause) & exit /b 1)
xcopy /e /i /q /y "%~dp0src\Pbar6.Tool\bin\Debug" "%PBAR6_COPY%" > nul
dotnet "%PBAR6_COPY%\Pbar6.Tool.dll" %*
set "PBAR6_CODE=%ERRORLEVEL%"
rmdir /s /q "%PBAR6_COPY%"
if defined PBAR6_OWN_WINDOW pause
exit /b %PBAR6_CODE%
