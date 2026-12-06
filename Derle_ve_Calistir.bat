@echo off
title BandiRec Studio PRO v1.2 (GPU H.264 MP4) Derleyici
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:winexe /win32icon:"%~dp0BandiRec.ico" /out:"%~dp0BandiRec.exe" /optimize+ /r:System.dll,System.Drawing.dll,System.Windows.Forms.dll,Microsoft.VisualBasic.dll "%~dp0AppLog.cs" "%~dp0ProControls.cs" "%~dp0UiKit.cs" "%~dp0ShellThumbs.cs" "%~dp0RecorderEngine.cs" "%~dp0Mp4HardwareWriter.cs" "%~dp0DxgiCapture.cs" "%~dp0Webcam.cs" "%~dp0StudioOverlays.cs" "%~dp0MainForm.cs" "%~dp0MainForm.UI.cs"
if %ERRORLEVEL% EQU 0 (
    start "" "%~dp0BandiRec.exe"
) else (
    pause
)
