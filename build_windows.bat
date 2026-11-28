@echo off
echo === KlinWin v1.0.0 - Build Nativo C# WPF (.NET 8) ===
dotnet publish KlinWinWpf\KlinWin.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
echo.
echo Pronto! Seu executavel portatil esta em: dist\KlinWin.exe
pause
