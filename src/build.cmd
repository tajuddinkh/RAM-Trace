@echo off
setlocal
cd /d "%~dp0"
set "MSBUILD="
for /f "delims=" %%I in ('where msbuild.exe 2^>nul') do if not defined MSBUILD set "MSBUILD=%%I"
if not defined MSBUILD (
    if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" (
        for /f "usebackq delims=" %%I in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do if not defined MSBUILD set "MSBUILD=%%I"
    )
)
if not defined MSBUILD (
    echo MSBuild not found. Open a Visual Studio Developer Command Prompt with the .NET Framework 4.8 Developer Pack installed.
    exit /b 1
)
"%MSBUILD%" RAMTrace.csproj /t:Rebuild /p:Configuration=Release /p:Platform=AnyCPU /p:RestorePackages=false /verbosity:minimal
if errorlevel 1 exit /b 1
if not exist "bin\Release\RAM-Trace.exe" exit /b 1
certutil -hashfile "bin\Release\RAM-Trace.exe" SHA256
exit /b %ERRORLEVEL%
