@echo off
rem Installs the C# web export files on Windows. Run from the extracted folder.
set /p VERSION=<"%~dp0version.txt"
if not defined VERSION (echo Missing version.txt & exit /b 1)
set "TEMPLATE_FOLDER=%AppData%\Godot\export_templates\%VERSION%"
set "NUGET_FOLDER=%AppData%\NuGet\nuget"

echo Copying export templates to "%TEMPLATE_FOLDER%"...
md "%TEMPLATE_FOLDER%" 2>nul
if not exist "%~dp0web_mono_release.zip" (echo Missing Mono release template & exit /b 1)
for %%F in (release debug nothreads_release nothreads_debug) do (
    if exist "%~dp0web_mono_%%F.zip" (
        copy /y "%~dp0web_mono_%%F.zip" "%TEMPLATE_FOLDER%\web_mono_%%F.zip" >nul || exit /b 1
        copy /y "%~dp0web_mono_%%F.zip" "%TEMPLATE_FOLDER%\web_%%F.zip" >nul || exit /b 1
    )
)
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
