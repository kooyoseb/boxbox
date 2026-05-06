@echo off
setlocal

set "ROOT=%~dp0"
set "PROJECT=%ROOT%boxbox\boxbox.csproj"
set "OUT=%ROOT%dist\win-x64"

echo Building boxbox single exe...
dotnet publish "%PROJECT%" -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true ^
  -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true ^
  -p:DebugType=None ^
  -p:DebugSymbols=false ^
  -p:PublishReadyToRun=false ^
  -p:PublishDir="%OUT%\"

if errorlevel 1 (
  echo Build failed.
  exit /b 1
)

echo.
echo Done.
echo Output: %OUT%\boxbox.exe
endlocal
