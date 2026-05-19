@echo off
echo Compiling GarudaMissionPlannerPlugin directly...

set CSC="C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set MPPATH=C:\Program Files (x86)\Mission Planner

if not exist %CSC% (
    echo Error: Could not find C# Compiler at %CSC%
    pause
    exit /b
)

echo Found Compiler: %CSC%

%CSC% /target:library /out:GarudaMissionPlannerPlugin.dll ^
 /reference:"%MPPATH%\MissionPlanner.exe" ^
 /reference:"%MPPATH%\MissionPlanner.ArduPilot.dll" ^
 /reference:"%MPPATH%\MAVLink.dll" ^
 /reference:"%MPPATH%\GMap.NET.Core.dll" ^
 /reference:"%MPPATH%\MissionPlanner.Controls.dll" ^

 /reference:"%MPPATH%\MissionPlanner.Utilities.dll" ^
 /reference:"%MPPATH%\Newtonsoft.Json.dll" ^
 /reference:"C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\Common7\IDE\CommonExtensions\Microsoft\TestWindow\VsTest\TestHostNetFramework\netstandard.dll" ^

 /reference:System.dll ^
 /reference:System.Windows.Forms.dll ^
 /reference:System.Drawing.dll ^
 /reference:System.Core.dll ^
 /reference:System.Data.dll ^
 /reference:System.Web.Extensions.dll ^
 /reference:System.Net.Http.dll ^
 /reference:System.Xml.dll ^
 Plugin.cs ChatBox.cs Mcp\AiClient.cs Mcp\McpToolExecutor.cs Mcp\McpServer.cs Mcp\RagDocument.cs Mcp\RagService.cs Mcp\SurveyService.cs Mcp\FlightControlService.cs Mcp\VerticalScanService.cs Properties\AssemblyInfo.cs

if %ERRORLEVEL% EQU 0 (
    echo.
    echo ============================
    echo BUILD SUCCESSFUL
    echo ============================
    echo Copying to plugins...
    copy "GarudaMissionPlannerPlugin.dll" "%MPPATH%\plugins\"
    echo Copying KnowledgeBase...
    if not exist "%MPPATH%\plugins\KnowledgeBase" mkdir "%MPPATH%\plugins\KnowledgeBase"
    xcopy "KnowledgeBase\*.*" "%MPPATH%\plugins\KnowledgeBase\" /Y /E
    echo.
    echo Done. Restart Mission Planner.
) else (
    echo.
    echo BUILD FAILED.
)
pause
