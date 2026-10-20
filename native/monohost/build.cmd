@echo off
rem Builds out\monohost.exe (32-bit, static CRT). Its own image sits at 0x30000000 so TS3W.exe can map at 0x400000 (docs/119 §8).
rem Run: out\monohost.exe <repo>\game-copy\monohost\TS3W.exe <repo>\game-copy\assemblies
rem M1.2/M1.3: node tools/managed-callgraph.ts hostdata, then add: m13 <repo>\game-copy\monohost\hostdata.txt [lenient]
rem (copy the exe alone into its folder so the game folder's ddraw.dll and .asi files are not loaded; log: out\monohost.exe.log)
setlocal
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSDIR=%%i"
if not defined VSDIR (echo Visual Studio with the C++ tools not found & exit /b 1)
call "%VSDIR%\VC\Auxiliary\Build\vcvars32.bat" >nul || exit /b 1
cd /d "%~dp0"
if not exist out mkdir out
cl /nologo /O2 /MT /W4 /WX /Foout\ /Feout\monohost.exe monohost.cpp kernel32.lib /link /BASE:0x30000000 /FIXED /DYNAMICBASE:NO /LARGEADDRESSAWARE || exit /b 1
del out\*.obj 2>nul
echo built out\monohost.exe
