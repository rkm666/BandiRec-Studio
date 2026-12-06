@echo off
title BandiRec Setup v1.2 (GPU H.264 MP4) Paketleyici
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /win32icon:"%~dp0BandiRec.ico" /out:"%~dp0BandiRec.exe" /optimize+ /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.VisualBasic.dll "%~dp0AppLog.cs" "%~dp0ProControls.cs" "%~dp0UiKit.cs" "%~dp0ShellThumbs.cs" "%~dp0RecorderEngine.cs" "%~dp0Mp4HardwareWriter.cs" "%~dp0DxgiCapture.cs" "%~dp0Webcam.cs" "%~dp0StudioOverlays.cs" "%~dp0MainForm.cs" "%~dp0MainForm.UI.cs"
if %ERRORLEVEL% NEQ 0 pause & exit /b 1

"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /win32icon:"%~dp0BandiRec.ico" /out:"%~dp0BandiRec_Setup.exe" /optimize+ /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.CSharp.dll /resource:"%~dp0BandiRec.exe",BandiRec.exe /resource:"%~dp0BandiRec.ico",BandiRec.ico "%~dp0InstallerApp.cs"
if %ERRORLEVEL% EQU 0 (
    echo BASARILI! BandiRec_Setup.exe v1.2 hazir.
) else (
    pause
)
