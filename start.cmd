@echo off
rem Windows 端末キッティング方式 調査結果ビューアーの起動
rem 初回はビルドしてから起動する。2 回目以降もビルド差分だけなので数秒で立ち上がる。
setlocal
cd /d "%~dp0"

set "EXE=src\KittingViewer.App\bin\Release\net10.0-windows\KittingViewer.App.exe"

echo [1/2] ビルドしています...
dotnet build KittingViewer.slnx -c Release -v q --nologo
if errorlevel 1 (
    echo.
    echo ビルドに失敗しました。.NET 10 SDK が入っているか確認してください。
    pause
    exit /b 1
)

if not exist "%EXE%" (
    echo.
    echo 実行ファイルが見つかりません: %EXE%
    pause
    exit /b 1
)

echo [2/2] 起動します...
start "" "%EXE%"
endlocal
