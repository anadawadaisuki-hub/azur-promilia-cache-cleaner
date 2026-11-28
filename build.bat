@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo 找不到 csc.exe，请安装 .NET Framework 4.x
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /codepage:65001 /win32manifest:app.manifest ^
  /out:AzurCacheCleaner.exe ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  AzurCacheCleaner.cs
if errorlevel 1 (
  echo 编译失败
  pause
  exit /b 1
)
echo 编译完成: AzurCacheCleaner.exe
pause
