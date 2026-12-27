@"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize /win32icon:"%~dp0chaoslog.ico" /resource:"%~dp0chaoslog.ico",app.ico /out:"%~dp0ChaosLog.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "%~dp0App.cs" "%~dp0Pages.cs" "%~dp0Tests.cs" "%~dp0Data.cs" "%~dp0Wire.cs" "%~dp0Sessions.cs" "%~dp0Art.cs" "%~dp0Notes.cs" || exit /b 1
@start "" /wait "%~dp0ChaosLog.exe" --selftest
@if errorlevel 1 (type "%TEMP%\chaoslog-test.txt" & echo. & echo SELFTEST FAILED & exit /b 1)
@echo selftest ok
