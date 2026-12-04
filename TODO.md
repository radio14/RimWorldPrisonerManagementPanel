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
