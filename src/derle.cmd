@ECHO OFF
PUSHD "%~dp0"
echo GoodbyeDPI-SmartTray derleniyor...
dotnet publish "GoodbyeDPI.SmartTray.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false
IF %ERRORLEVEL% EQU 0 (
    copy /Y "bin\Release\net8.0-windows\win-x64\publish\GoodbyeDPI-SmartTray.exe" "..\GoodbyeDPI-SmartTray.exe" >nul
    echo [OK] ..\GoodbyeDPI-SmartTray.exe guncellendi.
) ELSE (
    echo [HATA] Derleme basarisiz oldu.
)
POPD
pause
