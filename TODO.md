# 待开发清单

## 工程

- [ ] **迁移到 .NET 10（net10.0，SDK 风格 csproj）**
  - 背景：1.7 游戏运行时已是 .NET 10（自带 coreclr/hostfxr/runtimeconfig），`Assembly-CSharp` 与 `0Harmony` 均为 `NETCoreApp,Version=v10.0`。
  - 现状：本项目仍是 net481 旧格式 csproj，靠 .NET 10 兼容加载；一旦代码碰 `System.Reflection.Assembly` 这类类型就会撞 CS1705（门面版本冲突）。
  - 参照：SurgeryPolicy 已于 2026-12-05 完成同样迁移（SDK 风格 + `net10.0` + `dotnet build`，0 警告）。
  - 要点：
    - `<TargetFramework>net10.0</TargetFramework>`，去掉 System/System.Core/System.Data/System.Xml 旧框架引用；
    - `GenerateAssemblyInfo=false`（保留手写 `Properties/AssemblyInfo.cs`）；
    - `AppendTargetFrameworkToOutputPath=false`、`GenerateDependencyFile=false`；
    - OutputPath 指向 `1.7/Assemblies`，游戏引用（Assembly-CSharp/0Harmony/Waylith.UnityCompat/UnityStubs）全部 `Private=false`；
    - `1.6` 目录保持 net481 旧工具链单独构建，不要跟着迁。
  - 前置：本机已装 .NET SDK 10.0.404（winget `Microsoft.DotNet.SDK.10`）。

- [x] **补充 LICENSE 文件** —— 已完成（2027-01-01）：根目录已补 MIT `LICENSE`，README 许可小节已同步
  - 现状：仓库根目录无 LICENSE 文件，README 仅有「仅供学习与个人使用」的非正式说明，GitHub 无法识别许可。
  - 待办：定好协议（候选 MIT）后在根目录补 LICENSE，并同步更新 README 的许可小节。

## 功能

- [ ] **转化完成后自动招募（Convert after-action）**
  - 需求：囚犯互动模式设为「转化（Convert）」后，转化成功时自动切换为「招募（AttemptRecruit）」，无需手动改。
  - 来源：Steam 创意工坊反馈 JdogthaCowboy，2025-08-18。
  - 现状：游戏原生 `PrisonerInteractionModeDef` 没有 after-action 字段，需 mod 自行实现。
  - 实现要点：
    - 监听囚犯转化完成时机（`Pawn_IdeoTracker` 转化完成逻辑）后调用 `pawn.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.AttemptRecruit)`；
    - 增加设置开关「转化完成后自动招募」，默认关闭；
    - 注意与现有默认互动策略（一视同仁/按种族/按性别/因族因性）的触发顺序，避免被策略重置。

- [x] **出地图回来囚犯互动被重置（含汲血/血原质勾选）** —— 已定稿（2027-01-02）：原版刻意行为，不干预
  - 复现（1.7 实测，2027-01-01）：囚犯随商队离开地图再返回后，排他互动（奴役）变回维持生命，汲血/收取血原质非排他互动被清空；手术方案、基因提取、食物策略、剥光指定均保留，在押时长继续累计。
  - 已知：重置点已定位（1.7 日志栈）：`Pawn.ExitMap` 离图时调用 `guest.SetNoInteraction()` 清空互动；返回路径不经 `SetGuestStatus`（日志无记录，血原质默认开着也未恢复）。
  - 结论（已定稿）：不干预。离图重置是原版刻意行为（`Pawn.ExitMap` 显式调用 `SetNoInteraction`），PMP 默认仅在抓捕经 `SetGuestStatus` 时 set，回来后由玩家手动或用策略批量重设；不恢复原版状态、不另存副本。曾试的 ExitMap 快照还原、SpawnSetup 重应用默认、清空点重应用默认均已撤销。另：`SetGuestStatus` 后缀已修复重复重申问题——剥光触发派系关系变化时原版会批量重调用（日志栈确认），后缀现与原版早退条件对齐，仅在真正成为囚犯的转换时应用默认。
  - 来源：工坊反馈（抽血在其他地图带回去会默认变成原始方案）+ 本地实测确认。

- [ ] **更新通知信件（版本变更提示）**
  - 需求：mod 更新后让玩家知道：读取既有存档时以普通级信件（`LetterDefOf.NeutralEvent`）提示已更新至当前版本及要点；首次安装/新建游戏不弹；只有跨过版本线的重要更新才弹，小版本不打扰。
  - 实现要点：
    - 存档级 `GameComponent` 记录版本号（随存档保存）：`StartedNewGame` 只写入当前版不弹，`LoadedGame` 时比对；
    - 存档无记录时用存档头 mod 列表（`ScribeMetaHeaderUtility.loadedModIdsList`）区分：列表含本 mod packageId = 真升级（含 1.4 及更早存档）→ 弹；不含 = 中途装上 → 不弹只记录；
    - 通知版本线用常量控制（如 `NotifyFromVersion`）：只有当前版达到该线且存档记录低于该线时才弹，弹后记录追平当前版；
    - 当前版本号取与 About `<modVersion>` 同步的代码常量，两边同步 bump。
  - 参考：HugsLib Mod Update News（依赖型）、Show Mod Updates（玩家侧工具）；本方案自实现、无新依赖。

## 待确认问题

- [x] **收容蹒跚怪（Shambler）后囚犯面板异常** —— 已加过滤兜底（2026-12-04）
  - 反馈：工坊 kongsucanmo，2025-06-06，「收容了蹒跚怪会被视为囚犯，导致囚犯管理面板无法正常使用」。
  - 已知：蹒跚怪是 Human pawn + `Hediff_Shambler`，被捕获时 guest 状态就是 `Prisoner`，因此会出现在 `mapPawns.PrisonersOfColony`（面板数据源）。
  - 复现状态：找人实测未能复现，反馈者未提供 `Player.log`，具体异常列仍未知。
  - 处理：`MainTabWindow_PrisonersTab.GetAllPrisoners()` 已过滤 `IsShambler` 和 `IsEntity`——`IsEntity` 含 `Faction == Faction.OfEntities` 条件，被捕获后的蹒跚怪该条件为 false，故必须单独用 `IsShambler` 兜底。未装 Anomaly 时二者恒为 false。
  - 遗留：若后续拿到日志，仍需确认是否有其他列对异常 pawn 崩溃。

