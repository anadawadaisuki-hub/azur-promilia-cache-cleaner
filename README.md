# 蓝色星原 着色器缓存修复器

Shader cache cleaner for **Azur Promilia** (蓝色星原：旅谣) on Windows.

## 这是个什么问题

游戏每次启动都会在 `%TEMP%` 下写一份**全新的**着色器缓存：

```
%TEMP%\YostarJP\AzurPromiliaJP\ShaderProgramCodeCache   (日服)
%TEMP%\manjuu\AzurPromilia\ShaderProgramCodeCache        (国服)
```

实测每次约 **430MB / 370 个文件**，而旧缓存**不复用、不删除**，两天就能堆到 3.3GB。
文件名里的程序 ID 每次启动都不同（`programID_4_shaderHash.spcb`），
所以旧文件永远不会被再次读取。

## 这个工具做什么

- 在游戏**未运行**时，清理上述目录里的 `*.spcb`；
- 三种策略：**智能阈值**（默认 3GB，可调 1~50GB）/ 每次退出后清理 / 仅手动；
- 可选「保留最近一次运行的缓存」，按会话判断，长会话也不会误删；
- 托盘常驻、累计释放统计、单文件 exe、无第三方依赖。

清理缓存**不会**导致重新加载着色器——因为旧缓存本来就没有被复用。

## 构建

只需要 Windows 自带的 .NET Framework 编译器（无需 Visual Studio）：

```bat
build.bat
```

或手动：

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /nologo /target:winexe /codepage:65001 /win32manifest:app.manifest ^
  /out:AzurCacheCleaner.exe ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  AzurCacheCleaner.cs
```

产物是单个 20KB 左右的 exe，Win10/11 直接运行。

## 使用

1. 下载 Releases 里的 zip，解压；
2. 双击 `AzurCacheCleaner.exe`（需要管理员权限，用于删除反作弊标记为高完整性的缓存文件）；
3. 安装后会注册计划任务（登录自启、最高权限），游戏退出后按策略自动清理。

卸载：程序内「卸载」按钮，或运行 `卸载.bat`。

## 权限说明

反作弊会把缓存文件标记为**高完整性级别**，普通权限删除会报「访问被拒绝」，
因此程序需要管理员权限，并通过计划任务在后台以最高权限运行。

## 杀软误报

程序未做代码签名，且行为包含「提权 + 写计划任务 + 批量删除临时文件」，
可能被启发式引擎标记。它只删除 `ShaderProgramCodeCache` 下的 `*.spcb`，
不联网、不注入、不修改游戏文件。源码在此，可自行审计或编译。

## 许可

MIT

## 杀软检测说明

本程序未做代码签名，VirusTotal 上有 4/68 引擎报毒，均为启发式/机器学习判定，
无具体病毒家族：

- Bkav Pro：`W32.Malware.7C40FE01`（该厂商对 .NET 小工具常年误报）
- SecureAge：`Malicious`（无家族名）
- CrowdStrike：`Win/malicious_confidence_60%`（置信度仅 60%）
- SentinelOne：`Static AI - Suspicious PE`（通用可疑判定）

程序只删除 `%TEMP%` 下 `ShaderProgramCodeCache` 里的 `*.spcb`，不联网、不注入、
不修改游戏文件。源码公开，可自行审计或编译。

VirusTotal: https://www.virustotal.com/gui/file/6cc8dcb95b99bf76c4149914bbcc79fca75de39c4dfc51e3f9062eba82691dfa
