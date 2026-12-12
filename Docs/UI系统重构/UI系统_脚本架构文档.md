# UI系统脚本架构

## 当前职责

| 类 | 职责 |
| --- | --- |
| InventoryManager | 主菜单与背包开关、暂停、返回层级；转交原库存和装备业务 |
| MainMenuUI | 装备、背包、返回游戏及六个随身包入口；显示真实绑定摘要 |
| InventoryPanelUI | 分类列表、装备位置、操作菜单、导航、角色摘要 |
| TooltipUI / InventorySlotUI | 当前物品图标、名称、数量、说明与选择反馈。鼠标移动到可操作的格子时同步 Unity 界面焦点，固定详情、确认和装备槽卸下使用同一个目标 |
| QuickbarHUD | 战斗四向格、生命条、下一道具预览、随身包显示和背包中的绑定编辑区域 |
| InventoryPageStyle | 1600×900 排版基准、页头与选中反馈、格底材质及原创徽记 |
| MainMenuSetup / InventoryLayoutSetup | 编辑器初次创建与排版；已有引用时返回，不自动修复被覆盖的场景 |

## 调用关系

KeyboardInput 的 Esc 和 PSInput 的 Options 都发起 MainMenuRequested。InventoryInputBuffer 在快照中分别保存两种来源，PlayerController 将两者交给 InventoryManager.ToggleMainMenu。在游戏中按键打开一级菜单，在菜单或背包中按键关闭整套菜单。一级菜单的装备、背包和随身包入口进入二级界面。Q、Backspace 和圆圈逐层返回。

ToggleMainMenu → Open → ShowMainMenu → MainMenuUI.Show。按钮调用 EnterInventory；ReturnFromMenu 先取消内部操作，再返回主菜单或关闭界面。IsOpen 表示整段暂停，IsInventoryVisible 控制快捷绑定编辑区域。

丢弃确认或从物品发起的目标选择调用 `CancelItemActions` 后，会退回该物品的操作菜单并选回对应命令。确认业务操作或关闭面板仍调用 `CloseItemActions` 清理本次状态。

SampleScene 的装备与背包使用独立视图，共用 InventoryPanelUI。EnterInventory 指定页面，ApplyPage 切换左栏。背包显示分类和五列库存网格，操作菜单在网格旁展开。装备显示六个武器格、四个防具格、一个护符格和两排共十个快捷道具格。确认装备部位后按 EquipmentData.CanEquipIn 过滤候选。确认候选调用 TryEquip，选择卸下调用 TryUnequip。返回时先恢复装备格及原焦点，再返回一级菜单。

`MainMenuUI.ApplyAppearance` 在启用时布置已有按钮，入口与背包分类共用原创徽记。鼠标主动移入时同步焦点，确认进入页面后记录实际入口，返回时恢复选中。 `QuickbarHUD` 读取 `StateManager.HP/MaxHP` 显示生命条，并与 `InventoryManager.CycleQuickbar` 共用 `GetNextQuickbarIndex` 确定下一道具。 [视觉迭代与验证](证据/主菜单与HUD视觉迭代_20261111/迭代记录.md)

装备页的主栏通过 `SubmitQuickbarSlot` 打开消耗品候选，`SubmitInventorySlot` 确认后调用原绑定入口并恢复目标格焦点。卸下快捷道具只清除绑定。使用原素瓶仍经 `InventoryManager.UseItem` 和 `StateManager.ChangeHP`，`QuickbarHUD.RefreshHealth` 同时刷新实际生命比例及当前值与上限。 [绑定与用药验证](证据/装备道具与生命值_20261111/验证记录.md)

装备槽页面按方块键卸下，依据法环 PS5 官方装备截图。PSInput 在暂停时采集该请求，PlayerController 交给 InventoryPanelUI.UnequipFocusedEquipment 按选中槽调用 TryUnequip。候选页的「卸下」按钮属于项目界面。[键位证据](调研/艾尔登法环_UI与操作方式调研报告_20261104.md#31-按平台核对的菜单键位)

键鼠菜单按 Windows 官方附表映射。方向键导航，E、Enter 或鼠标左键确认，右键打开当前物品、装备或快捷格的辅助菜单。Z／X 切换背包相邻分类，C／V 翻页。R 在装备页卸下当前部位，在背包页切换中央详情。T 打开背包排序。分类在首尾停留。[官方 Windows 键鼠附表](https://www.fromsoftware.jp/manual/eldenring/win/operation_appendix.html)

PS 手柄的 L1／R1 与 L2／R2 分别复用分类与翻页流程，依据官方 PS5 背包图例。[PS5 背包原图](https://www.fromsoftware.jp/manual/eldenring/resources/images/mainmenu1/fgr_03_ps5.jpg)

PS 方块键在背包切换中央详情，按下左摇杆打开排序。PS5 官方截图列出方块与翻页，排序键参考 Switch 2 官方截图的左摇杆按下，并由游戏操作报道交叉核对。[PS5 背包原图](https://www.fromsoftware.jp/manual/eldenring/resources/images/mainmenu1/fgr_03_ps5.jpg) [Switch 2 背包图](调研/图片/艾尔登法环UI_20261104/03_背包_Switch2.jpg) [GLHF 操作记录](https://www.inkl.com/news/elden-ring-how-to-create-a-custom-inventory-layout-for-pvp)

确认当前分类时保留筛选。有物品则进入第一格，空分类则停在标签。`OpenInventorySort` 打开排序窗口。确认顺序后，`RefreshInventory` 按真实下标和库存快照生成列表，锁定格优先，同组按名称或格内数量显示。手动顺序直接使用实际库存排列，也允许移动库存格。排序设置只影响本次运行的背包显示。确认排序后仍按真实下标恢复焦点。

`InventoryStorage.AddItem` 在成功入库后、通知界面前记录取得顺序。`InventoryAcquisitionHistory` 按物品编号保存最近一次入库时间序号和未查看状态。最近获得筛选现有库存，同种各堆按原下标排列并共享标记。鼠标主动指向、方向选择或确认可清除标记。`SaveGameManager` 在休息或复活时把同一份内存记录交给新背包，退出游戏后随会话释放。

`TooltipUI.SetReadingMode` 展开中央正文并使用 TextMeshPro 分页。阅读模式中正文有多页时，`StepInventoryPage` 将 C／V 或 L2／R2 转给说明，中央区域的鼠标滚轮也能翻动说明。其余情况下，翻页操作用于库存列表。页面显示方式、排序选项与焦点恢复规则按项目现有界面定义。

RefreshEquipment 调用 RefreshCharacterSummary，从所属角色 StateManager 读取 HP、MaxHP、ATK。基础攻击不含武器攻击。装备重量仍由原业务查询。界面不持有另一份真实库存。

候选格的 `InventorySlotUI.ShowDetails` 调用 `InventoryPanelUI.ShowReplacementPreview`，把当前装备名称和单件重量对比交给中央详情。`InventoryManager.GetEquipWeightWithReplacement` 只在计算总重量时用候选装备代替目标部位，并通过 `GetLoadLevel` 复用实际负重档位。离开候选格或退出候选页时恢复实际负重，确认候选后才由 `TryEquip` 提交换装。

手持候选同时调用 `InventoryEquipment.GetHandAttackComparison`。当前值来自目标手的 `WeaponData.ATK`，候选值来自 `WeaponFactory.TryReadWeaponDefinition`。中央按装备自身攻击力显示，角色基础攻击单独显示在右栏。空位或无法读取定义时显示横线，防具和护符只对比重量。

`InputManager` 监听 Input System 的 UI 动作，并在领取开关及返回请求时记录按键来源。主菜单和背包底栏读取 `UIPromptSource` 选择键鼠或 PS 手柄提示。该属性在游戏暂停时仍可更新，玩法继续使用 `CurrentSource`。

F／三角和 Y／R3 在暂停输入中分别产生 `ToggleRightSummary` 和 `ToggleCompactDisplay`。`PlayerController` 只在背包或装备面板可见时分发。右栏显示角色生命和基础攻击，或显示当前左右手装备名称，两种视图都显示负重。简易模式收起中央详情和右栏，`TooltipUI` 仍显示物品名称。换装候选临时展开完整预览，选择快捷位置时展开快捷格。显示选择保留在本次游戏运行中。按住 R3 离开界面时，`PSInput` 等待松开后再恢复该键的锁定用途。[法环键位出处](调研/艾尔登法环_UI与操作方式调研报告_20261104.md#31-按平台核对的菜单键位)

## 当前边界

装备页与背包页共用详情、角色摘要和底部快捷栏。换装使用选择部位和物品的流程，展开快捷栏后可拖拽绑定，手动顺序下可以拖拽整理。候选对比覆盖装备重量和手持装备自身攻击力，其他装备属性待规划。

## 早期手柄与布局调用关系

原背包架构 §6.32–6.37 的实现记录。当前键位、布局和验证以本页前文、UI 学习说明及阶段任务为准。

### 6.32 手柄界面基础导航

InventoryItemDragUI继承Unity原生Selectable，原鼠标拖拽与右键方法继续使用；Bind配置生成格子的颜色，OnSelect先执行基类高亮，再调用InventoryPanelUI.ScrollToInventorySlot。RefreshInventory记录原浏览位置，完成布局后调用RebuildNavigation，按固定列网格设置明确的四方向目标；场景按钮数组和画面统一按全部、消耗品、装备、关键道具、材料、其他排列，导航直接按数组顺序连接分类，分类编号加1直接取得对应按钮，无需映射数组或查找，原生Button确认沿SelectCategory刷新，空分类保留按钮焦点。

SampleScene已有InputSystemUIInputModule负责方向动作、按住方向连移和Submit，代码不重复读取方向输入或维护计时器。场景关闭Deselect On Background Click；面板停用清理库存与窗口焦点。鼠标右键或手柄确认打开操作窗口后，焦点交给锁定按钮，窗口内使用明确方向目标；取消后选回原库存格。PSInput在暂停期间采集Circle为CloseInventory，输入辅助类与PlayerController.TryCloseInventory沿原窗口取消/背包关闭入口处理。操作窗口导航见§6.33；装备与快捷区的手柄操作在后续批次接入。

### 6.33 手柄确认与操作窗口导航

InventoryItemDragUI.OnSubmit由Unity的ISubmitHandler回调，把真实库存下标交给已有OpenItemMenu。面板打开共用菜单并选中锁定按钮，关键道具禁止丢弃时修改锁定向下与itemMenuCancelButton向上的连接，跳过禁用按钮。七个窗口Button的Navigation在SampleScene中明确设置，只连接当前窗口；OnSubmit沿原生Button执行已有On Click，不新增业务事件。

OpenDropDialog调用SelectDropQuantity(false)并选中dropOneButton；数量、确认、取消四个按钮按两行两列连接。SelectDropQuantity修改ColorBlock的Normal/Highlighted Color，保留较亮金色Selected Color，区分已选数量与当前焦点。ConfirmDrop与ToggleSelectedItemLock继续调用原库存入口。圆圈键、Esc及取消沿已有CloseItemActions返回库存焦点；成功修改后沿原库存事件刷新列表，不建立额外物品追踪。

### 6.34 手柄选择部位换装与卸下菜单

EquipmentSlot预制体增加Unity原生Button，On Click登记同物体的EquipmentSlotUI.ConfirmSelection，后者把自身交给InventoryPanelUI.SubmitEquipmentSlot。确认输入仍由已有InputSystemUIInputModule和Button.OnSubmit负责，不另加装备格ISubmitHandler或原始按键采集。

OpenItemMenu给EquipmentData显示装备按钮并默认选中它，其他类型仍默认选锁定，覆盖§6.32–6.33中的第一、二批默认焦点说明。SelectEquipmentAction在库存菜单中设置_choosingEquipmentSlot并调用RebuildEquipmentNavigation，保留来源下标与物品副本；菜单隐藏，透明遮罩继续拦住鼠标，方向连接只包含兼容部位。SubmitEquipmentSlot保存来源后调用CloseItemActions恢复导航，再调用已有TryEquip，库存和模型仍由原业务流程提交。

平时RebuildEquipmentNavigation按equipmentSlots画面顺序设置上下连接、向右返回库存首格或当前分类；已有RebuildNavigation增加库存第一列及全部按钮向左进入装备区的连接。平时SubmitEquipmentSlot调用OpenEquipmentMenu，有装备时只显示卸下与取消，_equipmentMenuSlot记录来源装备格；确认卸下由SelectEquipmentAction调用已有UnequipEquipment。CloseItemActions恢复来源装备格焦点，库存刷新保留该焦点；空位置不打开卸下菜单。圆圈键、Esc和遮罩取消仍沿已有TryCancelItemActions，不新增返回状态机。手柄快捷绑定与排序待后续批次。

### 6.35 手柄快捷位置选择与解绑菜单

QuickbarHUD.prefab只为BindingEditor的主栏五格与随身包六格增加Unity原生Button，On Click登记同格QuickbarSlotUI.ConfirmSelection，后者通过所属HUD已有inventory.panelUI转交InventoryPanelUI.SubmitQuickbarSlot。普通游戏显示区不增加Button，原鼠标OnDrop和右键解绑继续沿原BindSlot执行。

OpenItemMenu给ConsumableData显示快捷操作按钮并默认选中，覆盖前三批“其他类型默认锁定”对消耗品的说明；装备菜单仍默认装备，其他类型默认锁定。SelectQuickbarAction设置_choosingQuickbarSlot并调用RebuildQuickbarNavigation，保留来源物品，隐藏菜单并保留透明鼠标遮罩；两栏直接按已有数组顺序左右连接。SubmitQuickbarSlot先保存物品定义，调用CloseItemActions恢复导航与库存来源焦点，再沿原QuickbarHUD.BindSlot绑定，不扣数量、不新增绑定事件。

平时快捷格确认由OpenQuickbarMenu查询当前绑定，_quickbarMenuSlot保存来源位置，只显示解绑和取消；确认解绑由SelectQuickbarAction关闭菜单后沿BindSlot传null。零数量绑定仍允许解绑，空绑定不打开菜单，关闭菜单后保留快捷格焦点。RebuildNavigation和RebuildEquipmentNavigation补底部快捷区入口，快捷格向上返回库存最后一格或当前分类；库存刷新保留快捷编辑区焦点，面板关闭清除独立HUD编辑区焦点。位置选择和窗口取消继续走原返回请求，手柄库存排序留后续批次。

### 6.36 手柄库存目标选择与插入移动

InventoryItemDragUI.OnSubmit由原UI输入模块回调，改为把自身交给InventoryPanelUI.SubmitInventorySlot。平时SubmitInventorySlot使用view.SourceIndex调用OpenItemMenu；库存菜单共同增加moveItemButton，装备或消耗品先显示对应类型操作，再到移动、锁定、丢弃、取消，其他类型默认选移动。本节覆盖前面各批“其他类型默认锁定”的当前设计说明。

移动按钮On Click登记SelectMoveAction。执行时设置_choosingInventorySlot，保留已有_actionSlotIndex与_actionSlot，隐藏菜单并保留透明鼠标遮罩；从显示列表找到来源画面位置，交给已有RebuildNavigation。该方法选择期间把库存通往分类、装备、快捷区的边缘连接设为null，库存内部继续按网格上下左右连接。列数按Content可用宽度、左右边距、格子宽度与间距计算，与Flexible布局一致，不再假设固定两列。

目标库存格再次确认时，SubmitInventorySlot保存来源和目标的真实下标，先调用CloseItemActions恢复普通导航，再把两个下标交给已有InventoryManager.MoveSlot。仍为同锁定分区内整格插入移动，原业务入口处理同位置与跨区，UI不重复核对来源状态；成功事件刷新列表并保留目标显示位置。圆圈、Esc或背景取消沿原CloseItemActions清掉选择状态、恢复导航并选回来源，不调用MoveSlot。

OpenEquipmentMenu与OpenQuickbarMenu隐藏移动按钮，卸下、解绑、换装、绑定和鼠标拖拽入口保持原样。手柄五批功能均已接入，Unity实际操作与整体验证见[UI 阶段任务 §66](开发/UI系统_阶段开发任务.md#66-手柄适配第五批库存排序)。

### 6.37 库存自动列数

SampleScene的Content使用原生GridLayoutGroup Flexible布局，保留200×180格子、10间距及左右各10边距。InventoryPanelUI.GetInventoryColumns复用Unity布局公式计算每行容量，RebuildNavigation用该列数连接库存方向目标，并记录_navigationColumns。Unity每帧调用LateUpdate；容量改变时完成布局，再调用RebuildNavigation保留当前焦点，库存格沿已有ScrollToInventorySlot保持可见。操作窗口的按钮焦点同样保留，不重新生成库存格或改变库存数据。

ScrollRect的Vertical Scrollbar Visibility使用Auto Hide，Viewport的Size Delta X固定为-17，避免Auto Hide And Expand Viewport在滚动条出现时缩窄库存、减少列数。Scroll View向右扩宽17，Size Delta X为17、Anchored Position X为8.5，左边界不动，补回滚动条预留的宽度，让当前窗口原本可容纳的7列保持不变；窗口改变大小后仍自动计算列数。
