# Prisoner Management Panel / 囚犯管理面板

A RimWorld mod that adds a dedicated **Prisoners** tab to the main menu, so you can manage all prisoners of your colony in one place.

在主菜单增加「囚犯」标签页，集中查看和管理殖民地里的所有囚犯。

- Steam Workshop ID: **3523828989**
- packageId: `radio14.PrisonerManagementPanel`

## Features / 功能

- **囚犯总览表格**：姓名、意识形态、异种类型、食物限制、性别、年龄、医疗护理等列
- **囚犯互动模式**：批量设置囚犯互动方式，支持「一视同仁 / 按种族 / 按性别 / 因族因性」四种策略
- **血原质与汲血**：开关血原质采集、汲血，并支持设为新囚犯的默认行为
- **基因提取管理**：选择目标基因、自动调度基因提取器，自动跳过正在基因重构或基因缺失休克的囚犯
- **手术策略**：按种族过滤手术配方、批量应用到囚犯、支持自定义策略与默认策略
- **其他列**：越狱间隔、招募抵抗、奴隶价格、剥光/掠夺等
- **异常实体过滤**：蹒跚怪等 Anomaly 异常实体不会混入囚犯列表

## Compatibility / 兼容性

| RimWorld | 状态 |
|---|---|
| 1.5 | 支持（使用上一版构建，不含 1.2.0 的修复） |
| 1.6 | 支持 |
| 1.7 | 支持 |

- 需要 **Harmony**（`brrainz.harmony`）

## Install / 安装

- 创意工坊订阅：<https://steamcommunity.com/sharedfiles/filedetails/?id=3523828989>
- 或手动放入 `RimWorld/Mods/PrisonerManagementPanel/`，并在 Mods 列表启用 Harmony 后启用本 mod

## Build / 构建

- Visual Studio 2022 的 MSBuild，目标 .NET Framework 4.8.1
- 编译引用游戏本体的 `Assembly-CSharp.dll`、`0Harmony.dll`（Harmony mod 内）及 Unity 相关程序集，路径见 `PrisonerManagementPanel/PrisonerManagementPanel.csproj`，需按本地环境调整
- 所有引用已设为 `<Private>False</Private>`，避免把游戏程序集复制进 mod 包
- 构建输出：`1.x/Assemblies/PrisonerManagementPanel.dll`

分支说明：

| 分支 | 用途 |
|---|---|
| `master` | RimWorld 1.6 构建线 |
| `feature/1.7` | RimWorld 1.7 构建线 |

## License / 许可

本项目采用 [MIT License](LICENSE) 开源，详见根目录 `LICENSE` 文件。RimWorld 及相关素材版权归 Ludeon Studios 所有，本许可不授予其权利。
