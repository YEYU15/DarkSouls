# 背包系统实现 PLAN

> 上游：[`背包系统_PRD.md`](背包系统_PRD.md)（2026-10-01第2批用户确认已写回）——唯一需求基准；历史变更记录中的旧键位/范围不覆盖最新确认。
> 2026-10-02最新确认：取消归零清绑定；两栏库存归零保留ItemData绑定/图标、显示0，拒绝使用，再次获得后恢复可用。背包归零删格不变，S1不再承担绑定清理任务。
> 本文只做实现规划，不含实现代码。所有对现有代码的引用均来自对 `Assets/Scripts/`、`Assets/StabPlayable/` 的逐字阅读，标注【文件:行号】。
> 硬约束（最新用户确认）：全暂停（timeScale=0 + PI.inputEnabled=false）；背包无限；全部实际装备计重、30/70/100含端点；主5+随身6；交互E / Triangle(Y)，□/Square(X)使用道具；△+R1切换右手武器单/双手持握；左右手槽均可装武器/盾牌，不单设盾槽；处决>开箱>拉杆>拾取，不新增拾取字段；暂停期InventoryToggleRequest/twoHand继续复制、11快捷字段清零；相机Update+unscaled；装备拖拽、Equip/Swap不因满拒绝、死亡不清理；超重禁跑/禁滚/慢走。本期不做体力、坐骑、敌人掉落；Circle跳跃迁移留后续，地图/完整战技不由示例键位表自动纳入。
> 本次为审查后文档修订，不是实现完成声明。§7 标明的范围/交互决策尚未确认，相关 AC 不得用占位结果标绿；现有代码与计划新增接口在下文分别标注。
> S2a历史实现（2026-10-02，当前已被S2b-1调整）：13字段、键盘Down采集、Tab/Esc来源属性、正常转发/源检测已实现；独立编译与离线验证通过，编辑器实测/学习待完成。代理禁用时本批请求清零防残留；暂停豁免、跨源快照、action沿留S2c，PS采集留S2b；实际Open/Use/双手持尚未接入。
> 命名同步（2026-10-02）：用户将开合类聚合请求字段命名为InventoryToggleRequest；InventoryToggleRequested与InventoryCloseRequested来源属性不变。聚合字段仍包含Tab/Esc请求，消费方须区分来源，不能把Esc当成开包键；本轮仅同步文档，先前编译/回归记录不表示已重跑改名后的代码。

---

## 0. 现状事实核查（plan 的地基）

实现前必须承认的 5 个代码事实（均已逐字核实）：

| # | 事实 | 出处 | 对 plan 的影响 |
| --- | --- | --- | --- |
| F1 | `DoAction()` 只取 `overlapEvents[0]`，按**进入顺序**而非优先级分发；无 `Pickup` 分支 | 【ActorManager.cs:44-105】，取首元素在【ActorManager.cs:48】 | 必须重构为优先级扫描（§2.6） |
| F2 | 当前项目脚本未提供体力系统（StateManager数值字段为HP/ATK，已搜索脚本） | 【StateManager.cs:7-9】 | 用户已确认本期不做体力；WT-03只验重翻滚，不加恢复倍率或耐力前置（A3） |
| F3 | 当前PSInput用Triangle的短按松开产生action，不是Cross | `PSInput.ReadInventoryRequests`（S2b-2） | 长按进入随身包不交互；Cross仍短按滚/长按跑，Circle跳跃迁移后续。新增△+R1组合仍需与action/RB仲裁（A1/A13） |
| F4 | `WeaponData` 是运行时 `AddComponent` 的 MonoBehaviour，只有 `ATK`，无 `weight` | 【WeaponData.cs:5】，挂载见【WeaponFactory.cs:18,46】 | 重量放新体系 `EquipmentData` SO，不动 `WeaponData`（§2.9） |
| F5 | 输入链固有 1 帧延迟：源输入 `Update` 写字段 → `InputManager.LateUpdate` 复制 → **下一帧** `ActorController.Update` 才读到 | 【InputManager.cs:44-61】+【ActorController.cs:98-101】 | PRD §4.2.1 已承认该延迟，plan 按此设计时序（§3.4） |

另一个关键机制事实：`KeyboardInput.inputEnabled` 与 `InputManager.inputEnabled` 是**两个独立实例字段**（`PI` 指向 InputManager）。背包暂停只设 `PI.inputEnabled=false`，源设备脚本仍在 `Update` 里持续产生边沿信号——这正是"暂停期仍能检测到 Tab"的通路基础（§3.4）。

实现还须遵守以下既有边界：`StateManager.IsFall` 未同步，不可用于守卫；`FSMClearSignals` 只清 Animator Trigger，不清 PI 或快捷请求；Timeline 的 `LockUnLockActorController` 只设置 Animator `Lock`，实际关闭输入发生在 FSM 回调。默认运行场景 `SampleScene` 的玩家 `KeyboardInput` 当前禁用（场景 L2822），S2 必须检查并启用两套输入采集组件、核对 InputManager 引用。只改源脚本不会使禁用组件开始运行。

---

## 1. 新脚本清单

全部放 `Assets/Scripts/Inventory/`（新建目录，沿用项目"模块子目录"约定，全局命名空间）。UI 脚本只定义逻辑接口，不涉及美术资源（占位一律纯色 Image）。

### 1.1 数据层（Data/）

当前目录分组（2026-10-02按用户要求整理）：`Data/Items/`放ItemData、ItemCategory、ConsumableData、EstusFlaskData、KeyItemData、MaterialData、OtherData；`Data/Equipment/`放EquipmentData、EquipSlotType、HandEquipmentType；`Data/Slots/`放InventorySlot；`Data/QuickUse/`放QuickUseRequest、QuickUseBarType。下表沿用脚本名，实际路径以此分组为准；仅整理文件，不改类型、行为、全局命名空间或资产GUID，不新增asmdef。

| 脚本 | 职责 | public API | 挂载点 | 被谁引用 |
| --- | --- | --- | --- | --- |
| `ItemData.cs` | SO 基类：`itemId/itemName/description`、`icon(Sprite)`、`itemType(ItemCategory 枚举)`、`maxStack`、`IsStackable`；不提供基类资产创建入口，资产必须为具体子类；itemType 仅用于 UI 分类 | 无方法（纯数据） | 不直接创建资产 | 全部下游 |
| `ConsumableData.cs` | 继承 ItemData；声明 `Use(ActorManager user)` 多态契约；`maxStack` 默认 99；空实现不能作为已完成的可用消耗品 | `Use(ActorManager)` | 具体消耗品资产 | InventoryManager |
| `EstusFlaskData.cs` | 消耗品子类；Use 调 StateManager.ChangeHP，满血仍执行一次使用并扣数量；治疗量作为资产参数，不在本次修订替用户决定数值 | `Use(ActorManager)` | 原素瓶资产 | InventoryManager、S7 验收 |
| `EquipmentData.cs` | 继承ItemData；可装备槽集合（武器/盾牌均含WeaponL与WeaponR，防具/护符仅对应部位）、手持类型（武器/盾牌）、weight、weaponName（手部装备场景资源名）；maxStack=1。不能用单个equipSlotType把盾固定在左手 | 槽兼容查询，其余纯数据 | 资产 | InventoryManager、WeaponManager |
| `KeyItemData.cs` / `MaterialData.cs` / `OtherData.cs` | 占位子类（KeyItem `maxStack=1`） | 无 | 资产 | 数据层 |
| `InventorySlot.cs` | 运行时格子：`ItemData item`、`int count`、`bool locked`、取得顺序标识；`IsEmpty/RemainingSpace/Matches(ItemData)`；可序列化纯类；锁定置顶与非锁定新取得在前的规则见内部结构 | 见左 | 非组件（纯类） | InventoryManager |
| `EquipSlotType.cs` | WeaponL / WeaponR / Head / Body / Hands / Legs / Talisman；默认护符1槽时共7槽。WeaponL/R是手槽，不是限定武器类型；各接受武器或盾牌。盾按所在手槽计重一次，双手持时原左手装备仍计重 | — | — | EquipmentData、InventoryManager |
| `QuickUseRequest.cs` | 内部快捷请求标识：栏类型（主栏/随身包）+ 槽下标；不是新增 PI 输入字段，也不是物品副本；用于采集快照与动作缓冲 | 栏类型、槽下标 | 纯数据 | InputManager、ActorController |

### 1.2 逻辑层（Manager/）

| 脚本 | 职责 | public API | 挂载点 | 被谁引用 |
| --- | --- | --- | --- | --- |
| `InventoryManager.cs` | 背包+装备栏+快捷栏数据逻辑；继承 `ActorManagerInterface`（Bind 约束见【ActorManager.cs:107-116】） | 开合：`ToggleOpen() / IsOpen / Open() / Close()`；物品：`AddItem(ItemData,int):int / RemoveItem(ItemData,int):int / UseItem(int)`；快捷：`UseQuickbarSlot(int) / UsePouchSlot(int) / BindQuickbar(int,ItemData) / BindPouch(int,ItemData)`；装备：`TryEquip(int sourceSlotIndex,EquipSlotType):bool / TrySwap(EquipSlotType,int sourceSlotIndex):bool / TryUnequip(EquipSlotType):bool / ToggleTwoHand()`；整理：`TryDrop(int,int):bool / MoveSlot(int,int):bool / ToggleLockSlot(int):bool`；初始装备登记仅由初始化流程调用，不开放给玩法/UI绕过守卫。事件：`OnInventoryChanged / OnSlotChanged(int) / OnEquipmentChanged / OnQuickbarChanged(栏类型,槽下标) / OnInventoryOpened / OnInventoryClosed`；负重：`EquipWeight / EquipLoadMax / LoadRatio / CurrentTier`，实际档位行为见S8；本期不做体力（A3） | `PlayerModel`，与 WeaponManager 同节点（§7 A4） | ActorManager、ActorController、UI |

内部结构要点（职责边界，防止胖类失控）：

S1c/S1d-1/S1d-2当前落地（2026-10-02）：上表是全期规划API，不表示已经全部实现。现有InventoryManager包含AddItem、RemoveItem、MoveSlot、ToggleLockSlot、SlotCount、GetSlotSnapshot（格子查询副本）、GetItemCount（long总量）及OnSlotChanged/OnInventoryChanged；运行时列表由管理器私有持有。调试器开放添加/扣除/移动/锁定/打印及三批隔离检查。四种修改共用保护，全部提交后才通知；增删通知存活数量变化格，手动重排通知影响区间的最终下标，整体每次实际修改一次。正式ActorManager绑定、开合、装备和快捷逻辑仍留既定阶段；归零清绑定已按用户要求取消。新增锁定/移动的代码及离线验证已完成，Unity编辑器内补验及学习确认仍待完成。

S1d-1用户批准的扣除契约：RemoveItem(ItemData,int):int从当前下标0起逐格扣同编号物品；不足时扣实际量并返回，未来需要足量成功的业务调用方先检查；归零格倒序删除，存活变化格最终下标为原下标减前方删除数。锁定仅整理语义，不阻止正常消耗；不改剩余格相对顺序、取得序号或SO，不重置最后取得序号。该入口不是按源格身份执行丢弃/装备事务，后续仍需满足相应指定格和事务约束。S1d-1只新增扣除/删格，其中整理已于S1d-2实现；归零清绑定已取消，S1仍需编辑器补验/学习确认，不能因取消任务就标完成。

- **背包**：`List<InventorySlot>` 动态增长，无限容量；先堆叠后开新格。新格按取得顺序插入非锁定区前部，锁定格始终在前；堆叠不视为重新取得一格。2026-10-02用户批准S1d-2：`MoveSlot(int,int):bool`为同分区插入移动，`ToggleLockSlot(int):bool`仅接受KeyItemData格；锁定放锁定区末尾、解锁放普通区最前，其余格不自动排序，锁定不禁消耗。两者返回“是否实际修改成功”，不是新locked值；越界、移动同下标/跨区或重入返回false无事件。实际移动/切换后受影响区间按最终下标逐格通知、整体一次，四种修改共用_isMutating。正式拖拽/右键留S10，UI刷新后不得使用旧下标。背包格删除不清快捷绑定；S1编辑器补验/学习确认仍待完成。
- **装备栏**：左右手槽独立，每手可装一件武器或盾牌；不另建盾槽。加防具4槽/默认护符1槽为7槽（护符数量仍按Q-23确认）。负重遍历所有实际装备记录，包含双手持时临时停用的左手装备，每件只计一次，背包不计重。
- **快捷栏**：`ItemData[5] _quickbar` + `ItemData[6] _pouch`（存 ItemData 引用，非格子引用）；数量按itemId实时查背包。库存归零保留所有同物品绑定/图标、显示0，使用入口先检查数量并拒绝无库存请求，不调用Use/扣减；再次获得后原绑定恢复可用。不保存归零背包格，不把数量变化当绑定变化；这些绑定/HUD行为在S7实现，不新增S1绑定存储。
- **互放规则**（PRD §3.4 铁律，UI 编辑时硬约束，不写进 ItemData）：主快键栏只接受 `ConsumableData`；随身包接受 Consumable/KeyItem/Other、拒绝 EquipmentData（Q-06 默认）。
- **拾取/装备/使用扣减**全部收敛到 `AddItem/RemoveItem` 一条路径，事件在批量操作末尾只发一次。
- **事件标识**：`OnSlotChanged(int)` 的 int 仅是背包格下标；快捷绑定变化使用 `OnQuickbarChanged(栏类型,槽下标)`，两栏均为从 0 开始的下标。物品数量变化由 OnInventoryChanged 驱动 HUD 重新查询，不把背包下标当快捷下标。
- **装备事务**：记录源格身份、旧装备及场景状态；类型/物品存量/武器资源有效性先校验。仅成功后通知 UI；失败恢复原数据与场景状态，不丢物品、不发成功事件。Equip/Swap/Unequip 都不做容量满拒绝或预留满包提示。

### 1.3 UI 逻辑层（UI/，只定义接口契约）

| 脚本 | 职责 | 关键接口 | 挂载点 |
| --- | --- | --- | --- |
| `InventoryPanelUI.cs` | S4a面板开合，S4b只读背包列表/滚动/已有数据事件刷新，S6追加装备拖拽，S7追加快捷编辑，S10补分类/整理/Tooltip；背包与装备同屏，物品5类分页、主快捷栏/随身包编辑入口、系统空 Tab 按 PRD 定义；处理背包排序/装备拖拽、消耗品使用、关键道具锁定置顶、丢弃确认；关包隐藏 tooltip。OnInventoryChanged 只刷新背包及数量，OnEquipmentChanged 刷新非武器槽/负重/双持状态；武器显示只由 OnWeaponChanged 刷新 | `SetVisible(bool) / RefreshInventory() / RefreshEquipmentSummary()`；拖拽保留源格下标：`OnSlotDraggedToSlot(int,int) / OnItemDroppedToEquip(int,EquipSlotType)`；快捷编辑：`OnItemBound(栏类型,目标槽下标,源格下标)` | Canvas/InventoryPanel |
| `InventorySlotUI.cs` | S4b仅Render与格子身份，S6追加拖拽/放置，S10补悬浮/整理/右键管理；单格视图+交互：`Render(ItemData,int)`；实现 `IPointerClick/Enter/Exit`（右键菜单、tooltip）、`IBeginDrag/IDrag/IEndDrag/IDrop`（拖拽源与目标）；`slotIndex` 由面板生成时赋值 | `Render`、`slotIndex`、事件回调 | 格子 Prefab 根 |
| `EquipmentSlotUI.cs` | 装备槽视图+放置目标；拖拽携带源格下标和物品标识，由面板仲裁；不匹配拒绝并提示类型；卸下/双持菜单 | `slotId`、`OnItemDropped(int sourceSlotIndex,ItemData)` | 装备槽占位对象 |
| `TooltipUI.cs` | 悬浮提示：`Show(ItemData, screenPos)/Hide()/FollowMouse(pos)`；用 `RectTransformUtility.ScreenPointToLocalPointInRectangle` 转坐标；**自身与子节点全部 `raycastTarget=false`**（防挡鼠标） | 见左 | Canvas 末尾（最上层） |
| `QuickbarHUD.cs` | 常驻主5格+随身6格；订阅 OnQuickbarChanged 刷新指定绑定，OnInventoryChanged 刷新数量；数量>1显示角标，已绑定且库存为0时保留图标并显示0，数量为1可隐藏角标；无库存不清绑定，重新获得后自动刷新 | `RefreshSlot(栏类型,int)` | Canvas/QuickbarHUD |
| `InventoryDebugger.cs` | 调试面板（参考【GameManager.cs:41-64】）：S1只给物品/清空/打印和数据断言；S4才接通开包；S6才接通换装，全部走同一数据入口 | 数据回归执行入口 | GameManager 物体 |

---

## 2. 现有脚本改动点

> 每条：【文件:行号】+ 现状 + 改后。行号以当前 worktree 为准。

> 2026-10-03最新实现：用户批准S2b-2，短按E/△松开产生action；默认按住0.3秒进入PouchMode，↑1/↓2/←3/→4发随身包请求，松开退出不补交互。沿用S2b-1普通方向/F/□，不接实际消费。独立编译、522514项离线断言、Unity编辑器编译及3068项原生计时/契约检查通过；物理输入Play实测和学习待确认，见阶段任务§19。Start/△+R1留S2b-3；跨源快照/暂停豁免留S2c。

### 2.1 `UserInputInterface.cs` —— 当前请求契约

- 当前13个单帧bool请求（开合1、切换4、当前格使用1、随身包6、双手持1）及新增持续状态PouchMode；它不是第14个请求，也不是背包打开状态。InventoryToggleRequested/InventoryCloseRequested来源属性保留；输入层不存主栏选中格，快照仍未实现。

### 2.2 `KeyboardInput.cs` —— 写入新字段（边沿）

- Update末尾ReadInventoryRequests采集Tab/Esc来源、普通←/→/↑/↓、F和R的Down；独立buttonClassAction读取KeyC（默认E），用Time.unscaledDeltaTime计时。短按松开且未参与方向组合时action为true一帧；默认0.3秒进入PouchMode，模式下方向Down映射pouchUse1–4（上1下2左3右4），5/6保持false。按住E始终屏蔽普通方向；早按/预先按住方向不在模式进入时补使用，早期方向组合也不补交互。Tab/Esc来源、R守卫边界不变，不引用InventoryManager/UI。
- 后续消费约束：Esc用于确认窗取消时先由弹窗消费，不得取消弹窗后又关闭背包；Esc不用作关闭状态下开包键。弹窗取消与关闭必须消费同一份一次性请求，不能在两个Update时序重复响应。S2a仅保留来源，尚无开合/弹窗消费方，不把该仲裁说成已实现。
- 方向/F/Tab/Esc/R用GetKeyDown；交互用ButtonClass.OnReleased结合IsDelaying和组合标记，PouchMode由IsPressing且不在延迟区间计算，不能把OnLongPress单帧脉冲当持续模式。

- S2b-2同时为ButtonClass.Tick(bool,float)/TimerClass.Tick(float)增加显式时间步长；旧Tick(bool)/Tick()仍用Time.deltaTime，旧跑跳滚/锁定不迁移。两源OnDisable清action/模式/随身包请求并设置忽略标记，恢复后先等修饰键松开再接受新一轮，防幽灵交互。鼠标滚轮/跑跳滚未改。

### 2.3 `PSInput.cs` —— 手柄写入 + 修饰键组合

- 当前Triangle由独立buttonClassAction按真实时间Tick，短按松开交互及长按PouchMode规则同键盘；D-pad轴±0.5及previousDPad…计算4方向按下沿，模式方向上1下2左3右4，5/6无直用键；按住Triangle屏蔽普通方向但始终更新前值。Square Down仍独立输出QuickbarUseRequest。横轴负左/正右、纵轴正上/负下需物理设备核对；Cross跑/跳/滚未改。Start与Triangle+R1仍为下列S2b-3规划，不是本批能力。
- 新增Start开合Down边沿；Square使用当前主栏选中格，普通↓仅切换主栏。普通←/→输出手部切换意图，普通↑为法术切换目标（本期不实现法术系统）。长按Triangle进入随身包模式后方向键直用前4格，并屏蔽普通切换；另外2格无方向直用键。方向输入复用PSDPadHorizontal/PSDPadVertical轴并做边沿，核对正负方向、回中和斜向，不假定已有独立方向按钮。
- 新增Triangle+R1组合Down → twoHand，背包内外共用；组合长按不重复。组合成立该帧只输出双手持请求，不额外产生action或RB轻击；动作入口消费前也必须检查，不能仅依赖稍后LateUpdate清零。
- 跟踪真实Triangle原始按下状态，不能把组合屏蔽后恢复action误认为新按下沿；长按期间、释放一键、切换输入源均须回归。
- 同帧组合优先可确定；Triangle先按已交互/R1先按已攻击的跨帧情况不能靠本帧抑制撤回。是否延迟交互/攻击、组合等待窗口和未成功组合时单键响应规则待A13，不擅自引入输入延迟。
- 不在本期迁移跳跃到Circle，不交换Cross/Circle；示例肩键战斗布局和盾牌换手动作不是已完成能力。Start关包输入不依赖scaled时间。

### 2.4 `InputManager.cs` —— 复制与内部快捷采集快照

- **S2a当前清理**【InputManager.cs:44-61,93-110】：LateUpdate开始ClearInventoryRequests，重置上一帧13请求和来源，正常分支再复制本帧值，防止禁用/空源残留；当前禁用分支只ClearOutput/CopyCameraInput后返回，13请求为false。此为分批中间态，没有实现暂停关闭。
- **改动 A｜S2c ClearOutput扩展**【InputManager.cs:64-90】：计划在ClearOutput额外清11快捷输出，但不清本帧开合/双手持豁免；每帧清旧请求仍须保留，随后复制新边沿，不能一直留下旧true。关闭输入不意味着立即清空当前帧已有值，S4同帧仲裁另见§2.5。
- **改动 B｜S2c暂停豁免复制**【InputManager.cs:52-57】：计划返回前新增CopyPauseExemptInput，合并两套已启用源的InventoryToggleRequest/twoHand边沿及开合来源；同帧两设备开合只计一次，手柄开包后Tab/Esc也能关闭。相机仍按当前源CopyCameraInput【InputManager.cs:204-216】，不把代理CameraInputEnabled当视角开关；原始源须保持可采集。这些尚未实现。
- **改动 C｜S2a正常复制已实现**【InputManager.cs:219-285】：CopyActiveInput复制既有字段及13个新字段/两个来源属性；当前源为空或未激活则清旧动作/视角，不读取旧值，不自动改引用。
- **源检测/正常转发当前契约**：HasInventoryRequest包含13请求与PouchMode，长按模式也算设备活动；ClearInventoryRequests清13请求/来源/模式，CopyActiveInput复制它们。旧源切换冷却/双源同时活动规则未变，非当前源请求仍可能丢失；Start留S2b-3。
- DetectSource【InputManager.cs:125-152】仍只在正常分支调用，Time.time【InputManager.cs:127】在暂停时冻结；冷却期和两源同时活跃规则未变，当前其它设备的一帧快捷请求可能不被转发。S2c用豁免合并解决跨设备关闭，用快捷快照补请求保障，不依赖源切换，不宣称暂停跨设备转镜头已自动支持。
- **改动 D｜计划新增内部快照**：LateUpdate 在 ClearOutput 之前采集两套已启用源的11个快捷 Down 边沿，生成带栏类型/槽下标/采集帧号的一次性快照；同帧同一栏/槽来自两设备的请求去重，供下一帧 ActorController 读取。快照不依赖DetectSource切换成功，避免冷却期或动作锁时丢新设备按键；正常PI字段仍按当前源复制，禁用时11字段仍清零。快照每帧替换、每个采集请求只可读取一次，不自动调用InventoryManager，不依赖背包模块组件；S2依赖S1的数据类型，但可在S7前单独验证采集。暂停、死亡、CG等期间的快照由消费方丢弃，不能留到解锁后使用。
- **交互请求元信息（S2c规划）**：按已仲裁的短按松开action记录单次请求及帧号，不按原始E/Triangle的GetKeyDown触发拾取；按下只开始短长按判断，等待长按时不能先交互。S5 Pickup复用该有效请求，不新增PI.pickup；其它action事件也接受有效短按请求。锁定/暂停/源切换时的快照丢弃及跨源单次消费机制尚未实现，不能把ButtonClass本源边沿当完整跨源保证。

### 2.5 `ActorController.cs` —— 消费 InventoryToggleRequest / twoHand / 快捷栏

- 【ActorController.cs:93-102】现状：玩家分支只有 `UpdateLockOn → UpdateCombatActions → if (PI.action) OnAction.Invoke()`。
- 改后（玩家分支内，开合判定放在 UpdateLockOn / UpdateCombatActions / OnAction **之前**）：
  1. **先处理开合**：已开包时允许关闭；关闭成功的本帧停止玩家动作处理、丢弃快捷快照/缓冲，不消费暂停期间残留输入。关闭后下一次正常复制才恢复完整输入。关闭路径不能被 inputEnabled=false 挡住。
  2. **开启守卫**：要求未死亡、输入允许、无播放中的 Timeline、无 Animator Lock/处决状态、未处于跳跃/翻滚/后跳/下落或 movement lock、无外部暂停（timeScale=0且不是本背包），并拒绝本帧已请求的 jump/roll。已有输入关闭回调见【ActorController.cs:309,317,370,397,411,418,430】与【ActorManager.cs:202】，只是部分证据，不足以证明过渡帧或CG全覆盖。下落使用实际 Animator/FSM 状态，不使用未接通 IsFall。成功开包后本帧停止战斗/action/快捷处理，立即丢弃快捷快照和动作缓冲，不依赖稍后的 LateUpdate 清零。
  3. **已开包分支**：只允许有效 UI 操作、关闭与背包内双持；S6才接通 ToggleTwoHand。现有【ActorManager.cs:221-231】只切 AnimatorOverrideController，左手占用/恢复规则另见 §3.2。不得继续执行普通战斗和 action。
  - **双手持消费（S6，背包内外）**：在普通战斗/action分发前消费有效twoHand组合；通过对应状态守卫后调用ToggleTwoHand，组合帧不交互/轻击/使用道具，不允许因切换失败落回交互或攻击。死亡、CG/Timeline、攻击/翻滚/跳跃等锁定状态拒绝并丢弃，不缓冲到解锁后切换。开关包同帧仍优先开合。该规则是新增实现任务，不是现有GUI能力。
  4. **正常态快捷仲裁（S7）**：从 §2.4-D 的一次性快照读取请求，不重复消费正常复制出的同一个边沿。本帧已请求攻击/跳跃/翻滚，或正在攻击/翻滚时，保留带栏类型和槽下标的动作缓冲；动作未结束前不消费。随后回到可处理的 Ground 且无新动作请求、无背包/CG/死亡锁时，下一可处理帧消费一次。其它禁止使用的状态丢弃请求；开包/死亡/CG开始清空缓冲，解除时不补吃药。这样才能覆盖“动作中按键”和“同帧按键”两个场景。
- S4 新增 ActorController 对 ActorManager 的缓存访问并核对初始化顺序；当前没有该字段。ActorManager 中 inventoryManager 的字段与 Bind 也必须在 S4 接通（§2.6-A/B），不能等到 S5。

### 2.6 `ActorManager.cs` —— 绑定 InventoryManager + DoAction 优先级重构

- **改动 A｜新增字段（S4）**【ActorManager.cs:12】附近新增 inventoryManager 引用。
- **改动 B｜Awake 绑定（S4）**【ActorManager.cs:30】的 WeaponManager 绑定之后，按现有 Bind 流程绑定 InventoryManager 到 model 并设置反向引用（§7 A4）。InventoryManager 不在自身 Awake 中假设该反向引用已经设置。
- **改动 C｜DoAction 优先级分流（F1 的修复）**【ActorManager.cs:44-105】现状：只看 `overlapEvents[0]`【ActorManager.cs:48】，进入顺序决定行为。改后：
  1. 保留未播放 Timeline 与事件 Active 闸门【ActorManager.cs:49】；背包打开时拒绝 action 分发。扫描前排除 null、已失活、Active=false 的残留事件；StabFront 需要有效 actorManager，OpenBox/LeverUp 需要有效 interactiveObjectController，角色型宝箱/拉杆不作为已支持能力，无效目标跳过。
  2. 按 `StabFront > OpenBox > LeverUp > Pickup` 扫描；前三类取同类首个有效事件，选中后保持原分支朝向/位置校验与失败行为，不因90°校验失败改成拾取。Pickup 取同类最近有效事件，同距离维持列表顺序。
  3. 在现有 LeverUp 分支【ActorManager.cs:79-102】之后新增 Pickup：仅背包关闭、item有效、count>0且有已仲裁的短按松开action单次请求时调用AddItem，不按原始E/Triangle按下即拾取，不新增PI.pickup。暂停/锁定/切源时丢弃或单次消费规则由S2c/S4实现，不恢复旧请求。入包成功后Active=false、从overlapEvents移除，再让光点失活；不依赖OnTriggerExit防重复，不做拾取朝向/对齐；AddItem未成功不关闭事件。
  4. 前三分支的有效目标行为保持：StabFront 不校验朝向，OpenBox/LeverUp 校验90°并按既有方式对齐；继续保持开箱/拉杆成功后 Active=false。复用现有 Timeline 名称和重载，不增加角色型交互能力（AC-INT-02/03回归）。
  - 分发入口仍是 `actorController.OnAction` 订阅【ActorManager.cs:41】——不加新订阅（PRD §6.1）。

### 2.7 `EventCasterManager.cs` —— 拾取光点字段（Q-18 默认）

- 【EventCasterManager.cs:11】现状：offset 字段。计划新增 pickupItem（ItemData）与 pickupCount（默认1）；EventName为Pickup。复用 Active【EventCasterManager.cs:10】，但失活 GameObject 不等于 Active=false，成功拾取须执行 §2.6 的显式关闭及列表清理。

### 2.8 `CameraController.cs` —— 视角段迁移（硬约束）

- 【CameraController.cs:59-119】现状：**整个** `FixedUpdate` 含三段——自由视角旋转（L64-84，`Time.fixedDeltaTime` 在 L70/L73）、锁定转向（L85-108，`Time.fixedDeltaTime` 在 L102）、主相机位置与 LookAt（L110-118）。
- 改后：整块迁入 `Update()`（合并进现有【CameraController.cs:121-178】之前，或改为 Update 内先视角后 UI），三处 `Time.fixedDeltaTime` 全部替换为 `Time.unscaledDeltaTime`。效果：
  - `timeScale=0` 时 Update 照常运行 + unscaled delta 照常计时 → 背包内可自由转视角（AC-PA-03）、锁定时视角持续跟随目标（AC-INT-07/08，锁定转向段同样迁移后暂停期仍工作）。
  - `LockDot` UI 跟随、超距/死亡取消锁定、滚轮/右摇杆切换已在 `Update`【CameraController.cs:121-178】，不动。
- 层级保持不变：组件挂在 CameraHandle 的子节点 CameraPosition；两级 parent 分别取 CameraHandle / PlayerHandle，主相机位置复制的是 CameraPosition，LookAt目标是CameraHandle，不是把主相机挂载到玩家根节点。
- 暂停期unscaled视角用于玩家；若敌人共用CameraController，必须保持敌人根节点/模型的旋转冻结，不能迁移后让敌人锁定转向在timeScale=0继续执行。S3/S4同时验证玩家仍可转镜头与敌人不继续转身。
- 回归风险：从物理帧迁到渲染帧会改变采样与角色转向顺序；PlayerHandle 同时有 Rigidbody，不能以“直接改Transform”排除物理兼容风险。S3验证不同帧率下鼠标/摇杆、锁定/非锁定/切换、行走/跳跃/翻滚、碰撞及开箱/拉杆时的视角与模型转向；既有 Update 的取消锁定早退不得意外跳过必要的相机位移/LookAt。

### 2.9 `WeaponManager.cs` —— 换武器 API、空手兼容与事件

- **改动 A｜新增事件**【WeaponManager.cs:7-13】字段区之后新增 OnWeaponChanged，事件载荷为 side、旧 WeaponData、新 WeaponData，与 PRD §6.3 保持一致；三者是参数语义，不把参数名写入 Action 泛型类型参数。
- **改动 B｜计划新增API**（放在 UnloadWeapon【WeaponManager.cs:39-59】之后）：
  - `EquipWeapon(EquipmentData item,string side)`：先验证侧别、工厂与资源，保留旧数据用于失败恢复；关闭旧碰撞、卸下并创建新武器，更新 Collider【WeaponManager.cs:27-37】，安全关闭新碰撞后才完成换装并通知。调用者使用 §1.2 装备事务，不可先销毁旧装备再发现新资源无效。
  - `UnequipWeapon(string side)`：关闭有效旧 Collider、卸下并保持空手引用合法，成功后广播新 WeaponData 为 null。
  - **空手连带改动**：现有 WeaponEnable/WeaponDisable 无空值保护，WeaponDisable【WeaponManager.cs:94-98】会直接访问左右 Collider。S6必须处理任一手为空时的动画事件、受击、死亡、处决与 OnAttackExit 调用，并在 ActorController 战斗入口拒绝缺少对应武器的攻击；左右手武器/盾牌类型与场景表现均同步，不能只支持左盾右剑；左手武器防御/攻击键、右手盾动作按A12待确认，不自动添加战技，不能只清数据。
  - **单向武器事件流**：InventoryManager 事务调用换武器 API；仅在数据和场景一致、操作成功后，WeaponManager 广播 → 武器槽 UI 刷新。背包变化仍通知背包/HUD，装备变化仍通知防具、负重和双持摘要，但这些订阅者不能再刷新武器显示。失败不广播成功状态。
- 重量读取EquipmentData.weight；ATK继续现有WeaponData/工厂/JSON【WeaponFactory.cs:24-51】，PRD已技术对齐，无需为重量新增WeaponData字段。
- **双手槽兼容任务（S6）**：手部装备按side实例化，不以“盾=左”决定槽位；核对左右挂点、武器/盾资产姿态、工厂资源与JSON有效性，缺数据时显式失败并回滚。当前工厂支持L/R参数不证明盾换手后的动作已可用；按A12分别记录装备数据成功与战斗待确认，不能虚报整阶段完成。

### 2.10 `GameManager.cs` —— 暴露工厂 + 初始装备改造

- **改动 A｜工厂转发接口**【GameManager.cs:8】是私有 weaponFactory 声明；初始化方法在【GameManager.cs:66-74】。计划新增 CreateWeapon，参数为武器资源名、侧别、WeaponManager，返回 Collider，转发给现有工厂；保持单例访问【GameManager.cs:6】，不在 PLAN 写方法体。
- **改动 B｜初始装备登记**【GameManager.cs:33】现状：Start 直接装 Sword。S6改为启动初始化专用登记流程：GameManager持有序列化初始装备资产引用，在工厂、ActorManager/InventoryManager绑定完成后登记并同步场景；只允许初始化调用，不调用“背包关闭时必须拒绝”的UI TryEquip，不临时开包规避守卫。Sword资产含资源名、槽位、weight；场景已存在的左手盾也需对应 EquipmentData 登记并计重，登记已有对象不能重复生成一份。初始资产/场景引用明确列入S6配置，默认装备种类不擅自增减。
- **改动 C｜调试入口统一**【GameManager.cs:41-64】现状：按钮直接卸下/创建/销毁武器。S6必须移除这些绕过背包数据的调用；保留按钮功能时转接 InventoryDebugger 的数据事务，并遵守装备仅开包有效，不能直接调用工厂导致场景与数据不同步。调试物品也必须使用有效资产引用，按钮未接通前不保留可破坏状态的旧入口。

### 2.11 `StabPlayableClip.cs` / `StabPlayableBehaviour.cs` —— 宝箱入包（Q-19 默认）

- **现状边界**：Clip在【StabPlayableClip.cs:20】持有第二个ExposedReference，CreatePlayable【StabPlayableClip.cs:30-44】将解析结果写入运行时clone。Behaviour【StabPlayableBehaviour.cs:30-35】对角色/交互物体分别设Animator Lock；【StabPlayableBehaviour.cs:37-41】负责解锁，不是宝箱专属。拉杆同样绑定交互物体（【DirectorManager.cs:335-350】）。OpenBox的Box Script玩家引用为null（【DirectorManager.cs:285-286】），不能在该Behaviour通过actorManager给玩家入包。
- **计划新增Clip契约**：rewardItem（ExposedReference<ItemData>）、rewardCount（默认1）、奖励事件名/奖励末尾标识；CreatePlayable解析并写入clone，同时取得本次播放的完成判定上下文。字段未解析成功时不发奖。模板普通字段与运行时clone区分，不能只修改template却漏给clone。
- **奖励执行点**：指定OpenBox的 Player Script 最末奖励Clip（现有资产玩家轨道2秒、Box Script轨道1.64秒，不把Box Script退出当整个开箱结束）。只在该OpenBox奖励末尾、自然播放完成、玩家InventoryManager有效、item有效且count>0时执行一次AddItem；解锁逻辑保持原样。运行时记录已发奖状态，避免重复Evaluate/回调重入；提前Pause/Stop、Seek/Evaluate、其它事件或未完成播放不发奖，不能仅凭OnBehaviourPause被调用就入包。S9验证正常末尾、提前停止、手动Evaluate、重复回调及暂停恢复。
- **DirectorManager绑定**【DirectorManager.cs:244-306】：保留两个PlayTimeline重载签名与Box Script原有锁定引用。在Player Script循环中绑定attacker【DirectorManager.cs:257-270】；只给指定末尾Clip设置OpenBox奖励资格，并在CreatePlayable前绑定奖励引用。奖励值来源是持久化OpenBox模板Clip上配置的ItemData资产（rewardItem.defaultValue）和rewardCount，先保留资产值，再生成exposedName并设置ReferenceValue；不能只生成GUID却没有物品值。处决/拉杆副本不设置奖励资格。
- **资产任务（S9）**：编辑Project中的OpenBox模板资产，给指定Player Script末尾Clip配置奖励资产与数量、核对Clip覆盖的终点；运行时Instantiate出的副本不能作为持久化编辑对象。当前仅规划一组item/count，不新增奖励表或随机掉落功能。玩家接收方来自既有attacker绑定，不改变Box Script的null角色引用。

---

## 3. 四条主数据流

> 下述新增库存、UI、奖励及内部快照接口都是计划接口，当前代码不存在；现有方法以【文件:行号】注明。示意图描述调用关系，不是实现代码。输入链固有1帧延迟（F5）必须保留在帧序中。

### 3.1 拾取

```
[帧 N]   KeyboardInput/PSInput.ReadInventoryRequests短按松开输出有效action（S2b-2）
         长按模式/方向组合不补交互；△+R1仲裁仍留S2b-3，Circle迁移后续
[帧 N]   InputManager.LateUpdate → CopyActiveInput复制action（当前实现）
[此前]   PickupBeacon(Collider+EventCasterManager{EventName="Pickup",
         pickupItem=X}) ←玩家 Sensor 进入
         → InteractionManager.OnTriggerEnter → overlapEvents.Add      【InteractionManager.cs:16-26】
[帧 N+1] ActorController.Update → 先开合/锁定守卫；可交互时走现有OnAction 【ActorController.cs:98-101】
         → ActorManager.DoAction()                                    【ActorManager.cs:44】
           优先级扫描：StabFront > OpenBox > LeverUp > Pickup（§2.6-C）
           → Pickup需要已仲裁的单次交互请求；选择最近有效光点，开包时拒绝（S5规划）
         → InventoryManager.AddItem(evt.pickupItem, evt.pickupCount)
           （堆叠优先→开新格；触发 OnSlotChanged/OnInventoryChanged）
         → 入包成功后Active=false → 从重叠列表移除 → 光点失活
[帧 N+1] UI 订阅者收到事件 → 对应格子刷新 / QuickbarHUD 角标刷新
```

### 3.2 装备（拖拽，全程 timeScale=0）

```
[背包打开态] InventorySlotUI.OnBeginDrag/OnDrag（图标半透明跟随）
         → 拖到 EquipmentSlotUI 上释放 → IDropHandler
         → EquipmentSlotUI.OnItemDropped(sourceSlotIndex,item)
         → InventoryPanelUI.OnItemDroppedToEquip(slotIndex, EquipSlotType)
         → InventoryManager.TryEquip(sourceSlotIndex,slotType)  目标槽空：直接装
              / TrySwap(slotType,sourceSlotIndex)              目标槽占用：原子换（§1.2事务规则）
              ├─ 校验EquipmentData允许目标槽：武器/盾牌均允许左右手，防具按部位（不匹配→UI提示，AC-EQ-04）
              ├─ 背包源格清空；旧装备（若有）放入该腾出的格子 → Equip/Swap 永不因满拒绝（硬约束）
              ├─ 若武器槽 → WeaponManager.EquipWeapon(item, "L"/"R")   【§2.9】
              │    ├─ 有效性校验/保留旧状态 → 安全关碰撞 → UnloadWeapon    【WeaponManager.cs:39】
              │    ├─ GameManager.Instance.CreateWeapon(item.weaponName, side, this)
              │    ├─ UpdateWeaponCollider + WeaponDisable
              │    └─ OnWeaponChanged(side, old, new) → UI 刷新武器显示
              └─ 事务成功后通知背包变化、非武器装备/重量变化
                   武器视图只由OnWeaponChanged刷新；失败恢复、不通知成功
```

卸下：EquipmentSlotUI右键 → TryUnequip → 背包动态接纳旧装备、同步场景与UI；不保留无限容量下无意义的满包拒绝。空手状态必须满足§2.9连带兼容。

双持：ToggleTwoHand验证右手为可双手持武器（右手盾的双手持行为未确认），保存左手原装备记录，左手槽临时标记被占用、不入背包；场景左手表现与碰撞随双持状态同步，退出时恢复该记录。Animator部分复用【ActorManager.cs:221-231】，但该方法本身不完成左手数据/场景处理。负重始终包含临时保存的左手装备、不重复计重；无右手武器不能进入双持。左右装备变更时必须同步校验、退出或恢复双持状态，不能留下幽灵左手装备。

### 3.3 使用（快捷栏，timeScale=1）

```
[帧 N]   KeyboardInput.Update采集1的单帧边沿
[帧 N]   InputManager.LateUpdate → 先保存带栏类型/槽下标的一次性快照
         → 正常分支复制字段；禁用分支ClearOutput清11个PI输出（AC-QB-06）
[帧 N+1] ActorController.Update 玩家分支（§2.5-4）
         ├─ 背包/死亡/CG或开关包本帧 → 丢弃快照及旧缓冲，不使用
         ├─ 动作中或本帧请求翻滚/跳跃/攻击 → 保存带栏类型的动作缓冲
         └─ 无新动作请求且Ground可处理 → 正常请求/动作结束后请求消费一次
              → InventoryManager.UseQuickbarSlot(0)
                 ├─ 槽空 → 静默返回（AC-QB-02 兜底：非 Consumable 也静默）
                 ├─ 背包内该 itemId 存量==0 → 提示"物品已用完"并返回；保留绑定/图标、显示0（AC-QB-03）
                 ├─ item.Use(actorManager)（多态；原素瓶内部调
                 │   stateManager.ChangeHP(+heal)                            【StateManager.cs:77-81】）
                 └─ RemoveItem 同款扣减（逐格扣、归零删背包格，保留快捷绑定）→ 库存事件
[帧 N+1] QuickbarHUD 刷新角标；背包 UI 若打开则同步刷新
```

随身包中Consumable沿用Use与扣减；KeyItem不是消耗品，不能调用Use或默认扣数量；Other也无默认Use。无坐骑/骨灰召唤任务，原PO-01为N/A；没有激活契约的关键/其他道具仅可按类型规则绑定，不执行占位Use、不虚报可用。普通消耗品绑随身包须实际验证Use、扣减、归零保留绑定/显示0、无库存拒绝和再次获得恢复使用。

### 3.4 暂停时序（开/关背包）

```
[帧 N]   玩家按 Tab → KeyboardInput.Update → InventoryToggleRequest = true（边沿）
[帧 N]   InputManager.LateUpdate：inputEnabled==true → CopyActiveInput 复制
[帧 N+1] ActorController.Update：PI.InventoryToggleRequest==true
         先于战斗/action仲裁，且完整开启守卫通过（§2.5）
         → InventoryManager.ToggleOpen() → Open()，严格按序：
           1. Time.timeScale = 0
           2. PI.inputEnabled = false          （PI=InputManager，改的是代理层字段；
                                                 KeyboardInput.inputEnabled 仍为 true——源信号不断）
           3. panel.SetActive(true)
           4. 滚动重置（StartCoroutine 等一帧）
           5. OnInventoryOpened 事件（tooltip 重置等）
         → 丢弃快捷快照/缓冲，本帧不再执行战斗/action/普通快捷消费
[帧 N+1] CameraController.Update（与ActorController的Update先后需回归验证）
         → 读取前一帧已复制视角，unscaled计时；不在LateUpdate之后运行
[帧 N+1] InputManager.LateUpdate：inputEnabled==false 分支
         → 更新内部一次性快照（消费方因背包打开而丢弃）
         → ClearOutput（移动/动作 + 11 个快捷栏字段）
         → CopyCameraInput（保留视角）        【InputManager.cs:204-216】
         → CopyPauseExemptInput（合并两源InventoryToggleRequest/twoHand，§2.4-B）
         本帧复制结果供下一帧Update读取；相机不等待本次LateUpdate才运行
         敌人Animator/物理与已播Director须采用scaled更新配置（S4核查），timeScale=0冻结
[帧 M]   玩家再按 Tab：KeyboardInput.Update 照常产边沿（源 inputEnabled 仍 true）
         → IM.LateUpdate 豁免复制 InventoryToggleRequest=true
[帧 M+1] ActorController.Update：IsOpen==true（守卫放行关闭路径）
         → ToggleOpen() → Close()，按序：
           1. panel.SetActive(false)  2. PI.inputEnabled = true
           3. Time.timeScale = 1      4. OnInventoryClosed
         → 丢弃快捷快照/缓冲，关闭本帧不消费暂停期残留动作
[帧 M+1] InputManager.LateUpdate：恢复正常字段复制
[帧 M+2] ActorController.Update：恢复普通玩家动作处理
```

暂停期间：开包成功本帧由动作仲裁停止新战斗/Timeline，后续PI输出由ClearOutput清零；DoAction另有IsOpen守卫，不能仅靠LateUpdate清零阻止同帧新Timeline。已播Timeline冻结依赖Director的scaled更新配置，不依赖Lock方法直接关输入。死亡早退见【ActorController.cs:87】，S4验证正常状态、进入状态过渡帧、外部暂停CG、开包+action、开包+攻击/跳跃/翻滚、跨设备关闭及关闭残留输入。滚动重置等待下一渲染帧，不能在timeScale=0时等待scaled秒数或FixedUpdate。

---

## 4. 实现顺序（每期结束可编译可运行）

| 阶段 | 内容 | 交付可验证物 | 依赖 |
| --- | --- | --- | --- |
| **S1 数据层核心** | §1.1 数据类型（含QuickUseRequest/栏类型、EstusFlaskData）+ InventoryManager字段/事件/AddItem/RemoveItem/归零删格与整理；归零清绑定已取消，不新增快捷绑定存储；Debugger只开放已完成的数据入口；测试资产只用具体子类，原素瓶/长剑/钥匙/材料分别验证数据 | 编译并运行数据回归；堆叠、拆格、移除、无限新增格、排序和事件；不调用尚未存在的Open/装备/快捷方法 | 无 |
| **S2 输入层扩展** | S2b-1普通方向/F/□、S2b-2短按松开/长按模式已接；S2b-3接Start/△+R1，S2c再接快照/豁免。当前13请求+持续PouchMode | 已验证源方向分流/单次及计时，物理实测待补；组合不误交互/轻击、暂停豁免待实现。只验输入，不冒充换装/使用 | S1；A13剩余组合时序待确认 |
| **S3 视角迁移** | §2.8全部三段迁移、unscaled与层级保持；核对既有Update早退顺序 | 编译、现有玩法运行；不同帧率、两类源、锁定/自由/切换、移动/跳跃/翻滚/碰撞/开箱期间回归；手设timeScale=0验证视角 | 无（可与S1独立） |
| **S4 背包开合与绑定** | §2.6-A/B新增ActorManager引用及Bind；§2.5的ActorController缓存访问、开合仲裁/完整守卫、快照丢弃；InventoryManager Open/Close；S4a PanelUI只建开合接口，S4b追加只读列表/格子渲染/滚动和已存在的数据事件订阅，不提前实现拖拽/Use/Tooltip；Debugger开包入口；核对Animator/Director scaled配置 | PA-01..06、ED-01..04与同帧开包/action/攻击/跳跃/翻滚；跨设备关闭；关包残留不执行；列表与Add/Remove同步且可滚动；此期不调用S6双持或S7快捷Use，也不订阅尚未新增的武器事件 | S1、S2、S3 |
| **S5 拾取与优先级** | §2.6-C + §2.7；最近Pickup、有效短按松开请求、IsOpen拒绝、Active关闭/残留清理、无效目标处理；场景预放光点，不新增死亡掉落 | IN-01/03/04/05/06；短按一次拾取，长按随身包不拾取；最近目标、处决/开箱/拉杆朝向/Active回归；PA-07 N/A | S4（传递依赖S1/S2/S3） |
| **S6 装备系统** | 左右手均可装武器/盾牌的槽兼容/类型与资产；TryEquip/Unequip/Swap事务、初始Sword/盾登记、空手保护/事件/工厂/GUI收敛；拖拽源身份；双手持左手停用/恢复与背包内外△+R1仲裁。换手后的动作规则见A12 | EQ-01..05、左右手各装剑/盾及失败回滚；空手事件不报错、重量不漏/不重复；EQ-06死亡不清理与复活待验证；A12未决战斗不得标完成 | S4；A12槽位已定，持械动作仍有未决项 |
| **S7 快捷栏/随身包** | 两栏绑定API/UI/HUD；↓切主栏选中格、F/□使用当前格；长按E/△方向直用随身包前4格。Estus实际Use/扣减、零库存保留绑定、动作缓冲 | QB-01..06、PO-02/03、ED-06/08/09；↓不能使用、模式方向不能普通切换；剩余2格菜单方式先确认。PO-01坐骑N/A | S2、S6；A13剩余规则待确认 |
| **S8 重量与实际档位行为** | 全部装备含任一手盾、防具/护符及双手持临时停用左手计重；30/70/100含端点；轻/中/重实际翻滚参数/动画；轻档距离/无敌帧；超重禁跑/禁滚/慢走；无体力效果任务 | WT-01..08逐条；29.9/30.0/69.9/70.0/100.0/100.1边界，换装即时重算；WT-03只验重翻滚，不要求体力系统 | S6 |
| **S9 Timeline 入包** | §2.11的Player Script末尾奖励、玩家与物品绑定、自然完成/一次性保护；编辑持久化OpenBox模板资产并核对终点 | INT-01一次性奖励；INT-02/03不入包；提前停止/Evaluate/Seek不发奖、暂停恢复后完成仅发一次 | S5（传递依赖S1/S4） |
| **S10 边界回归** | Tooltip、拖拽/锁定整理、丢弃确认及弹窗Esc仲裁；系统空Tab与物品分类/快捷编辑逻辑接口；逐项AC回归并报告未决项 | 每条AC有独立结果和证据；不能把占位/范围未决项标通过；IN-02b/PO-01/PA-07标N/A；其余未决项保留真实状态 | S7、S8、S9（传递覆盖S1-S6） |

直接依赖：`S1 → S2`；`S1/S2/S3 → S4`；`S4 → S5/S6`；`S2/S6 → S7`；`S6 → S8`；`S5 → S9`；`S7/S8/S9 → S10`。S1与S3可独立先行，S2使用S1类型和Debugger，不能再称前三阶段互不依赖。每期只新增/订阅已在本期或前期完成的API，不以未知骨架替代依赖清单；未决子任务不阻止其它已明确的子任务，但该阶段相应验收不得宣称全通过。

### 4.1 实际执行按小批次暂停学习

用户已要求每阶段代码写完后先学习，不连续开发。本表的S1–S10是功能里程碑，不是一次实现的批量授权。具体功能、验证及学习任务见[背包系统_阶段开发任务.md](背包系统_阶段开发任务.md)，执行方式见[背包系统_实现提示词.md](背包系统_实现提示词.md)。

| 主阶段 | 小批次顺序 |
| --- | --- |
| S1 | S1a物品/格子 → S1b具体资产/请求类型 → S1c添加/堆叠 → S1d扣除/整理 |
| S2 | S2a旧键盘/字段 → S2b两源方向/长按组合（先修订契约，必要时进一步拆批） → S2c暂停复制/快照 |
| S3 | S3完整相机迁移与回归 |
| S4 | S4a绑定/空面板开合 → S4b只读列表/滚动 |
| S5 | S5a优先级 → S5b光点入包 |
| S6 | S6a装备事务/场景同步 → S6b拖拽/卸下 → S6c单/双手持握 → S6d持械回归 |
| S7 | S7a绑定/HUD → S7b实际Use → S7c动作缓冲 |
| S8 | S8a计重/UI → S8b实际档位行为 |
| S9 | S9奖励数据/玩家绑定/一次发奖 |
| S10 | S10aTooltip/分类 → S10b整理/丢弃 → S10c全量回归 |

每小批：先方案并等批准 → 本批实现/验证 → 真实代码导读/小练习 → 停下等用户验证与学习确认；用户明确继续才开下一批方案。拆批清单建立时全部未开始，最新实际进度见阶段开发任务，不在文档规划时顺便实现。技术上可独立的分支不自动并行，默认按S1到S10学习。

每批仍须可编译可验证，不能为了拆小让数据/场景事务不同步，也不提前调用后期API。S6a/S9若工作量仍大，先提出保持闭环的进一步拆批再批准。S4b提前建立只读显示是本次学习任务调整，S6仅追加交互，不重复新建格子UI。

“已验证待学习”与“已完成”分开记录：必要验证完成且用户确认学完并继续后，小批才标已完成；未验证和待决策不能因学习确认标通过。全部必要小批完成才标主阶段完成。

---

## 5. AC 追溯表（PRD §5共58个编号，55个当前适用）

| AC | 实现步骤（阶段-改动点） | 测试方式（§6 分类） |
| --- | --- | --- |
| AC-IN-01 | S5 §2.6-C 分支 + S1 AddItem + S4 UI | 手测 |
| AC-IN-02a | S1 无限容量（List 动态增长） | 数据回归：超过30种/不可堆叠物品验证继续开新格，不把31个同类堆叠数量误当31格 |
| AC-IN-02b | **N/A：Q-04已定无限，有限容量条件不适用** | 不计当前适用项，不是实现阻塞 |
| AC-IN-03 | S1 AddItem 堆叠（先堆叠后开新格） | 数据回归 |
| AC-IN-04 | S1 同上（跨 maxStack 拆格） | 数据回归 |
| AC-IN-05 | S5 §2.6-C优先级扫描、有效目标与最近Pickup | 数据回归（构造overlap列表）+手测 |
| AC-IN-06 | S4同帧开包/action仲裁 + S5 §2.6-C IsOpen拒绝Pickup，后续ClearOutput清action | 手测（包含同帧及保持按住） |
| AC-OUT-01 | S10 TryDrop装备数量1，确认后清该格、销毁而不生成光点 | 数据回归+确认窗手测 |
| AC-OUT-01b | S10 TryDrop消耗品数量5，丢弃1后剩4，格保留 | 数据回归+确认窗手测 |
| AC-OUT-02 | S10 TryDrop关键道具拒绝（KeyItemData判定） | 数据回归+菜单拒绝提示手测 |
| AC-OUT-03 | S10 确认窗 Esc 取消 | 手测 |
| AC-EQ-01 | S6 TryEquip + §2.9 EquipWeapon | 高成本联调（Timeline 外全套） |
| AC-EQ-02 | S6 TryUnequip + §2.9空手连带改动 + §2.10初始装备登记 | 手测（空手、受击/死亡/动画事件） |
| AC-EQ-03 | S6 TrySwap原子性（先校验/保留旧状态后操作） | 数据回归+场景失败恢复手测 |
| AC-EQ-04 | S6可装备槽集合兼容校验，左右手各接受武器/盾牌；防具部位不匹配拒绝 | 数据回归+手测（左剑/左盾/右剑/右盾均可装，不能仅测左盾右剑） |
| AC-EQ-05 | S6左手武器/盾牌停用及恢复、重量不变；菜单/R和背包内外△+R1接入；Animator复用【ActorManager.cs:221-231】 | 入/退双手持、长按一次、组合不交互/轻击、左右装备变更；跨帧组合规则待A13 |
| AC-EQ-06 | 现有Die【ActorManager.cs:199-210】未清装备；S6新增流程也不得清装备；复活后保留须定位实际复活流程再验，不从Die直接推导已满足 | 高成本联调；复活流程未找到时明确标待验证 |
| AC-QB-01 | S7 UseQuickbarSlot 全链（含满血仍扣减断言） | 手测 |
| AC-QB-02 | S7 类型兜底静默 | 数据回归 |
| AC-QB-03 | S7 库存归零保留绑定/显示0、使用拒绝；重新获得后原绑定恢复可用（主栏/随身包） | 数据回归 + HUD/实际Use手测 |
| AC-QB-04 | S2采集快照 + S7 §2.5-4动作缓冲，动作结束后一次消费 | 高成本联调（动作中按键及同帧攻击/翻滚分别测） |
| AC-QB-05 | S7 正常态消费 | 手测 |
| AC-QB-06 | S2 ClearOutput 清 11 字段（§2.4-A） | 手测（Debugger 观察） |
| AC-PO-01 | **N/A：用户明确不做坐骑**，保留原编号用于追溯 | 不计本期适用项；普通随身包消耗品仍须完整实测，不能冒充坐骑通过 |
| AC-PO-02 | S7 槽空静默 | 数据回归 |
| AC-PO-03 | S7 互放规则（拒绝 EquipmentData） | 数据回归+UI拒绝手测 |
| AC-WT-01 | S8轻档[0,30%)实际翻滚动画、距离、无敌帧 | 档位计算回归+逐项行为手测 |
| AC-WT-02 | S8中档[30,70%)实际翻滚动画 | 30.0/69.9边界+动画手测 |
| AC-WT-03 | S8重档[70,100%]实际重翻滚；本期无体力系统，无恢复倍率验收 | 70.0/100.0边界+实际动画手测 |
| AC-WT-04 | S8超重>100%禁跑/禁滚/慢走，TryEquip仍允许超重 | 手测100.1%实际行为 |
| AC-WT-05 | S8装备武器后重量增加、UI更新 | 计算回归+UI手测 |
| AC-WT-06 | S8卸下后重量减少、翻滚档位变化 | 计算回归+动画手测 |
| AC-WT-07 | S8背包不计重 | 数据回归 |
| AC-WT-08 | S8 每次装备变化即时重算 | 手测 |
| AC-PA-01 | S4 Open() 顺序 | 手测 |
| AC-PA-02 | S4 timeScale=0（敌人动画 scaled） | 手测 |
| AC-PA-03 | S3 视角迁移 + §2.4-B | 手测（迁移前必失败——PRD 已注） |
| AC-PA-04 | S4 Close() 顺序 + 豁免复制 | 手测 |
| AC-PA-05 | S4（动画状态机 timeScale 恢复连续性） | 高成本联调 |
| AC-PA-06 | S4开包同帧停止action/DoAction守卫；核对Director scaled模式，已播冻结并续播 | 手测（开包+action同帧、暂停恢复） |
| AC-PA-07 | **N/A：用户明确暂不做敌人掉落系统**，保留原编号 | 不计本期适用项；场景光点拾取仍验，不新增死亡生成 |
| AC-INT-01 | S9 §2.11 三处改动 + Timeline 资产 | 高成本联调 |
| AC-INT-02 | S5 StabFront有效目标、无朝向校验、既有Timeline行为保持；S9处决不发宝箱奖励；本期不做死亡掉落 | 高成本联调（包含非面向目标回归） |
| AC-INT-03 | S5 LeverUp有效交互物体、90°朝向/对齐与Active保持；S9拉杆不发奖励 | 高成本联调 |
| AC-INT-04 | S4开包同帧不执行战斗，后续ClearOutput清攻击 | 手测（含开包+攻击） |
| AC-INT-05 | S4完整守卫/同帧仲裁，已开包时不翻滚 | 手测 |
| AC-INT-06 | S4开包停止玩家动作分支，后续清移动，物理暂停 | 手测 |
| AC-INT-07 | S3全段迁移+S4，锁定态开包保持锁定/视角跟随 | 手测 |
| AC-INT-08 | S3+S4关包锁定状态连续 | 手测 |
| AC-ED-01 | S4 Timeline播放/Animator Lock/处决状态及输入锁守卫；OnExecuteEnter【ActorController.cs:430】只是回调证据 | 高成本联调（进入状态过渡帧及已在处决中） |
| AC-ED-02 | S4（IsDead 早退【ActorController.cs:87】） | 手测 |
| AC-ED-03 | S4实际跳跃/翻滚/下落状态及同帧请求守卫；进入回调见【ActorController.cs:309,317,370】，不用IsFall | 手测（含过渡帧） |
| AC-ED-04 | S4非背包外部timeScale=0拒绝开启；核查CG锁来源，不假定只设Animator Lock就已关PI | 手测（用外部暂停夹具，不新增CG功能） |
| AC-ED-05 | S10 Close() 里强制 Hide tooltip | 手测 |
| AC-ED-06 | S7两栏归零保留绑定/显示0、重新获得恢复；S10丢弃最后一个的真实入口复验，丢弃未批准不得标通过 | 数据回归 + S10丢弃/HUD手测 |
| AC-ED-07 | S4 timeScale=0 使敌人攻击动画冻结 | 高成本联调 |
| AC-ED-08 | S2快照+S7 §2.5-4，同帧翻滚请求优先，动作结束后一次消费 | 高成本联调 |
| AC-ED-09 | S2 GetButtonDown/边沿天然满足 | 手测 |

编号校验：PRD §5.1（11）+ §5.2（6）+ §5.3（9）+ §5.4（8）+ §5.5（7）+ §5.6（8）+ §5.7（9）=58个编号；55个当前适用，IN-02b/PO-01/PA-07为N/A。WT-03保留重翻滚、不要求体力。编号齐全不证明实现满足；EQ-06复活未验证和A12/A13未决交互不能标绿，逐条记录结果。

---

## 6. 测试策略

| 分类 | 适用范围 | 做法 |
| --- | --- | --- |
| **可重复数据回归** | AddItem堆叠/拆格、RemoveItem归零、Equip/Swap类型与事务、互放规则、归零保留绑定与重新获得恢复、事件优先级/最近选择、负重求和和30.0/70.0/100.0端点（WT-01..04） | 各阶段由InventoryDebugger调用已完成的数据断言，记录输入/结果/事件次数；组件用临时GameObject+AddComponent，SO用CreateInstance，按§1.2初始化并在结束清理。该执行器不需要新测试asmdef，也不宣称已接入Test Runner |
| **手测（5-15 分钟/条）** | 输入手感、UI 交互、暂停时序、开合背包、丢弃确认、tooltip、快捷栏按键 | 按 `InventoryDebugger` 提供的快捷操作逐条过 §5 追溯表；每阶段结束跑一遍该阶段 AC |
| **高成本联调（30+ 分钟）** | Timeline 相关（AC-INT-01/02/03、AC-PA-06）、同帧输入（AC-QB-04/ED-08）、多系统（AC-EQ-01/06、AC-PA-05、AC-ED-01/07） | 留到 S9/S10 后集中一轮；AC-ED-08 需逐帧分析（可用 Debugger 打印帧号） |

测试创建边界：InventoryManager继承MonoBehaviour，不能直接new；测试夹具须显式处理actorManager反向引用，不能假设AddComponent后Awake已收到外部Bind的赋值。S1c纯入库/查询不访问actorManager，夹具可明确保持null，不创建完整角色依赖链，也不据此声明Bind已通过；后续需要角色上下文的检查必须注入有效引用/按Bind流程连接。纯InventorySlot/QuickUseRequest才可普通构造。S1不依赖未接通的开包/换装UI，S6后才测装备事务及相关事件。

若接入正式Unity Test Runner，先验证当前Unity/Test Framework版本、测试发现与程序集引用。当前脚本没有生产asmdef；单独给Tests建asmdef不能直接引用Assembly-CSharp里的InventoryManager/ActorManager，也不能把“放Editor目录”当成NUnit必然可用。该配置验证是测试接入前置任务，未验证前沿用上述可重复数据回归，不为单测擅自迁移整个项目程序集。每条AC都需独立结果；没有依据时不预估“覆盖22条”。

专项回归夹具：同帧开包+action/攻击/跳跃/翻滚；动作中快捷Down与同帧快捷+动作；按住action只拾取一次、最近光点、失活/销毁残留；暂停期间换输入设备关闭；任一手空时全部相关动画事件；宝箱提前Stop/Evaluate/Seek、自然完成、暂停续播及重复回调。新增左右手剑/盾换装、双手持组合与交互/攻击先后顺序回归。坐骑/敌人掉落/体力不在本期；夹具仍不能替代实际复活验收。

---

## 7. 假设与待确认

> 已拍板的目标不退回待确认。以下区分已核实事实、技术修正与确需用户决定的范围/交互问题。待确认项不视为获批，也不授权实现 agent 自动采用“降级验收”。

| # | 假设/待确认 | 影响与推荐 |
| --- | --- | --- |
| A1 | ✅ 已定：E/Triangle(Y)短按松开交互，Square(X)道具使用；Cross短按滚/长按跑，Circle跳跃后续迁移。现状见PSInput.Update/ReadInventoryRequests | 不再把Cross冲突退回用户；Xbox表为布局参考，不自动交换面部键/新增地图。随身包见A13 |
| A2 | 配置Start，复用现有PSDPadHorizontal/PSDPadVertical轴产生方向边沿；L1/R1字段见【PSInput.cs:14,17】，不误引L2。两套输入组件都启用并正确引用 | 技术修正，S2实施；不假定已有四方向虚拟按钮 |
| A3 | ✅ 用户确认：本期不做体力系统 | 已同步PRD/WT-03，保留重翻滚，删除体力恢复验收；不添加倍率占位/耐力前置 |
| A4 | WeaponManager按model绑定【ActorManager.cs:30】，InventoryManager同Model节点并由ActorManager赋反向引用 | 技术修正；PRD路径/挂载描述已对齐，无需用户选节点 |
| A5 | ✅ 用户确认：不设置坐骑 | PRD及PO-01已同步为N/A；保留随身包及普通消耗品实际Use，不新增坐骑/骨灰召唤 |
| A6 | ✅ 用户确认：掉落系统暂不做 | PA-07为N/A，INT-02无死亡掉落要求；保留场景预放光点拾取、宝箱末尾直接入包；不新增敌人掉落链路 |
| A7 | ✅ 手柄△+R1切换右手武器单/双手持握；现有GUI【GameManager.cs:41-64】不是正式输入通路 | S2采集、S6背包内外消费；再次组合恢复，长按只一次；背包内键盘R保留，背包外键盘键仍待确认；先后按下见A13 |
| A8 | 原草案沿用PRD默认倾向：Q-06类型范围、Q-07/08丢弃销毁与装备可丢、Q-12空Tab、Q-23护符1槽、Q-03上限30；已定硬约束仍优先 | Q-21锁定规则已于2026-10-02明确确认；其余默认倾向不是新增拍板；实现前按PRD剩余Q项确认参数/范围，测试可使用明确标注的夹具值 |
| A9 | WeaponData只有ATK；EquipmentData.weight作为重量源，ATK继续工厂/JSON【WeaponFactory.cs:24-51】，装备API携带背包源格 | 技术契约已同步PRD，无需用户确认代码结构 |
| A10 | 背包 UI 全部占位（纯色 Image/默认字体）；美术资源、TMP 中文字体配置不在本 plan 范围（禁区） | 无需确认 |
| A11 | 输入采集不靠scaled时间，DetectSource的Time.time【InputManager.cs:127】会冻结；暂停期只复制当前源会丢另一设备的关闭边沿 | S2c技术修正：豁免开合合并两源，当前源视角按现有规则保留；S2a尚未实现该通路，不宣称跨设备转视角无风险 |
| A12 | ✅ 用户确认左右手均可装武器或盾牌，不单设盾槽；7槽按默认1护符计算，护符数量未新增拍板 | S6处理槽兼容/类型/左右资产/计重/事件。右手盾轻重击/防御、左手武器防御/攻击键及盾双手持未明确；参考表不等于战斗已实现，相关分支需确认 |
| A13 | ✅ S2b-2已批准并实现默认0.3秒真实时间长按、短按松开交互、↑1/↓2/←3/→4；普通方向/F/□规则不变，不做滚轮组合/改键 | 【仍需确认】多方向同帧最终使用仲裁、△+R1跨帧规则。当前多方向独立输出；多件手部装备模型留S6，法术系统不在本期；不能把输入日志当真正换装/使用 |

---

## 8. 变更记录

| 日期 | 变更 | 变更人 |
| --- | --- | --- |
| 2026-10-01 | 初版：基于PRD与17个引用脚本产出10阶段规划及假设表；原版AC标题误写44条，后经逐项计数为58个编号。 | AI |
| 2026-10-01 | 审查后技术修订：纠正引用/现状外推；补暂停同帧仲裁、动作快照缓冲、最近拾取与Active清理、空手及双持连带任务、初始装备登记、武器单向事件、Player Script末尾宝箱奖励与一次性保护；修正阶段依赖、测试创建方式及58编号追溯。仅改文档，未实现代码；Cross冲突、体力前置、坐骑/掉落范围、全局双持和盾/肩键交互仍待用户确认，不默认降低验收。 | Codex |
| 2026-10-01 | 第2批用户确认：△交互、□道具、△+R1右手单/双手持握，左右手均可装备武器/盾牌；体力/坐骑/敌人掉落移出本期。同步PRD及审查提示词，58个AC编号保留、55个当前适用；手柄选槽/随身包组合、跨帧组合与部分持械动作待确认。仅改文档，不改代码。 | Codex |
| 2026-10-01 | 按用户学习节奏细分25个小批次，新增阶段开发任务、重修实现提示词；每批方案批准/实现验证/真实代码导读/练习后停下等学习确认。S4拆空面板与只读列表，S6拆事务/拖拽/双手持/回归；主阶段依赖保持。仅改文档，未实施。 | Codex |
| 2026-10-02 | 用户取消归零清绑定：移除S1对应任务；S7改为库存归零保留两栏绑定/图标、显示0，使用前拒绝零库存，重新获得后原绑定可用；同步使用流程及AC追溯。仅改文档，不改代码，不将S1补验/学习标完成。 | 人类确认 / Codex整理 |
| 2026-10-02 | 用户批准S2a，实现13请求/Tab-Esc来源属性、键盘Down采集、正常复制/源检测和防残留；保留旧输入/切换规则，不改PSInput和实际消费。独立编译/离线输入验证通过，编辑器实测/学习待完成；明确禁用时清请求的中间态，暂停豁免/快照留S2c，不声明整个S2完成。 | Codex |
