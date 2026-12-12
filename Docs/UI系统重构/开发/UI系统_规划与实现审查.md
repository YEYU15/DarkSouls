# UI 系统规划与实现审查

本次审查覆盖当前工作目录中的 SampleScene、UI 与输入代码、资源、背包设计文档及已有验证记录。以当前磁盘文件判断接入状态，以历史记录界定曾验证的行为。本次为静态审查，实体操作和当前版本 Play 未重新执行。

## 实现与证据

| 范围 | 审查结论 | 依据及证据边界 |
| --- | --- | --- |
| 正式场景与资源 | 已完成场景接入。构建列表启用 SampleScene，主菜单、库存面板、装备区、中央详情、负重及角色摘要均有场景引用。 | 核对场景中的 `mainMenuUI`、`equipmentArea`、`slotPrefab`、`tooltip`、`equipLoadText`、`characterStatsText`，以及输入模块指向项目输入资产。紧凑格 GUID 对应现有预制体。[SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity) · [构建配置](../../../ProjectSettings/EditorBuildSettings.asset) · [紧凑物品格](../../../Assets/Art/Prefabs/UI/InventorySlotCompact.prefab) |
| 主菜单、暂停和返回 | 已接入。Esc／Options 开关整套菜单。二级页面返回先尝试取消当前操作，再回一级菜单。随身包六格显示绑定及库存数量，选择后进入绑定编辑。 | `ToggleMainMenu`、`ReturnFromMenu`、`MainMenuUI.OpenPouch`。历史程序化 Play 验证暂停、入口和第六格，早于当前独立页面和后续输入改动。[InventoryManager](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs) · [MainMenuUI](../../../Assets/Scripts/Inventory/UI/MainMenuUI.cs) · [历史 Play 结果](../证据/SampleScene运行核查_20261110.json) |
| 分类、库存操作和换装 | 已接入。左栏切换装备槽、库存或候选。两条点选换装路径共用 `TryEquip`，候选按槽位兼容性筛选。操作菜单提供装备或绑定、移动、锁定、丢弃及取消。 | `ApplyPage`、`SelectCategory`、`OpenItemMenu`、`SubmitEquipmentSlot`、`SubmitInventorySlot`。静态记录覆盖布局、候选和空列表返回。实体换装、卸下、操作后的真实库存与模型待验收。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [InventoryEquipment](../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs) · [离屏记录](../证据/装备与背包分页/静态检查.txt) |
| 输入、焦点和提示 | 菜单输入及设备提示已接入。`UI/Submit` 使用设备用途绑定并显式绑定 E。菜单快捷键经输入快照分发。鼠标移动可选择可交互格。 | `InputSystemUIInputModule` 绑定 `Navigate`、`Submit` 等，`InventorySlotUI.OnPointerMove` 同步选择，`QuickbarHUD.LateUpdate` 更新提示。历史记录含虚拟设备或隔离检查，实体按键、目标一致性及提示覆盖待验收。[输入资产](../../../Assets/Settings/Input/InputSystem_Actions.inputactions) · [旧输入配置](../../../ProjectSettings/InputManager.asset) · [PlayerController](../../../Assets/Scripts/Controller/PlayerController.cs) · [InventorySlotUI](../../../Assets/Scripts/Inventory/UI/InventorySlotUI.cs) · [QuickbarHUD](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs) |
| 候选重量和负重 | 已接入。预览替换指定槽计算总重量，档位与实际装备共用规则，退出候选恢复实际读数。 | `ShowReplacementPreview`、`GetEquipWeightWithReplacement`、`GetLoadLevel`。阶段记录有隔离检查，当前 Play 中的确认及预览和实际一致性待验收。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [InventoryManager](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs) · [阶段任务](UI系统_阶段开发任务.md) |
| 排序与说明 | 已接入。排序只改变显示。手动顺序才可移动库存格。长说明在背包的阅读布局中分页。 | `SelectInventorySort`、`CompareInventorySlots`、`MoveInventorySlot`、`StepInventoryPage`、`SetReadingMode`。阶段记录有离屏检查及 720p、1080p 文字检查，当前实体输入及存档重载联动待验收。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [TooltipUI](../../../Assets/Scripts/Inventory/UI/TooltipUI.cs) · [InventorySave](../../../Assets/Scripts/Save/InventorySave.cs) |
| 右栏、简易布局和装备属性 | S8 的右栏切换与简易布局、S9 的手持装备自身攻击力对比已接入。 | `ToggleRightSummary`、`ToggleCompactDisplay` 接收暂停菜单快捷键。简易模式保留名称和底栏，换装候选会展开完整信息。`GetHandAttackComparison` 读取当前手持装备及候选定义。实体输入、画面和换装结果待验收。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [InventoryEquipment](../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs) |

## 差异、缺口与处理建议

| 编号 | 发现与依据 | 建议处理 |
| --- | --- | --- |
| A1 旧需求与正式页面冲突 | 背包 PRD §3.5、§3.7 仍写同屏分栏和拖拽换装，部分早期文档仍写 Tab 直达。当前 `InventoryManager` 已分开主菜单入口，`ApplyPage` 交替显示库存和装备区，`BeginEquippedDrag` 在独立页面直接返回。[背包 PRD](../../背包系统/开发/背包系统_PRD.md) · [InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [KeyboardInput](../../../Assets/Scripts/Input/KeyboardInput.cs) | 用户已确认保留点选换装，跨页拖拽换装退出开发范围。验收按点选换装、库存拖拽和快捷绑定分别记录。 |
| A2 暂停内直接使用的规格冲突 | 调研 §2.2、§2.5 记录法环使用入口。背包 PRD §3.5 列使用，当前 `OpenItemMenu` 没有使用命令，`InventoryManager.UseItem` 拒绝 `IsOpen`，主菜单随身包选择进入编辑。[背包 PRD](../../背包系统/开发/背包系统_PRD.md) · [InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [InventoryManager](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs) | 若采用当前交互，明确写入规格。若要暂停内使用，先定时间、动作、失败提示、扣量和是否关闭菜单。 |
| A3 逐层取消 | 用户确认取消只退一层。`CancelItemActions` 让丢弃确认和从物品发起的装备、绑定、移动选择返回操作菜单，并选回对应命令。取消按钮、遮罩与返回键共用该入口。[场景按钮绑定](../../../Assets/UnityDefaults/Scenes/SampleScene.unity) · [InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) | 本次已接入。待用实体设备复验各层焦点。拖拽中单独取消仍是调研候选。 |
| A4 设备提示覆盖 | 移动与绑定选择使用通用任务文字，按键由 `QuickbarHUD` 按 `UIPromptSource` 和当前任务显示。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [QuickbarHUD](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs) | S8 已补齐这两处提示。用实体设备验收进入任务后切换设备，并核对各状态的文案。 |
| A5 混合输入还有同帧验收 | `OnPointerMove` 已让悬停移动更新焦点，鼠标静置及拖拽时不会按此入口抢焦点。当前安装的 Input System 1.19.0 中，`InputSystemUIInputModule.Process` 先处理导航再处理指针。同帧进入 B 并触发 Submit 时，B 的悬停事件可能尚未处理。R 还走独立的快照链路，具体时序需分开核对。[InventorySlotUI](../../../Assets/Scripts/Inventory/UI/InventorySlotUI.cs) · [包配置](../../../Packages/manifest.json) · [PlayerController](../../../Assets/Scripts/Controller/PlayerController.cs) | 先做实体复现，区分先悬停再按和同帧操作。确认有误操作再调整输入时序。 |
| A6 库存刷新后的选中位置 | `RefreshInventory` 按库存堆的运行时标识找回原来选中的那堆物品。锁定、解锁、部分丢弃或切换排序后，即使物品换了位置也继续选中。原堆消失时选相邻一格，背包当前分类为空时选回分类标签。最近获得的时间和标记仍按物品编号共享。排序模式和库存堆标识仅用于本次运行，`InventorySave` 保存实际库存顺序、锁定和绑定。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [InventorySlot](../../../Assets/Scripts/Inventory/Data/Slots/InventorySlot.cs) · [InventorySave](../../../Assets/Scripts/Save/InventorySave.cs) | 编译和离线检查通过，覆盖锁定、解锁、按数量排序后部分丢弃、同名不同堆及清空分类。SampleScene 中的键鼠和手柄选中框、滚动位置待验收。 |
| A7 翻页在当前上下文的含义 | `StepInventoryPage` 在背包阅读模式且正文多页时优先翻正文。其他背包浏览情况下按可见行翻库存。装备候选页不提供此快捷翻页，长正文阅读也仅在背包开放。调研附表只给通用翻页名，未规定项目的优先级。[InventoryPanelUI](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs) · [TooltipUI](../../../Assets/Scripts/Inventory/UI/TooltipUI.cs) | 保留当前实现记录。验收说明与库存都超过一页时底栏与行为一致。是否让候选列表及候选说明使用快捷翻页，由用户决定。 |
| A8 截图与设备范围 | 项目手柄提示使用 PS 术语。旧输入配置使用项目轴名和按钮编号，SampleScene 的玩家 Options 有已序列化值。L3 排序参考 Switch 2 左摇杆图例及补充报道，PS5 官方背包图未列排序。调研中的 Xbox、Switch 图不能证明项目已适配这些设备。[调研报告 §3、图 6–10](../调研/艾尔登法环_UI与操作方式调研报告_20261104.md) · [输入配置](../../../ProjectSettings/InputManager.asset) · [SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity) | 当前先验收键鼠与目标 PS 实体手柄。如要支持 Xbox 或 Switch，再核对输入映射和对应图例。 |
| A9 右栏和候选属性的数据边界 | 右栏角色基础攻击来自 `StateManager.ATK`。S9 对比当前手持模型的 `WeaponData.ATK` 与候选的有效武器定义。战斗中 `WeaponController.GetAtk` 还会加上角色基础攻击。[StateManager](../../../Assets/Scripts/Manager/StateManager.cs) · [WeaponFactory](../../../Assets/Scripts/WeaponFactory.cs) · [WeaponController](../../../Assets/Scripts/Controller/WeaponController.cs) · [武器数据](../../../Assets/Resources/weaponData.json) | 候选攻击力读数待在 SampleScene 核对。DEF、抗性和能力需求等待对应玩法数据。 |
| A10 后续验证记录的范围 | 调研 §5、旧背包学习文档及接入恢复证据分别记录当时的布局和输入。独立页面后的离屏记录、S6 隔离检查及 S7 离屏检查覆盖面不同。 | 保留历史结论的时间范围。阶段任务分列接入与验收，实体检查记录设备、页面、操作及结果，避免用历史 Play 或静态截图替代当前验收。[接入恢复记录](../证据/UI接入恢复_20261110.md) · [阶段任务](UI系统_阶段开发任务.md) |

## 待用户决定

1. **使用。** 主菜单随身包及背包内是否要允许直接使用道具。
2. **可选功能。** 候选页翻页、状态帮助、HUD 按需显示和非 PS 手柄支持分别决定。先定实际需求、目标手柄与提示风格。制作、联网、肢体动作和系统菜单目前没有 UI 阶段排期。

S8 与 S9 可分别验收。先处理会改变实际操作对象或阻断退出的回归，再扩展显示。
