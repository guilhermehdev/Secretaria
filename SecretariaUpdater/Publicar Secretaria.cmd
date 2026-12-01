@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Preparar-Publicacao.ps1" %*
set "resultado=%ERRORLEVEL%"
echo.
if /I not "%~1"=="-SomenteCompilar" pause
exit /b %resultado%
