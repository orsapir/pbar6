@echo off
setlocal
set "PBAR6_COPY=%TEMP%\pbar6-tool-%RANDOM%%RANDOM%"
mkdir "%PBAR6_COPY%"
dotnet build "%~dp0src\Pbar6.Tool" --nologo --verbosity quiet > "%PBAR6_COPY%\build.log" 2>&1 || (type "%PBAR6_COPY%\build.log" & rmdir /s /q "%PBAR6_COPY%" & exit /b 1)
xcopy /e /i /q /y "%~dp0src\Pbar6.Tool\bin\Debug\net10.0" "%PBAR6_COPY%" > nul
dotnet "%PBAR6_COPY%\Pbar6.Tool.dll" %*
set "PBAR6_CODE=%ERRORLEVEL%"
rmdir /s /q "%PBAR6_COPY%"
exit /b %PBAR6_CODE%
