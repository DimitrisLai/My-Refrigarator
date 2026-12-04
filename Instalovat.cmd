@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto framework
set "BUILD=%~dp0Mrazak-setup-%RANDOM%-%RANDOM%.exe"
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll /out:"%BUILD%" "%~dp0Mrazak.cs" "%~dp0Freezer20.cs"
if errorlevel 1 goto error
start "" /wait "%BUILD%" --overit
if errorlevel 1 goto error
move /y "%BUILD%" "%~dp0Mrazak.exe" >nul
if errorlevel 1 goto error
start "" "%~dp0Mrazak.exe"
exit /b 0
:framework
echo Instalace vyzaduje Microsoft .NET Framework 4.x pro Windows.
pause
exit /b 1
:error
if exist "%BUILD%" del "%BUILD%"
echo Instalace se nezdarila. Zavrete Mrazak na obou pocitacich
echo a overte opravneni k zapisu do sdilene slozky.
pause
exit /b 1
