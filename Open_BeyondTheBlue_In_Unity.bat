@echo off
set "UNITY_EXE=C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
set "PROJECT_DIR=%~dp0"

if not exist "%UNITY_EXE%" (
    echo Unity 6000.6.11f1 not found at "%UNITY_EXE%".
    echo Please open this folder via Unity Hub instead.
    pause
    exit /b 1
)

echo Launching Beyond the Blue in Unity 6...
start "" "%UNITY_EXE%" -projectPath "%PROJECT_DIR%"
