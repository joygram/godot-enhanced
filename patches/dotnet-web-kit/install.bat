@echo off
rem Installs the C# web export files on Windows. Run from the extracted folder.
set /p VERSION=<"%~dp0version.txt"
if not defined VERSION echo Error: version.txt not found next to install.bat. & exit /b 1
set "TEMPLATE_FOLDER=%AppData%\Godot\export_templates\%VERSION%"
set "NUGET_FOLDER=%AppData%\NuGet\nuget"

echo Copying export templates to "%TEMPLATE_FOLDER%"...
md "%TEMPLATE_FOLDER%" 2>nul
copy /y "%~dp0web_release.zip" "%TEMPLATE_FOLDER%" >nul
copy /y "%~dp0web_debug.zip" "%TEMPLATE_FOLDER%" >nul
rem Single-threaded templates (Thread Support off: no COOP / COEP headers needed)
if exist "%~dp0web_nothreads_release.zip" copy /y "%~dp0web_nothreads_release.zip" "%TEMPLATE_FOLDER%" >nul
if exist "%~dp0web_nothreads_debug.zip" copy /y "%~dp0web_nothreads_debug.zip" "%TEMPLATE_FOLDER%" >nul
if exist "%~dp0web_coreclr_nothreads_release.zip" copy /y "%~dp0web_coreclr_nothreads_release.zip" "%TEMPLATE_FOLDER%" >nul
if exist "%~dp0web_coreclr_nothreads_debug.zip" copy /y "%~dp0web_coreclr_nothreads_debug.zip" "%TEMPLATE_FOLDER%" >nul

echo Copying NuGet packages to "%NUGET_FOLDER%"...
md "%NUGET_FOLDER%" 2>nul
copy /y "%~dp0nuget\*" "%NUGET_FOLDER%" >nul

rem Run dotnet from a folder without global.json so the SDK choice is not forced.
pushd "%TEMP%"
dotnet nuget add source "%NUGET_FOLDER%" --name NugetSource
echo Installing workload wasm-tools (.NET 11 SDK)...
dotnet workload install wasm-tools
popd

echo Done. Projects must target net11.0. With an SDK newer than 11 run: dotnet workload install wasm-tools-net11
if not defined GODOT_ENHANCED_SETUP pause
