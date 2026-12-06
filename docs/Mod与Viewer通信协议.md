# Mod 与 Viewer 之间的通信协议

> 这份文件是 `src/SpireWatch.Mod` 与 `src/SpireWatch.Viewer` 之间唯一的接口约定。
> 两个目录由不同人负责，但**这份协议属于共同所有**：任何一行改动都要两人同时确认，并同步修改本文档。
> 现状：这个契约此前只存在于代码里，改动一边时另一边不会报错、只会静默失效。所以先把它写下来。

---

## 1. 进程模型

Viewer 不是常驻服务，而是**由 Mod 启动并托管的子进程**。

```
游戏(SlayTheSpire2.exe)
  └── SpireWatch.Mod (DLL，跑在 Godot 进程内)
        └── SpireWatch.Viewer.exe  ← 通过 stdin/stdout 通信，无网络端口
```

启动方式（`src/SpireWatch.Mod/ViewerProcess.cs`）：

- 可执行文件：`<mod 目录>/viewer/SpireWatch.Viewer.exe`
- 参数：`--game-pid <游戏进程 PID>`
- `UseShellExecute = false`、`RedirectStandardInput = true`、`RedirectStandardOutput = true`、`CreateNoWindow = true`
- Viewer 侧（`Program.cs`）只有在 **参数形如 `--game-pid <正整数>` 且 stdin 被重定向**时才进入「集成模式」：不出现在任务栏、置顶、随游戏窗口显隐。否则视为独立模式，自己弹窗显示（便于单独调试）。

**不变量**：Viewer 一旦读到 stdin 结束（Mod 退出或管道断开），必须自行关闭并退出。

## 2. 传输格式

- 编码 UTF-8，**每行一条命令**，`\n` 结尾。
- Mod → Viewer 走 stdin；Viewer → Mod 走 stdout。
- 没有握手、没有心跳、没有版本协商。**命令名本身就是版本**。

## 3. 命令表（Mod → Viewer）

| 命令 | 参数 | 语义 | 是否回复 |
| --- | --- | --- | --- |
| `show` | 无 | 显示浏览器窗口，不改变当前页面 | 否 |
| `watch-page <url>` | 已通过校验的绝对 URL | 导航到该 URL，并标记为「跟随房间共享」状态，然后显示窗口 | 否 |
| `get-page <requestId>` | 十进制正整数（ulong） | 读取当前页地址 | 是，见第 4 节 |
| `play-oh <clipIndex>` | 十进制整数（`0`～`5`） | 播放对应序号的「哦」声切片并推进本地顺序指针，不主动弹出隐藏窗口，不回发 `oh-played` | 否 |
| `stop-room` | 无 | 仅当当前处于「跟随房间」状态时关闭窗口；否则忽略 | 否 |
| `close` | 无 | 关闭窗口并退出进程 | 否 |

匹配规则不变量：

- 命令名逐字匹配、区分大小写，用前缀判断（`StartsWith(..., StringComparison.Ordinal)`），**不要改成忽略大小写**。
- `watch-page `、`get-page ` 与 `play-oh ` 后面**必须有一个空格**，位置偏移写死（`watch[11..]`、`request.AsSpan(9)`、`oh.AsSpan(8)`）。
- `<requestId>` 与 `<clipIndex>` 用 `InvariantCulture` 解析和输出，**不得使用当前区域格式**。

## 4. 回复与事件表（Viewer → Mod）

1. 当前页地址回复：

```
page <requestId> <url>
```

- 固定三段，空格分隔；Mod 侧用 `Split(' ', 3)` 解析，第三段整体作为 URL。
- `<requestId>` 必须原样带回请求里的那个数字；Mod 侧靠它丢弃过期回复。
- `<url>` 为空字符串表示「当前页不可共享」（非 http/https、含用户名密码、或超长）。Mod 收到空串要提示用户，不能当成地址去共享。
- URL 由 `Uri.AbsoluteUri` 产生，空格等字符已百分号编码，因此**不会出现裸空格**——这是三段式解析成立的前提，改动时不要破坏。

2. 本地点击「哦」声按钮事件：

```
oh-played <clipIndex>
```

- 前缀固定为 `oh-played `（区分大小写，`AsSpan(10)`），`<clipIndex>` 为 `0`～`5`（`InvariantCulture`）。
- 仅在用户主动点击按钮触发时发送；Mod 收到后通过合作房间转发给其他队友（由队友侧发送 `play-oh <clipIndex>` 播放，不再回传 `oh-played`，避免回环）。

## 5. 超时与重试（两侧都是硬编码的，改动要两边对齐）

| 场景 | 时限 | 行为 | 位置 |
| --- | --- | --- | --- |
| Mod 请求当前地址后无回复 | 2 秒 | 清空挂起请求，提示「未能读取当前网址，请重试」 | `WatchPanel.Tick` |
| 客户端发出共享请求未获确认 | 8 秒 | 标记 `RequestTimedOut`，提示「未收到房间确认，可重试」 | `RoomShare.Share` |
| 客户端等待确认期间重发 | 每 1 秒 | 重发同一请求（房主侧靠 request 序号幂等去重） | `RoomShare.Update` |
| 客户端轮询房间状态 | 无快照 2 秒 / 有快照 10 秒 | 向房主发 `Query` | `RoomShare.Update` |
| Mod 启动 Viewer 失败重试 | 2 次 | 仍失败则提示「浏览器启动失败，请检查安装文件」 | `ViewerProcess.Show` |

## 6. 校验与安全边界

- 地址必须同时满足：长度 ≤ 2048、无控制字符、绝对 URI、scheme 为 http/https、无 userinfo、host 非空。实现在 `src/Shared/SharedAddress.cs`，三个工程共享，**这是唯一的校验真相源，不要在各处另写一份**。
- Viewer 侧还有独立的一道闸：`NavigationStarting` 中非 http/https 一律 `Cancel`，并禁用 `AreHostObjectsAllowed` 与 `IsWebMessageEnabled`。
- 斗鱼 6657 页面在共享时会被规范化成不带参数的公开地址（`SharedAddress.FromPage`），避免把带 `dyshid` 的个人参数发给队友。

## 7. 并发与状态语义（房主侧）

- 房主持有 `RoomShareState`：`Revision` 单调递增，`LastRequest[player]` 记录每人已接受的最大请求号。
- 因此**重复或过期的请求不会改变房间状态**，这是重试安全的基础；改动这里的比较符号等于破坏幂等。
- 客户端只接受：房主发来、`Revision` 更大（或相同但 `AcceptedRequest` 更大）的快照。乱序包直接丢弃。

## 8. 演进规则

1. 新增命令 → 用新名字（如 `get-page-v2`），不要改变已有命令的含义。
2. 必须删改语义时，两边同一天改完，并在本文档记录旧命令的移除版本。
3. 改完必须跑通：两个测试工程 + 两个项目构建 + 一次手工联机验证（见下）。

## 9. 手工验证清单（改协议后照做）

1. 单独运行 `SpireWatch.Viewer.exe`：应正常弹窗（独立模式）。
2. `echo show | .\SpireWatch.Viewer.exe --game-pid <StS2 的 PID>`：应出现窗口且不进任务栏。
3. 在游戏内点「浏览器」→ 打开 → 地址栏输入网址 → 点「共享当前网页」→ 另一台机器/局域网客户端应看到条目。
4. 撤回链接后，正在跟随的队友窗口应关闭，但已自行切换网页的窗口不受影响。
5. 关闭游戏 → Viewer 进程应随之退出（`viewer-<pid>.log` 里能看到命令流关闭记录）。

---

最后更新：【YYYY-MM-DD】 双方确认：【A】/【B】
