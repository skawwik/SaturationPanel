@echo off
REM Сборка через компилятор .NET Framework (есть в каждой Windows).
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /target:winexe /out:SaturationPanel.exe /win32icon:app.ico /win32manifest:app.manifest /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Program.cs MainForm.cs Controls.cs Native.cs Daemon.cs AssemblyInfo.cs
echo Done.
pause
