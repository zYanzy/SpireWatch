# AGENTS.md

给在本仓库工作的编码 agent 读。人类协作者也看这一份就够。

## 这是什么

《杀戮尖塔 2》Mod「尖塔浏览器」：游戏内入口 + 一个独立的 WebView2 浏览器进程，合作房间内成员可互相分享当前网页。

- `src/SpireWatch.Mod/` — net9.0，Godot + RitsuLib 0.6.16。游戏内 UI、房间状态机、托管 Viewer 子进程。
- `src/SpireWatch.Viewer/` — net10.0-windows，WinForms + WebView2。浏览器窗口、地址解析、窗口贴靠。
- `src/Shared/SharedAddress.cs` — 被三个工程以 Compile Link 共用，地址校验的唯一真相源。

## 构建与测试

```powershell
# 构建（GameDirectory 必须传，且该机器需在 mods\STS2-RitsuLib 装好 RitsuLib 0.6.16）
.\Build.ps1 -GameDirectory '<Slay the Spire 2 目录>'   # 产物：artifacts\SpireWatch.Mod

# 测试：两个都要跑，没有 dotnet test，它们是 console exe
dotnet run --project .\tests\AddressInput.Tests -c Release
dotnet run --project .\tests\RoomShareState.Tests -c Release
```

交付任何改动前：两个测试通过 + 受影响的工程 Release 构建通过。只改 Viewer 侧也要跑 Mod 侧构建——两侧共享 `SharedAddress`。

## 目录边界

改代码前先确认改的是哪一侧。跨侧需求先说清要什么，不要直接动。

- Mod 侧：`src/SpireWatch.Mod/`、`tests/RoomShareState.Tests/`
- Viewer 侧：`src/SpireWatch.Viewer/`、`tests/AddressInput.Tests/`
- 共同所有（改动必须两侧同一天改完并一起合入）：`src/Shared/`、命令通道相关字符串、`*.ps1`、`global.json`、`mod_manifest.json`

## 命令通道（改之前必须读）

Mod 启动 Viewer 子进程，走 stdin/stdout，每行一条，无握手无版本协商。

| Mod → Viewer | 参数 | 语义 | 回复 |
| --- | --- | --- | --- |
| `show` | 无 | 显示窗口，不换页 | 无 |
| `watch-page <url>` | 已校验的绝对 URL | 导航并标记「跟随房间」后显示 | 无 |
| `get-page <requestId>` | ulong 十进制 | 读当前页地址 | `page <requestId> <url>` |
| `stop-room` | 无 | 仅跟随状态下关闭窗口 | 无 |
| `close` | 无 | 关闭并退出 | 无 |

不变量（破坏其中任何一条，另一侧不会报错，只会静默失效）：

1. 命令名逐字前缀匹配（`Ordinal`），`watch-page ` / `get-page ` 后必须恰有一个空格，位置偏移写死在 `watch[11..]`、`AsSpan(9)`。
2. `requestId` 用 `InvariantCulture` 解析与输出，回传必须原样带回。
3. 回复固定三段 `page <n> <url>`，用 `Split(' ', 3)`；`<url>` 为空串表示当前页不可共享。URL 来自 `Uri.AbsoluteUri`，不含裸空格。
4. stdin 关闭即退出进程。改命令语义时用新名字（如 `get-page-v2`），不要原地改含义。
5. 地址校验只走 `SharedAddress.IsValid`，禁止就地另写一份。

超时（两侧硬编码，改动要两边对齐）：get-page 2 秒（`WatchPanel.Tick`）；共享确认 8 秒、期间每 1 秒重发（`RoomShare.Share/Update`）；房间状态轮询 2 秒（无快照）/ 10 秒（有快照）。

## 红线

- 不提交 `bin/`、`obj/`、`artifacts/`、`*.user`、本机游戏路径、`sts2.dll`、`GodotSharp.dll`、RitsuLib 的文件。
- 不单侧合入命令通道或 `SharedAddress` 的改动。
- 不重构对方目录的代码，不做「顺手」的格式化改动。
- 版本号只改 `mod_manifest.json` 的 `version`，发布时再同步 README / BUILD.md / 包名。
- 不把 `net9.0`(Mod) 与 `net10.0-windows`(Viewer) 统一成一个版本。Mod 必须匹配游戏运行时，这是刻意的。

## 已知易碎点

- `global.json` 锁 SDK 补丁号且 `rollForward: disable`，补丁号不符会让 `dotnet` 直接报「命令无法加载」——看到这个错先查 SDK，别怀疑命令写错。
- 构建强依赖本机游戏目录，换人换机器必踩；`GameDirectory` 每次手工传。
- `ViewerWindow.cs`（约 520 行）同时含工具栏、WebView2 生命周期、导航、贴靠、全屏、命令循环，是最大冲突源；`WatchPanel.cs` 含界面与房间编排。动它们前先说要动哪一块。
- 游戏本体 Steam 更新后，`RitsuLibReferenceTarget` 与 `sts2.dll` 引用可能整体失效，两侧同时失去可构建状态。
