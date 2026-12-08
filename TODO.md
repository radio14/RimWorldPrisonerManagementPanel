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

## 功能

- [ ] **转化完成后自动招募（Convert after-action）**
  - 需求：囚犯互动模式设为「转化（Convert）」后，转化成功时自动切换为「招募（AttemptRecruit）」，无需手动改。
  - 来源：Steam 创意工坊反馈 JdogthaCowboy，2025-08-18。
  - 现状：游戏原生 `PrisonerInteractionModeDef` 没有 after-action 字段，需 mod 自行实现。
  - 实现要点：
    - 监听囚犯转化完成时机（`Pawn_IdeoTracker` 转化完成逻辑）后调用 `pawn.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.AttemptRecruit)`；
    - 增加设置开关「转化完成后自动招募」，默认关闭；
    - 注意与现有默认互动策略（一视同仁/按种族/按性别/因族因性）的触发顺序，避免被策略重置。

## 待确认问题

- [x] **收容蹒跚怪（Shambler）后囚犯面板异常** —— 已加过滤兜底（2026-12-04）
  - 反馈：工坊 kongsucanmo，2025-06-06，「收容了蹒跚怪会被视为囚犯，导致囚犯管理面板无法正常使用」。
  - 已知：蹒跚怪是 Human pawn + `Hediff_Shambler`，被捕获时 guest 状态就是 `Prisoner`，因此会出现在 `mapPawns.PrisonersOfColony`（面板数据源）。
  - 复现状态：找人实测未能复现，反馈者未提供 `Player.log`，具体异常列仍未知。
  - 处理：`MainTabWindow_PrisonersTab.GetAllPrisoners()` 已过滤 `IsShambler` 和 `IsEntity`——`IsEntity` 含 `Faction == Faction.OfEntities` 条件，被捕获后的蹒跚怪该条件为 false，故必须单独用 `IsShambler` 兜底。未装 Anomaly 时二者恒为 false。
  - 遗留：若后续拿到日志，仍需确认是否有其他列对异常 pawn 崩溃。

