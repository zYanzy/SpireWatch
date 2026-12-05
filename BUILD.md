# 尖塔浏览器 v0.2.1 源码构建

| 路径 | 用途 |
| --- | --- |
| `src/SpireWatch.Mod/` | 游戏内入口、联机房间共享和浏览器进程管理 |
| `src/SpireWatch.Viewer/` | WebView2 窗口、网址和关键词解析、直播页定位 |
| `src/Shared/` | 浏览器与 Mod 共用的网址验证 |
| `tests/` | 地址栏、直播间识别、多人发布和撤回的回归测试 |
| `Build.ps1`、`Install.ps1` | 本地构建和安装脚本 |

## 构建环境

- Windows x64 和 .NET SDK **10.0.404**，版本由 `global.json` 固定。
- 本机《杀戮尖塔 2》Steam 公开测试分支 **v0.114.0**。C# Mod 以 `net9.0` 构建，引用本机安装里的 `sts2.dll` 和 `GodotSharp.dll`。
- 游戏的 `mods\STS2-RitsuLib` 中安装 **RitsuLib 0.6.16**。从发布页下载 `STS2-RitsuLib.0.6.16.variant-pack.zip`，解压后保留 `RitsuLib.References.props`、`compat` 和 `shared` 等子目录。 [RitsuLib 0.6.16](https://github.com/BAKAOLC/STS2-RitsuLib/releases/tag/v0.6.16)
- 浏览器采用 .NET 10 WinForms 和 NuGet 包 `Microsoft.Web.WebView2` **1.0.4370.26**。运行时使用系统的 WebView2 Evergreen Runtime。

## 构建和测试

在源码包解压目录打开 PowerShell。将示例路径换成你的 Steam 游戏位置。

```powershell
$game = 'F:\SteamLibrary\steamapps\common\Slay the Spire 2'
.\Build.ps1 -GameDirectory $game
dotnet run --project .\tests\AddressInput.Tests -c Release
dotnet run --project .\tests\RoomShareState.Tests -c Release
```

构建产物位于 `artifacts\SpireWatch.Mod`。退出游戏后，可以按使用说明手动复制该目录，也可以运行 `.\Install.ps1 -GameDirectory $game`。脚本安装尖塔浏览器，RitsuLib 由游戏目录提供。

源码包包含项目的全部 C# 源码、工程文件、Mod 清单和测试。游戏程序集及依赖在本机构建时引用。
