# 待开发清单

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

- [ ] **收容蹒跚怪（Shambler）后囚犯面板异常**
  - 反馈：工坊 kongsucanmo，2025-06-06，「收容了蹒跚怪会被视为囚犯，导致囚犯管理面板无法正常使用」。
  - 已知：蹒跚怪是 Human pawn + `Hediff_Shambler`，被收容时 guest 状态就是 `Prisoner`，因此必然出现在 `mapPawns.PrisonersOfColony`（面板数据源）。
  - 现状：2026-12-04 找人实测**未能复现**，反馈者未提供 `Player.log`，无法定位具体异常栈。
  - 现有日志线索：仅有一条 `Attempted to calculate value for disabled stat ShootingAccuracyPawn (thing=B8)`，属 Verse 的 `Log.ErrorOnce` 一致性检查，非 mod 异常，不能作为定因依据。
  - 可选方向：在 `MainTabWindow_PrisonersTab.GetAllPrisoners()` 过滤掉收容平台上的实体（`CompHoldingPlatformTarget`），使实体不进入囚犯表格；需先拿到崩溃日志或稳定复现再决定是否加。

