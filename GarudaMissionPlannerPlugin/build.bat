@echo off
echo Searching for MSBuild...

set MSBUILD=
set FOUND=0

REM Check for vswhere
if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" (
    for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do (
        set MSBUILD="%%i"
        set FOUND=1
    )
)

if %FOUND%==0 (
    REM Try common paths
    set MSBUILD="C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe"
    set FOUND=1
)

if %FOUND%==1 (
    echo Found MSBuild at %MSBUILD%
    echo Building Solution...
    %MSBUILD% GarudaMissionPlannerPlugin.csproj /p:Configuration=Release
    
    if %ERRORLEVEL% EQU 0 (
        echo.
        echo =========================================================
        echo Build Successful!
        echo Copying DLL to Mission Planner Plugins...
        echo =========================================================
        copy "bin\Release\net472\GarudaMissionPlannerPlugin.dll" "C:\Program Files (x86)\Mission Planner\plugins\"
        echo.
        echo Plugin installed. Please restart Mission Planner.
        pause
    ) else (
        echo Build Failed. Please check the errors above.
        pause
    )
) else (
    echo.
    echo Could not find MSBuild.exe.
    echo Please ensure you have Visual Studio 2019 or 2022 installed.
    echo or .NET Desktop Development workload enabled.
    pause
)
