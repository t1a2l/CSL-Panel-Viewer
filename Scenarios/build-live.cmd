@echo off
rem build-live.cmd mod.csproj scenario.csproj outputFolder [extra.dll ...]
rem scenario.csproj can be "-": then only the mod is built.
rem Builds the mod for the live view only. CoreBuild is the compile without the project's "after build" steps, so a step
rem that copies the mod to the game's mod folder never runs; LOCALAPPDATA is redirected as a second safeguard.
setlocal
set "MOD=%~f1"
set "MODDIR=%~dp1"
set "NAME=%~2"
set "SCENARIO=%~f2"
set "SCENARIODIR=%~dp2"
set "LIVE=%~f3"
if not exist "%LIVE%\mod" mkdir "%LIVE%\mod"
:extra
if "%~4"=="" goto build
copy /y "%~4" "%LIVE%\mod\" >nul || (echo error: cannot copy %4& exit /b 1)
shift /4
goto extra
:build
if "%NAME%"=="-" goto net35
if not exist "%SCENARIODIR%obj\project.assets.json" dotnet restore "%SCENARIO%" -v:q -nologo || exit /b 1
:net35
rem .NET 3.5 for mods whose project does not bring it itself
set "NET35="
for /d %%d in ("%USERPROFILE%\.nuget\packages\microsoft.netframework.referenceassemblies.net35\*") do set "NET35=%%d\build"
if defined NET35 set NET35="-p:TargetFrameworkRootPath=%NET35%"
if not exist "%MODDIR%obj\project.assets.json" dotnet restore "%MOD%" -v:q -nologo || exit /b 1
dotnet build "%MOD%" -nologo -v:q -clp:NoSummary --no-restore -t:CoreBuild "-p:CustomAfterMicrosoftCommonTargets=%~dp0build-live.targets" %NET35% -p:ResGenExecuteAsTool=false -p:Configuration=Debug -p:Platform=AnyCPU "-p:OutDir=%LIVE%\mod\\" "-p:IntermediateOutputPath=%LIVE%\obj\\" "-p:LOCALAPPDATA=%LIVE%\unused" || exit /b 1
if "%NAME%"=="-" exit /b 0
dotnet build "%SCENARIO%" -nologo -v:q -clp:NoSummary "-p:OutDir=%LIVE%\scenario\\" "-p:ModBuild=%LIVE%\mod\\" || exit /b 1
