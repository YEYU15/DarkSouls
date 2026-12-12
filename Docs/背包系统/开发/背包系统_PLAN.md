> 2026-10-05精简更新：库存只发送OnInventoryChanged，不保存取得顺序号；输入代理不再复制快捷操作和双手持的一次性请求。输入源采集、快照、交互及持续PouchMode保留。旧批次的验证数字与代码位置属于历史证据，当前记录见阶段任务§35。

# 背包系统实现 PLAN

> 2026-10-07批准的S6a-2范围：登记右手初始剑与场景已有左手盾，提供装备、替换和卸下的完整库存/模型操作。首次装备与替换统一使用TryEquip，不再新增TrySwap。InventoryEquipment普通辅助类保存装备记录和流程，InventoryManager转交调用；指定格转移由InventoryStorage内部入口统一提交，成功后才通知。先用InventoryDebugger验证，不实现拖拽、实际双手持或新的盾牌攻击动作。背包必须已打开才能修改装备；初始化使用内部专用入口，不临时打开背包。

> 同日按ponytail精简：初始化与换装共用InventoryStorage._isMutating，不再维护InventoryEquipment._isChanging及重复try/finally；武器初始化只清理一次持械状态。公开接口与装备规则不变，验证改为默认编译及针对性检查，不默认运行完整回归，见阶段任务§43.4。

> 开发、验证和学习进度统一维护在[阶段开发任务](背包系统_阶段开发任务.md)；先看首页当前进度，再查对应批次证据。本文不重复登记交付结果。

> 上游：[`背包系统_PRD.md`](背包系统_PRD.md)（2026-10-01第2批用户确认已写回）——唯一需求基准；历史变更记录中的旧键位/范围不覆盖最新确认。
> 2026-10-02最新确认：取消归零清绑定；两栏库存归零保留ItemData绑定/图标、显示0，拒绝使用，再次获得后恢复可用。背包归零删格不变，S1不再承担绑定清理任务。
> 2026-10-03最新确认：开背包时镜头也暂停，取消S3相机迁移；S4前置改为S1/S2，阶段编号不重排。原历史记录中的“暂停可转镜头”不再作为需求。
> 本文只做实现规划，不含实现代码。所有对现有代码的引用均来自对 `Assets/Scripts/`、`Assets/Scripts/Timeline/StabPlayable/` 的逐字阅读，标注【文件:行号】。
> 硬约束：全暂停（timeScale=0 + PI.inputEnabled=false）、无限背包、主5+随身6、装备计重及30/70/100含端点；最新2026-10-03取消背包内双手持，暂停只传背包开合，ToggleTwoHandRequest和普通动作清零。背包关闭后R/△+R1请求切换右手持械；本期不做体力/坐骑/敌人掉落，不迁移Circle跳跃或扩展地图/完整战技。其余规则见对应章节。
> 本次为审查后文档修订，不是实现完成声明。§7 标明的范围/交互决策尚未确认，相关 AC 不得用占位结果标绿；现有代码与计划新增接口在下文分别标注。
---

## 0. 现状事实核查（plan 的地基）

实现前必须承认的 5 个代码事实（均已逐字核实）：

| # | 事实 | 出处 | 对 plan 的影响 |
| --- | --- | --- | --- |
| F1 | 原DoAction只取overlapEvents[0]；当前S5a/S5b通过InteractionManager.FindHighestPriorityEvent选择有效处决>开箱>拉杆>拾取，同类拾取选择最近对象 | 当前见ActorManager.DoAction、InteractionManager.FindHighestPriorityEvent；旧行号只作实施前线索 | 拾取字段及入库/成功清理代码已接，光点预制体配置及Unity运行待用户完成（§2.6–2.7） |
| F2 | 当前项目脚本未提供体力系统（StateManager数值字段为HP/ATK，已搜索脚本） | 【StateManager.cs:7-9】 | 用户已确认本期不做体力；WT-03只验重翻滚，不加恢复倍率或耐力前置（A3） |
| F3 | 当前PSInput用Triangle的短按松开产生InteractRequest，不是Cross | `PSInput.ReadInventoryRequests`（S2b-3） | 长按进入随身包不交互；Cross仍短按滚/长按跑，Circle跳跃迁移后续。△先按/同帧R1组合已抑制InteractRequest/RB和本轮随身包，真正持械及与独立使用请求的最终仲裁留S6/S7 |
| F4 | `WeaponData` 是MonoBehaviour，只有ATK，无weight；预制体可以自带，工厂复用已有组件，没有才AddComponent；S6a-2也给场景已有盾补齐数据 | WeaponData、WeaponFactory.InitializeWeapon、WeaponManager.TryInitializeWeapons | 重量放EquipmentData，不给WeaponData增加重量字段（§2.9） |
| F5 | 输入链固有 1 帧延迟：源输入 `Update` 写字段 → `InputManager.LateUpdate` 复制 → **下一帧** `PlayerController.Update` 才读到 | InputManager.LateUpdate + PlayerController.Update | PRD §4.2.1 已承认该延迟，plan 按此设计时序（§3.4） |

另一个关键机制事实：`KeyboardInput.inputEnabled` 与 `InputManager.inputEnabled` 是**两个独立实例字段**（`PI` 指向 InputManager）。背包暂停只设 `PI.inputEnabled=false`，源设备脚本仍在 `Update` 里持续产生边沿信号——这正是"暂停期仍能检测到 Tab"的通路基础（§3.4）。

实现还须遵守以下既有边界：StateManager.IsFall未同步，不可用于守卫；FSMClearSignals只清Animator Trigger，不清PI或快捷请求；Timeline的LockUnLockActorController只设置Animator Lock，实际关闭输入发生在FSM回调。每个场景必须启用需要使用的输入源，并给代理绑定对应引用；只改源脚本不会使禁用组件开始运行。正式场景配置核对记录见阶段任务§28，不沿用旧场景行号。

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
| `InventorySlot.cs` | 运行时格子：`ItemData item`、`int count`、`bool locked`；`IsEmpty/RemainingSpace/Matches(ItemData)`；可序列化纯类；当前顺序由List排列保存，不保存取得顺序号 | 见左 | 非组件（纯类） | InventoryStorage、只读视图 |
| `EquipSlotType.cs` | WeaponL / WeaponR / Head / Body / Hands / Legs / Talisman；默认护符1槽时共7槽。WeaponL/R是手槽，不是限定武器类型；各接受武器或盾牌。盾按所在手槽计重一次，双手持时原左手装备仍计重 | — | — | EquipmentData、InventoryManager |
| `QuickUseRequest.cs` | 栏类型和从0开始的格子下标，不含帧号或库存；当前生产流程没有使用，不能当作已实现的动作缓冲 | 只读BarType、SlotIndex，构造时校验 | 普通类，非组件 | 当前无生产调用方；PlayerController直接从InventoryInputSnapshot分发实际使用请求 |

### 1.2 逻辑层（Manager/）

| 脚本 | 职责 | public API | 挂载点 | 被谁引用 |
| --- | --- | --- | --- | --- |
| `InventoryManager.cs` | 玩家绑定、面板开合、快捷引用和消耗品使用；库存交给InventoryStorage，装备交给InventoryEquipment。继承ActorManagerInterface；丢弃复制已有Pickup预制体 | 开合、库存、装备及快捷入口；UseItem执行消耗效果；TryDrop(int,int)调用库存辅助类，CreateDroppedPickup先生成地面物品，返回后扣量；重量沿S8查询 | PlayerModel，与WeaponManager同节点 | ActorManager、ActorController、UI、InventoryDebugger、QuickbarHUD、EventCasterManager |
| `InventoryEquipment.cs` | 普通辅助类保存七个装备记录和初始化状态，协调换装；ToggleTwoHand检查右手及角色状态，不改库存和装备记录 | GetEquipped、TryEquip、TryUnequip、ToggleTwoHand、Initialized、EquipWeight、OnEquipmentChanged；初始化internal | 每个InventoryManager持有一份 | InventoryManager、InventoryStorage、WeaponManager、WeaponFactory |

内部结构要点（职责边界，防止胖类失控）：

上表区分当前实现与后续接口。库存数据和修改保护归InventoryStorage；装备记录和换装流程归InventoryEquipment；InventoryManager转交调用并保留绑定、面板开合与暂停恢复。库存修改只发一次OnInventoryChanged，不再提供逐格通知。已有API详见[脚本架构文档](../背包系统_脚本架构文档.md)，交付和分层验证见[阶段开发任务](背包系统_阶段开发任务.md)。

扣除契约：RemoveItem从当前下标0扣同编号物品，不足扣实际量；原下标用于倒序删除归零格，剩余格相对顺序与锁定不变。实际修改后只发送一次OnInventoryChanged；不清快捷绑定，不替代指定格丢弃或装备事务。

- **背包**：List<InventorySlot>动态增长，无限容量；先堆叠后开新格。新格插入非锁定区前部，锁定格始终在前；堆叠不视为重新取得一格。MoveSlot(int,int):bool为同分区插入移动，ToggleLockSlot(int):bool接受所有物品类型的库存格；锁定放锁定区末尾、解锁放普通区最前，其余格不自动排序，锁定不禁消耗。两者返回“是否实际修改成功”，不是新locked值；越界、移动同下标、跨区或重入返回false无事件。实际修改后只通知一次整体变化；库存修改和装备转移共用_isMutating，不再提供逐格通知。正式整理拖拽和右键留S10，UI刷新后不得使用旧下标；背包格删除不清快捷绑定。
- **装备栏**：左右手槽独立，每手可装一件武器或盾牌；不另建盾槽。加防具4槽/默认护符1槽为7槽（护符数量仍按Q-23确认）。负重遍历所有实际装备记录，包含双手持时临时停用的左手装备，每件只计一次，背包不计重。
- **快捷栏**：S7a已在InventoryManager保存`ItemData[5] _quickbar`和`ItemData[6] _pouch`，只存消耗品定义引用；数量按itemId查询真实库存。BindQuickbar/BindPouch共用BindConsumableSlot，背包打开时允许绑定库存消耗品或传null解绑。库存归零保留绑定和已配置图标、显示0，再次获得后自动刷新数量；不保存归零背包格，不把数量变化当绑定变化。S7b已接实际Use，无库存时保留绑定并提示“物品已用完”。
- **互放规则**（PRD §3.4 铁律，UI 编辑时硬约束，不写进 ItemData）：主快键栏只接受 `ConsumableData`；随身包同样只接受ConsumableData（用户2026-10-08确认Q-06），拒绝装备、关键道具、材料和Other。
- **库存修改归口**：拾取和同编号消耗使用AddItem/RemoveItem；增删直接修改格子，全部修改结束后发送事件，不再建立StackChange计划。装备来源由TryEquip检查，内部TryExchangeEquipment直接取指定格，不用RemoveItem从前面扣同编号，也不重复核对来源。先检查返还定义并准备返还格，模型和装备记录成功后提交库存，完整提交后通知。S6b界面把装备格保存的库存下标和定义交给TryEquip。指定格丢弃留S10。
- **事件标识**：库存只发送OnInventoryChanged，界面与HUD重新查询；快捷绑定变化使用OnQuickbarChanged(栏类型,槽下标)，不把背包下标当快捷下标。
- **当前主栏道具**：CurrentQuickbarIndex初始为0；CycleQuickbar向后轮换，跳过未绑定空格，数量0的绑定仍可选中，选中位置变化时执行OnCurrentQuickbarChanged。首次绑定或解除当前绑定后，当前为空时自动选择已有绑定。PlayerController从已有快照分发普通↓请求；HUD.RefreshCurrentItem显示当前道具。选择不执行Use或扣量。
- **装备事务**：类型、物品存量、返还定义和模型资源先校验；新模型准备成功才卸旧模型。首次装备与替换共用TryEquip，卸下使用TryUnequip，不做容量满拒绝。可预期的配置、引用和模型准备失败不改原装备/库存、不发成功事件；内存耗尽及提交过程中外部任意破坏对象不承诺通用回滚。仅在完整提交后通知。

### 1.3 UI 逻辑层（UI/，区分已实现与后续接口契约）

锁定与丢弃：InventoryItemDragUI.OnPointerClick把真实库存下标交给InventoryPanelUI.OpenItemMenu；所有物品显示锁定按钮；关键道具灰显丢弃按钮，其他物品允许丢弃。ToggleSelectedItemLock调用已有ToggleLockSlot，刷新时给锁定格名称加标记。普通物品的OpenDropDialog调用SelectDropQuantity，支持一个或本格全部；ConfirmDrop才调用InventoryManager.TryDrop。库存辅助类的internal TryDrop(int,int,Action<ItemData,int>)检查指定格与数量，在_isMutating期间执行管理器传入的CreateDroppedPickup，生成成功返回后扣量并通知；不使用按同种物品从前往后扣的RemoveItem。共用全屏遮罩拦住下层编辑，CloseItemActions取消窗口；PlayerController.TryCloseInventory先调用TryCancelItemActions，Esc取消优先于关闭背包，强制Close仍通过OnDisable清理窗口。

| 脚本 | 职责 | 关键接口 | 挂载点 |
| --- | --- | --- | --- |
| InventoryPanelUI.cs | 按ItemCategory筛选库存，-1显示全部；首次显示全部，再点当前分类取消筛选，也可点击全部按钮。保留真实库存下标，左侧七个装备位置继续同屏显示。原生Button调用SelectCategory，RefreshInventory生成列表并更新按钮背景色及空提示；每个库存格附加拖拽组件，MoveInventorySlot把排序交给已有MoveSlot。库存装备拖到装备位置调用TryEquip，右键装备位置和拖回库存共用UnequipEquipment调用TryUnequip | Bind、SetVisible、SelectCategory(int)、RefreshInventory、RefreshEquipment；MoveInventorySlot、BeginItemDrag、UpdateItemDrag、OnItemDroppedToEquip、BeginEquippedDrag、EndEquippedDrag、UnequipEquipment、CancelItemDrag | Canvas/InventoryPanel |
| `InventorySlotUI.cs` | Render/Clear显示图标、名称和数量；保存当前显示物品及数量供悬浮说明，鼠标回调转交共用TooltipUI。拖拽源仍由InventoryItemDragUI保存库存下标；不修改库存 | Render、Clear、BindTooltip、OnPointerEnter/Move/Exit | 格子Prefab根，装备和快捷格继承 |
| InventoryItemDragUI.cs | 附加到每个库存格，保存真实下标与ItemData；来源格共用面板拖拽预览，接收格OnDrop调用面板MoveInventorySlot转交已有MoveSlot。右键OnPointerClick打开库存操作菜单，目标位置仍决定排序、换装或快捷绑定 | Bind、OnBeginDrag、OnDrag、OnEndDrag、OnDrop、OnPointerClick | 运行时每个库存格根，无需手动挂载 |
| EquipmentSlotUI.cs | 继承InventorySlotUI显示固定位置；slotId决定目标部位。OnDrop接收库存装备；OnPointerClick转交右键卸下，三个拖拽回调转交已装备物品的预览和拖回卸下 | slotId、继承的Render/Clear、OnDrop、OnPointerClick、OnBeginDrag、OnDrag、OnEndDrag | 装备格预制体根 |
| `TooltipUI.cs` | 共用物品说明框：名称、格子显示数量、描述及单件装备重量；按文字调整高度，坐标转换后偏移并限制在屏幕内。背景和文字raycastTarget=false，根物体没有图片 | Show(ItemData,long,Vector2,Camera)、Hide、FollowMouse(Vector2,Camera) | Canvas末尾的InventoryTooltip，背景为其子物体 |
| `QuickbarHUD.cs` | 普通状态显示左右手、法术占位和当前道具；长按E/△显示随身包前4格，打开背包展开主5格/随身6格编辑。读取已有PouchMode切换区域；绑定、库存、选中位置和装备事件分别刷新对应显示，数量包含1与0 | RefreshSlot、RefreshVisibility、RefreshCurrentItem、RefreshHands | Canvas/QuickbarHUD |
| QuickbarSlotUI.cs | 继承InventorySlotUI，显示绑定及long库存总量；编辑区域OnDrop请求绑定，右键解绑。当前道具和长按随身包复用显示方法，但关闭图片射线，不接鼠标编辑；本批不处理使用键 | RenderBinding、OnDrop、OnPointerClick | QuickbarHUD编辑区域及道具显示 |
| `InventoryDebugger.cs` | 调试面板（参考【GameManager.cs:41-64】）：S1只给物品/清空/打印和数据断言；S4才接通打开背包；S6才接通换装，全部走同一数据入口 | 数据回归执行入口 | GameManager 物体 |

---

## 2. 现有脚本改动点

> 每条区分当前实现与计划改动。2026-10-04刷新了受S4a影响的调用入口行号；继续改代码后应重新定位方法，不能只凭旧行号判断事实。

### 2.1 `PlayerInputInterface.cs` —— 当前玩家请求契约

- 当前13请求+持续PouchMode及开合来源属性；新增InventoryRequestsCapturedWhilePaused记录原始源采集暂停状态。输入代理新增InventoryInputSnapshot（Frame、Requests），源码位于Input目录，不是Inventory库存类型。

### 2.2 `KeyboardInput.cs` —— 写入新字段（边沿）

- Update末尾ReadInventoryRequests采集Tab/Esc来源、普通←/→/↑/↓、F和R的Down；独立buttonClassAction读取KeyC（默认E），用Time.unscaledDeltaTime计时。短按松开且未参与方向组合时InteractRequest为true一帧；默认0.3秒进入PouchMode，模式下方向Down映射pouchUse1–4（上1下2左3右4），5/6保持false。按住E始终屏蔽普通方向；早按/预先按住方向不在模式进入时补使用，早期方向组合也不补交互。Tab/Esc来源、R守卫边界不变，不引用InventoryManager/UI。
- 返回请求的消费约束：Esc用于操作菜单或丢弃确认窗取消时，不得取消窗口后又关闭背包；Esc不用作关闭状态下打开背包键。PlayerController.TryCloseInventory已先调用TryCancelItemActions，没有操作窗口时才关闭背包。弹窗取消与关闭共用同一份一次性请求，不在两个Update中重复响应。
- 方向/F/Tab/Esc/R用GetKeyDown；交互用ButtonClass.OnReleased结合IsDelaying和组合标记，PouchMode由IsPressing且不在延迟区间计算，不能把OnLongPress单帧脉冲当持续模式。

- S2b-2同时为ButtonClass.Tick(bool,float)/TimerClass.Tick(float)增加显式时间步长；旧Tick(bool)/Tick()仍用Time.deltaTime，旧跑跳滚/锁定不迁移。两个输入源OnDisable清InteractRequest/模式/随身包请求并设置忽略标记，恢复后先等修饰键松开再接受新一轮，防幽灵交互。鼠标滚轮/跑跳滚未改。

### 2.3 `PSInput.cs` —— 手柄背包开合与双手持组合（已实现）

手柄快捷绑定：QuickbarHUD预制体只给BindingEditor的11个编辑格增加原生Button，On Click登记同格QuickbarSlotUI.ConfirmSelection，通过所属HUD的inventory.panelUI转交SubmitQuickbarSlot。InventoryPanelUI新增quickbarHUD及快捷操作按钮引用，消耗品菜单默认选绑定，SelectQuickbarAction保留物品定义并调用RebuildQuickbarNavigation；两栏按画面顺序左右连接，选择期间不向上离开，确认目标后沿已有HUD.BindSlot调用原BindQuickbar/BindPouch。平时确认已有绑定由OpenQuickbarMenu显示解绑/取消，SelectQuickbarAction沿BindSlot传null清空绑定。原导航补快捷区入口、向上返回与焦点保留，CloseItemActions恢复选择导航和来源焦点，关闭面板清除独立HUD编辑区焦点；不修改绑定规则、库存数量、消耗品效果或输入动作。

手柄换装：EquipmentSlot预制体增加原生Button，On Click登记同物体EquipmentSlotUI.ConfirmSelection，再转交InventoryPanelUI.SubmitEquipmentSlot。库存菜单增加equipmentActionButton及文字引用，装备物品默认选中装备按钮；SelectEquipmentAction设置部位选择状态并调用RebuildEquipmentNavigation，只连接CanEquipIn允许的装备格，确认目标时沿已有TryEquip换装。平时确认装备格由OpenEquipmentMenu显示卸下/取消，SelectEquipmentAction沿已有UnequipEquipment卸下。CloseItemActions恢复装备导航、遮罩颜色和来源焦点；RebuildNavigation补库存/分类与装备区域之间的连接，并在卸下刷新时保留装备格焦点。equipmentSlots按画面从上到下遍历，slotId仍决定真正部位，不增加排序、输入动作或库存业务。

手柄物品窗口：InventoryItemDragUI增加ISubmitHandler.OnSubmit，复用OpenItemMenu。窗口原生Button的OnSubmit执行场景已有On Click，不重复AddListener或业务方法；七个窗口按钮的Navigation设为Explicit，只指向本窗口的按钮。OpenItemMenu把焦点交给锁定按钮，并在关键道具禁止丢弃时重接锁定向下、取消向上的两个目标；新增itemMenuCancelButton引用由SampleScene绑定。OpenDropDialog默认数量1并选中dropOneButton。SelectDropQuantity修改ColorBlock普通/悬浮颜色，保留较亮金色的焦点色，背景图为白色。圆圈键、Esc和取消继续走已有CloseItemActions；锁定、丢弃与库存刷新沿原入口，不增加第二套返回处理或物品身份追踪。

手柄库存排序：InventoryItemDragUI.OnSubmit改为调用InventoryPanelUI.SubmitInventorySlot，平时复用OpenItemMenu。菜单新增moveItemButton，On Click调用SelectMoveAction，保留已有来源下标与副本并设置_choosingInventorySlot；RebuildNavigation暂时把库存边缘通往其他区域的连接设为null。目标确认使用view.SourceIndex与_actionSlotIndex，先CloseItemActions恢复导航，再调用原MoveSlot，不重复验证库存状态。成功沿原事件刷新并保留目标显示位置；取消返回来源、不调用MoveSlot。装备卸下与快捷解绑菜单隐藏移动按钮。Content的GridLayoutGroup使用Flexible，格子尺寸保持200×180，每行排列尽可能多的完整格子。GetInventoryColumns按Content可用宽度计算列数，与Unity原生公式一致；LateUpdate仅在列数改变后完成布局并重建导航，保持当前焦点和窗口操作，不重新生成库存格。ScrollRect的Vertical Scrollbar Visibility使用Auto Hide，Viewport的Size Delta X固定为-17，避免Auto Hide And Expand Viewport在滚动条出现时缩窄库存、减少列数。Scroll View向右扩宽17，Size Delta X为17、Anchored Position X为8.5，左边界不动，补回滚动条预留的宽度，让当前窗口原本可容纳的7列保持不变；窗口改变大小后仍自动计算列数。

手柄返回：游戏暂停时，ReadInventoryRequests读取已有Circle按钮的按下，设置InventoryCloseRequested。输入辅助类继续保留CloseInventory，PlayerController.TryCloseInventory先取消操作窗口，没有窗口时才关闭背包；不另写暂停恢复或绕过现有快照。

手柄界面导航：复用SampleScene已有InputSystemUIInputModule与默认UI动作。InventoryItemDragUI继承Selectable，Bind配置背景颜色；RefreshInventory完成布局后调用RebuildNavigation，为库存网格与分类按钮设置明确的相邻目标；场景按钮数组和画面统一按全部、消耗品、装备、关键道具、材料、其他排列，按钮下标减1即分类编号，导航直接遍历数组，保留分类确认时的焦点，首次打开选中首格。OnSelect调用面板ScrollToInventorySlot，只在格子超出Viewport时移动Content。分类按钮仍由原生Button执行现有SelectCategory登记，焦点与当前筛选用不同亮度显示。关闭面板清理焦点，鼠标打开操作窗口清掉下层库存焦点、取消后选回；场景关闭背景点击取消焦点。第一批不接装备/快捷区、库存格确认、排序或完整窗口导航，不建立自己的方向计时器。

- InventoryToggleKey用于已确认的PS手柄Options，默认KeyCode.JoystickButton9；该默认值依据项目现有PS原生编号映射，实机识别仍需验证。源用GetKeyDown产生单帧开合请求，不修改Input设置；已有组件若保存None，玩家需在Inspector手动改为JoystickButton9，None仍可显式禁用该键。
- Triangle与D-pad规则沿用S2b-2；按住Triangle再新按R1（同帧也算）产生ToggleTwoHandRequest且RB=false。R1先按正常轻击，随后Triangle不撤回攻击、不补组合；尝试组合不补释放交互。
- 源用twoHandChordUsed记录成功组合，直到Triangle松开前不再进入随身包，已有模式退出；再次新按R1仍请求一次，按住R1不重复。Square独立输出主栏使用，最终动作优先级/实际使用留S6/S7，不能因同时记录而执行两种玩法。
- ToggleTwoHandRequest只能在背包关闭且角色状态允许时执行；源不访问背包，代理暂停时丢弃双手持，完整装备消费守卫留S6。两个输入源采集时写InventoryRequestsCapturedWhilePaused，代理不能同帧关闭背包后恢复暂停期旧动作。
- 输入源旧Cross跑跳滚/锁定不迁移；OnDisable取消旧交互、模式、随身包及新开合/双手持请求。Options实机识别和轴正负仍待玩家实测。

### 2.4 InputManager / InventoryInputBuffer —— 两个输入源请求与一次性快照（R1已拆分）

- R1：LateUpdate先ClearInventoryRequests，再调用普通InventoryInputBuffer.Capture，传入两个输入源、当前帧、暂停/输入允许/当帧清理状态；辅助类内部ReadInventoryRequests转换两个有效输入源的请求，位或合并去重、过滤并保存Frame与Requests。没有第二份代理快照。
- ClearOutput清普通动作、交互和PouchMode；代理不再复制快捷操作和双手持请求，它们只通过两个输入源合并快照传递。共享基类字段保留给输入源采集，PouchMode是持续状态，不进入快照。
- 辅助类FilterRequests先判断代理传入的gameplayResetThisFrame，若刚开关背包则仅保留开合；否则分三种：游戏暂停只保留开合；游戏未暂停但代理inputEnabled=false时另记录11个快捷意图（ToggleTwoHandRequest/InteractRequest仍拒绝）；正常时记录开合、11快捷、双手持及有效短按松开交互。后续玩法必须判断死亡/CG/背包，不能把所有输入锁都当攻击/翻滚缓冲。
- 原始源InventoryRequestsCapturedWhilePaused为true时，ReadInventoryRequests只读取该源开合；CopyActiveInput也清该源普通输出，防同帧恢复timeScale后把暂停期动作复制到下一帧。视角仍复制当前有效源，但开关背包当帧清零且不重新复制；旧设备切换/鼠标死区规则未改。
- 新增Input/InventoryInputSnapshot.cs：InventoryInputRequest是15种请求的Flags枚举；InventoryInputSnapshot是不可变Frame+Requests，HasRequest查询任一指定标记。它不是13个PI bool或物品库存，PouchMode不进快照。
- 当前枚举为OpenInventory（1 << 0，Tab/Options开合）和CloseInventory（1 << 1，Esc只关闭）。对应来源属性为InventoryOpenRequested和InventoryCloseRequested，聚合字段InventoryToggleRequest不变；Open枚举及属性仍表达Tab/Options开合，不是只打开。最新属性改名与编译回归见阶段任务§23。
- InputManager.TryConsumeInventorySnapshot(out snapshot)把领取时最新状态交给辅助类TryConsume；辅助类一次领取整批请求，随后内部引用清空；采集帧或下一帧可领，之后过期、下一次LateUpdate替换、失活时拒绝。领取时再次按当前暂停/输入状态过滤，防先采集后打开背包。同一请求不得再从兼容PI bool重复消费。
- DiscardInventorySnapshot由InputManager在背包改变可见状态或组件停用时清理快照；PlayerController也会在背包本帧刚改变可见状态时丢弃重复请求。道具动作缓冲已按用户要求取消，没有待执行的道具队列。
- 快照保留UseQuickbarCurrent意图，不伪造主栏槽下标；未来S7依据选中格解析为QuickUseRequest，随身包1–6对应0起始下标0–5。输入层不调用Use/换装/扣量，快照不是跨帧动作缓冲队列。
- 输入辅助类保留同一帧的不同方向和两个输入源的不同请求，由PlayerController.ProcessInventoryInput判断优先级。交互字段来自已判断为短按的松开请求，不在原始E/Triangle按下时提前拾取；PlayerController仍读取当前输入源转发的PlayerInputInterface.InteractRequest，通过继承的InvokeInteraction执行OnAction，不从快照重复执行交互。
- 验证分层：独立编译、离线回归、Unity Play与实体按键分别记录；输入验证证据见阶段任务§20–24，开合验证见§26–28。真实Use、装备和死亡或CG缓冲在相应玩法阶段验收。

### 2.5 `PlayerController.cs` —— 统一领取快照并分发玩家操作

2026-10-10控制器拆分后，本节的玩家操作位于PlayerController。ActorController保留运动、动画回调和公共virtual入口；管理器通过基类引用调用时，会执行PlayerController的覆盖方法。拆分没有改变原请求顺序或玩法规则，详见[第一批学习文档](../../敌人AI系统/第一批/学习/角色控制器_拆分第一批_分节学习.md)。

- S4a现状：玩家Update先ProcessInventoryInput统一领取快照/开合，背包已开或本帧改变则返回；其余情况下才走原UpdateLockOn → UpdateCombatActions → PlayerInputInterface.InteractRequest/OnAction链。原行号是实施前线索，当前以实际方法为准。
- S5b前插入的攻击输入修复：攻击开始不再关闭PI.inputEnabled，后续轻攻击和方向输入保留；ActorController.IsInAttackState直接检查当前及过渡目标AttackTagL/R，限制普通走路、跳跃、翻滚、扳机动作、防御及交互。同帧刚提交轻攻击时Update不分发交互，DoAction也共用攻击守卫。攻击状态不等于inputEnabled=false；后续装备和道具消费必须检查实际状态，不能只依赖输入关闭。原ResetTrigger事件、过渡及攻击位移代码不改，不新增连段缓冲；进度与验证见阶段任务§39。
- S4a先在玩家分支统一调用TryConsumeInventorySnapshot，每帧领取一次整批请求，并在UpdateLockOn / UpdateCombatActions / OnAction **之前**处理背包开合。此路径不再读取兼容的背包开合bool；后续S6/S7沿用同一入口分发，不让各系统分别领取同一批快照。
- S4a已检查生产调用位置并删除InputManager开合重复转发；保留KeyboardInput/PSInput的原始采集字段。由于输入源与代理共用PlayerInputInterface，不直接删除仍被输入源使用的基类字段。现有PlayerInputInterface.InteractRequest消费暂时保留，实际交互迁移时再替换，移动/视角持续输入不迁移到快照。
- 开合与后续消费顺序：
  1. **先处理开合**：已打开背包时允许关闭；关闭成功的本帧停止玩家动作处理、丢弃快捷快照（不保存待执行动作），不消费暂停期间残留输入。关闭后下一次正常复制才恢复完整输入。关闭路径不能被 inputEnabled=false 挡住。
  2. **开启守卫**：PlayerController.CanOpenInventory要求角色存活、组件与引用有效、普通输入允许、没有外部暂停、没有移动锁、本帧没有jump/roll请求、Animator Lock为false，且Timeline没有播放。Animator必须处于地面Ground状态，不能正在过渡到非Ground状态；不使用未接通的IsFall。成功打开背包后，ProcessInventoryInput停止本帧后续战斗、交互和移动，ResetGameplayForInventory立即清位移、输入与快照，不依赖稍后的LateUpdate。
  3. **已打开背包分支**：只允许有效UI操作和背包关闭，不接受双手持；S6不提供背包内双手持菜单。角色控制器开关闭背包同帧应停止普通动作并DiscardInventorySnapshot，不能依赖稍后LateUpdate清值。
  - **双手持消费（S6c，仅背包关闭后）**：ProcessInventoryInput从同一快照处理ToggleTwoHand，调用管理器转交的装备入口；装备辅助类复用CanOpenInventory的正常地面、死亡、暂停及动作锁限制。out参数twoHandRequested使本帧跳过轻攻击、弹反和交互，成功失败都不缓冲；背包开合仍优先，移动及跳跃/翻滚保持原流程。快捷使用已在S7沿同一份快照接入，处理顺序见下一项。
  4. **正常态快捷仲裁（S7）**：从 §2.4 的一次性快照读取请求，复用S4a统一领取入口。2026-10-09用户取消S7c动作缓冲：本帧请求攻击/跳跃/翻滚或正在动作中时，不使用道具，直接丢弃请求；恢复后需要重新按键。其它禁止使用状态同样不保存请求，没有待执行队列，也不新增队列清理。
- S4a已新增ActorController的ActorManager缓存，ActorManager.inventoryManager及仅Player的Bind已接通。ActorController不在Awake读取尚未初始化的背包字段，InventoryManager不在Awake假设反向引用已就绪；两种Awake顺序有离线证据，原生绑定已验证。

### 2.6 `ActorManager.cs` —— 绑定 InventoryManager + DoAction 优先级重构

- **已实现 A｜字段（S4a）**：ActorManager.inventoryManager位于当前第14行。
- **已实现 B｜Awake绑定（S4a）**：WeaponManager绑定之后，仅Player按Bind流程把InventoryManager绑定到model并设置反向引用。模型挂载是当前项目的Bind约定，不是Unity要求所有背包组件都挂视觉模型。
- **改动 C｜DoAction 优先级分流（F1 的修复）**：实施前只看overlapEvents[0]，进入顺序决定行为；旧证据为【ActorManager.cs:48-111】及【ActorManager.cs:55】，不作为当前行号。完整S5目标如下：
- **当前实施边界（S5a/S5b及攻击输入修复）**：上述首元素描述是实施前背景。InteractionManager.FindHighestPriorityEvent已实现四类有效目标与优先级；前三类同类保持列表顺序，Pickup从角色根物体位置比较距离平方，同距离保持列表顺序，未绑定角色时使用Sensor位置。ActorManager.DoAction保留原订阅、背包/攻击/Timeline守卫及三类成功流程；Pickup直接AddItem，不播放Timeline、不校验朝向，失败不执行其他目标。EventCasterManager的pickupItem和pickupCount已接，当前代码及离线验证完成，光点预制体配置和Unity运行待用户完成，见阶段任务§40。
  1. 保留未播放 Timeline 与事件 Active 闸门【ActorManager.cs:56】；背包打开时拒绝 InteractRequest 分发。扫描前排除 null、已失活、Active=false 的残留事件；StabFront 需要有效 actorManager，OpenBox/LeverUp 需要有效 interactiveObjectController，角色型宝箱/拉杆不作为已支持能力，无效目标跳过。
  2. 按 `StabFront > OpenBox > LeverUp > Pickup` 扫描；前三类取同类首个有效事件，选中后保持原分支朝向/位置校验与失败行为，不因90°校验失败改成拾取。Pickup 取同类最近有效事件，同距离维持列表顺序。
  3. 当前DoAction已在LeverUp后实现Pickup；旧【ActorManager.cs:87-108】只作实施前线索。短按松开InteractRequest仍走原OnAction，不按原始E/Triangle按下即拾取、不新增PI.pickup。选择阶段检查物品存在、编号非空、maxStack>0、count>0；同编号定义冲突由AddItem继续拒绝。拾取分支还要求玩家背包、角色及输入代理启用、普通输入允许、未死亡、未外部暂停、Animator存在且未Lock，共享守卫继续拒绝背包打开/开关本帧、攻击及Timeline。直接调用AddItem，返回0时保留事件、列表和物体；成功后设置Active=false，从当前列表移除并隐藏事件所在GameObject及子物体，不依赖OnTriggerExit。删除为假设监听者重复拾取、改绑或销毁物体所写的临时状态和恢复流程；AddItem当前全部加入或返回0。输入暂停/切换规则不改，不新增跨帧拾取缓冲。
  4. 前三分支的有效目标行为保持：StabFront 不校验朝向，OpenBox/LeverUp 校验90°并按既有方式对齐；继续保持开箱/拉杆成功后 Active=false。复用现有 Timeline 名称和重载，不增加角色型交互能力（AC-INT-02/03回归）。
  - 分发入口仍是 `actorController.OnAction` 订阅【ActorManager.cs:45】——不加新订阅（PRD §6.1）。

### 2.7 `EventCasterManager.cs` —— 拾取光点字段（Q-18 默认）

- 当前已新增pickupItem（ItemData）与pickupCount（默认1、Min(1)）；运行时仍拒绝非正数，Min仅是Inspector提示。EventName设为Pickup，不要求ActorManager或InteractiveObjectController目标引用；offset只用于原开箱/拉杆。复用Active暂时阻止添加期间重入，失败恢复，成功关闭及显式列表清理见§2.6。Collider和EventCasterManager必须在同一个拾取根物体，视觉模型放在该物体下，配置步骤见[S5b学习页](../学习/背包系统_S5b_分节学习.md)；本批不自动创建Prefab或修改场景。

### 2.8 `CameraController.cs` —— 保持现状，取消S3迁移

- 最新2026-10-03用户确认：开背包期间不需要转镜头，世界和镜头一起暂停。原S3取消，不把相机改成不受时间缩放影响的更新；保留阶段编号，后续直接讨论S4a方案。
- 当前 `FixedUpdate` 包含自由视角旋转、锁定转向、主相机位置与LookAt，使用 `Time.fixedDeltaTime`；这些职责和CameraHandle/CameraPosition层级均保持现状，`timeScale=0` 时停止更新。
- 输入代理现有CopyCameraInput仍可保留视角数值，但这不表示暂停时镜头会转动；不删除开箱/拉杆期间已有的视角通路，也不撤回交互键使用真实时间计时的输入规则。
- S4验证AC-PA-03：背包内鼠标/右摇杆不能转镜头，关闭后正常恢复且不补转；AC-INT-07/08验证有效目标锁定状态在开关背包后连续，不要求暂停期间跟随目标转向。实际结果与设备验证范围统一见阶段任务§26–28。

### 2.9 `WeaponManager.cs` —— 换武器 API、空手兼容与事件

- **当前S6a-2**：保留前置碰撞体保护；新增GetWeaponData、internal TryInitializeWeapons/TryReplaceWeapon/NotifyWeaponChanged，以及OnWeaponChanged。只由InventoryEquipment协调正式库存换装，低层UnloadWeapon不作为UI卸下入口。
- **武器事件**：OnWeaponChanged携带L/R、旧WeaponData、新WeaponData。库存和装备记录全部提交后才调用NotifyWeaponChanged，不在工厂创建或旧模型卸下过程中提前发送；使用普通事件调用，不逐个捕获监听方法的异常。
- **模型流程**：TryReplaceWeapon先用同一个工厂的世界位置重载准备新模型，准备失败保留旧模型；成功后立即隐藏并关闭旧伤害，再销毁旧模型、挂新模型并关闭新伤害。item=null表示卸下，不额外增加两个含重复代码的模型接口。
  - **空手连带改动**：ActorController拒绝没有对应WeaponData的轻攻击；玩家登记装备后，盾不能使用现有剑的轻攻击动作。左手类型同步leftIsShield，换装立即清防御与弹反残留，GetAtk缺少武器/角色引用返回0，TryDamage拒绝已清空武器数据的来源。保留已有左手武器轻击，不新增左手武器防御、右盾攻击/防御/双手持或战技；A12未决部分仍待确认和原生验证。
  - **单向武器事件流**：InventoryManager 事务调用换武器 API；仅在数据和场景一致、操作成功后，WeaponManager 广播 → 武器槽 UI 刷新。背包变化仍通知背包/HUD，装备变化仍通知防具、负重和双持摘要，但这些订阅者不能再刷新武器显示。失败不广播成功状态。
- 重量读取EquipmentData.weight；ATK继续现有WeaponData/工厂/JSON【WeaponFactory.cs:24-51】，PRD已技术对齐，无需为重量新增WeaponData字段。
- **双手槽兼容任务（S6）**：手部装备按side实例化，不以“盾=左”决定槽位；核对左右挂点、武器/盾资产姿态、工厂资源与JSON有效性，缺数据时显式失败并回滚。当前工厂支持L/R参数不证明盾换手后的动作已可用；按A12分别记录装备数据成功与战斗待确认，不能虚报整阶段完成。

### 2.10 `GameManager.cs` —— 工厂初始化与初始装备登记

- **资源检查**：保留S6a-1的只读菜单；用户已反馈四个True和MissingWeapon_Test=False，仅确认资源检查，不代替创建/姿态验证。
- **工厂使用**：Start创建一份DataBase/WeaponFactory，作为初始化参数交给装备辅助类保存。不新增GameManager.CreateWeapon转发层，不通过全局单例绕回工厂。
- **初始登记**：公开序列化initialLeftHand/initialRightHand，SampleScene绑定Shield_Test/LongSword_Test。Start通过internal InitializeEquipment登记；现有左盾补WeaponData/Weapon标签并保持姿态，空右手才创建Sword。两只手准备完成后登记记录并通知，背包仍关闭且不产生库存副本；不重复初始化。
- **调试入口**：GameManager旧Sword/Falchion/Mace/Destroy OnGUI已移除；InventoryDebugger.EquipTestItem/UnequipTestItem调用背包正式入口，必须打开背包。当前只用已有剑/盾资产验证，不为了保留旧按钮而额外生成测试物品；Falchion/Mace仍可由有效EquipmentData配置引用。

### 2.11 `StabPlayableClip.cs` / `StabPlayableBehaviour.cs` —— 宝箱入包（Q-19 默认）

2026-10-09修正与审查：用户的OpenBox奖励Clip已正确配置原素瓶×1。CreatePlayable必须在解析rewardItem后，显式执行`clone.rewardCount = rewardCount`和`clone.isRewardClip = isRewardClip`；ScriptPlayable.Create只复制template，不会读取Clip自己的这两个字段，漏赋值的问题已修复。当前发奖依赖OnBehaviourPause，没有额外判断末尾时间；人工暂停、停止和跳转的保护仍未实现，不能把下述原规划验收写成已通过。另发现StateManager.Update缓存无敌状态导致的开箱开始时序风险，尚未修改受击逻辑，见阶段任务§57。

- **现状边界**：Clip在【StabPlayableClip.cs:20】持有第二个ExposedReference，CreatePlayable【StabPlayableClip.cs:30-44】将解析结果写入运行时clone。Behaviour【StabPlayableBehaviour.cs:30-35】对角色/交互物体分别设Animator Lock；【StabPlayableBehaviour.cs:37-41】负责解锁，不是宝箱专属。拉杆同样绑定交互物体（【DirectorManager.cs:335-350】）。OpenBox的Box Script玩家引用为null（【DirectorManager.cs:285-286】），不能在该Behaviour通过actorManager给玩家入包。
- **计划新增Clip契约**：rewardItem（ExposedReference<ItemData>）、rewardCount（默认1）、奖励事件名/奖励末尾标识；CreatePlayable解析并写入clone，同时取得本次播放的完成判定上下文。字段未解析成功时不发奖。模板普通字段与运行时clone区分，不能只修改template却漏给clone。
- **奖励执行点**：指定OpenBox的 Player Script 最末奖励Clip（现有资产玩家轨道2秒、Box Script轨道1.64秒，不把Box Script退出当整个开箱结束）。只在该OpenBox奖励末尾、自然播放完成、玩家InventoryManager有效、item有效且count>0时执行一次AddItem；解锁逻辑保持原样。运行时记录已发奖状态，避免重复Evaluate/回调重入；提前Pause/Stop、Seek/Evaluate、其它事件或未完成播放不发奖，不能仅凭OnBehaviourPause被调用就入包。S9验证正常末尾、提前停止、手动Evaluate、重复回调及暂停恢复。
- **DirectorManager绑定**【DirectorManager.cs:244-306】：保留两个PlayTimeline重载签名与Box Script原有锁定引用。在Player Script循环中绑定attacker【DirectorManager.cs:257-270】；只给指定末尾Clip设置OpenBox奖励资格，并在CreatePlayable前绑定奖励引用。奖励值来源是持久化OpenBox模板Clip上配置的ItemData资产（rewardItem.defaultValue）和rewardCount，先保留资产值，再生成exposedName并设置ReferenceValue；不能只生成GUID却没有物品值。处决/拉杆副本不设置奖励资格。
- **资产任务（S9）**：编辑Project中的OpenBox模板资产，给指定Player Script末尾Clip配置奖励资产与数量、核对Clip覆盖的终点；运行时Instantiate出的副本不能作为持久化编辑对象。当前仅规划一组item/count，不新增奖励表或随机掉落功能。玩家接收方来自既有attacker绑定，不改变Box Script的null角色引用。
- **2026-10-09实现简化**：用户拍板开箱/拉杆/处决统一"Timeline播放期间无敌"（扩展StateManager.IsInvincible为`IsRoll || IsBackJump || directorManager.IsPlaying()`），敌人无法打断Timeline，自然完成判定简化为OnBehaviourPause触发即发奖，删除原_reachedEnd/PrepareFrame判定，保留_rewarded防重入。奖励物品原素瓶×1。StabPlayableClip/Behaviour加rewardItem/rewardCount/isRewardClip及_rewarded；DirectorManager开箱分支对isRewardClip绑定奖励引用（defaultValue用as ItemData强转），两重载签名不改。代码编译通过，资产配置与Unity实测待用户，见阶段任务§55。

---

## 3. 四条主数据流

> 以下混合当前与规划调用链：S1库存API、S2一次性快照、S4开合/列表及S5拾取代码已存在；拾取物Prefab配置与Unity运行待用户完成，装备、实际Use、动作缓冲和宝箱奖励仍为规划。输入链固有一帧延迟（F5）不改，不能把整幅图当作已经跑通。

### 3.1 拾取

```
[帧 N]   KeyboardInput/PSInput.ReadInventoryRequests短按松开输出有效InteractRequest（S2b-2）
         长按模式/方向组合不补交互；△+R1输入仲裁已在S2b-3实现，实际持械留S6，Circle迁移后续
[帧 N]   InputManager.LateUpdate → CopyActiveInput复制InteractRequest（当前实现）
[此前]   PickupBeacon(Collider+EventCasterManager{EventName="Pickup",
         pickupItem=X}) ←玩家 Sensor 进入
         → InteractionManager.OnTriggerEnter → overlapEvents.Add（当前方法；旧行号不作依据）
[帧 N+1] PlayerController.Update → 先ProcessInventoryInput，再锁定/战斗判断；可交互时调用继承的InvokeInteraction执行OnAction
         → ActorManager.DoAction()                                    【ActorManager.cs:48】
           优先级扫描：StabFront > OpenBox > LeverUp > Pickup（§2.6-C）
           → Pickup需要已仲裁的单次交互请求；选择最近有效光点，打开背包/攻击/输入锁定时拒绝（S5b代码已接）
         → InventoryManager.AddItem(evt.pickupItem, evt.pickupCount)
           （堆叠优先→开新格；触发 OnInventoryChanged）
         → 加入失败保留原事件；成功后设置Active=false → 从重叠列表移除 → 事件物体及其子物体隐藏
[帧 N+1] 当前背包面板隐藏时没有监听；下次打开读取最新库存并重建列表
         （面板启用时的自动刷新已接S4b-3；QuickbarHUD已由S7a实现，监听同一个库存事件刷新数量）
```

### 3.2 装备（拖拽，全程 timeScale=0）

```
[背包打开态] InventoryItemDragUI.OnBeginDrag/OnDrag（Unity回调）
         → InventoryPanelUI.BeginItemDrag/UpdateItemDrag（半透明格子副本显示名称和图标，不挡鼠标）
         → 拖到 EquipmentSlotUI 上释放 → EquipmentSlotUI.OnDrop（Unity回调）
         → InventoryPanelUI.OnItemDroppedToEquip(source, slotId)
              → 读取格子保存的库存下标和装备定义，清理预览
              → 错误部位或换装失败原因显示在面板EquipmentFeedback
         → InventoryManager.TryEquip(sourceSlotIndex,slotType,item)  空位置与替换共用入口
              ├─ 校验EquipmentData允许目标槽：武器/盾牌均允许左右手，防具按部位（不匹配→UI提示，AC-EQ-04）
              ├─ InventoryEquipment → InventoryStorage.TryExchangeEquipment指定格转移
              │    └─ 先准备返还格/空间；WeaponManager.TryReplaceWeapon准备新模型成功才卸旧模型
              ├─ 提交装备记录和库存：源格移除，旧装备作为新格放入普通区最前；无限容量不因满拒绝
              ├─ OnInventoryChanged → 面板重建库存列表，返还的旧装备可以再次拖拽
              └─ NotifyWeaponChanged后，OnEquipmentChanged → RefreshEquipment刷新七个固定位置
                   背包装备图标使用OnEquipmentChanged，不重复订阅模型使用的OnWeaponChanged
```

卸下：EquipmentSlotUI右键，或左键拖回库存可见区域后松开 → InventoryPanelUI.UnequipEquipment → TryUnequip → 背包接纳旧装备、同步场景与UI。EndEquippedDrag用RectangleContainsScreenPoint检查scrollRect.viewport，其他区域取消；返还普通区最前，不由落点决定下标。两种方式共用卸下和拖拽预览代码，不新增库存转移逻辑。空手状态必须满足§2.9连带兼容。

双手持：InventoryEquipment.ToggleTwoHand要求右手为Weapon且角色能正常地面操作，调用WeaponManager.ChangeDualHands切换。WeaponManager.IsTwoHanded保存实际状态，左手挂点隐藏/恢复，左手装备记录和WeaponData始终保留，不另存一份左手装备。动画复用ActorManager.ChangeDualHands；双手持时leftIsShield=false，左手攻击和伤害碰撞停用。库存和装备重量不变，不发送数据变化事件。左右手换装或卸下成功后，已有UpdateHandState恢复单手并更新左手盾牌类型；准备失败不改变持握。右手盾双手持及新盾牌动作不实现。

### 3.3 使用（快捷栏，游戏未暂停）

S7b已实现主栏与随身包前四格实际使用。输入源采集主栏请求时要求!PouchMode，长按E/△进入随身包模式后，F/□不使用任何物品；松开修饰键后需要重新按F/□。

PlayerController.ProcessInventoryInput领取一次快照，依次处理背包开合、双手持、普通↓轮换、随身包使用、主栏使用。↓与主栏使用同帧只切换。随身包多个方向同帧时不使用任何物品；随身包请求优先于主栏，使用失败也不改用主栏。

2026-10-09用户取消S7c道具动作缓冲：攻击、翻滚、死亡、过场、背包打开或其他受限状态不能使用时，请求直接丢弃；恢复后重新按键，不保存请求或新增队列清理。

```text
已有快照 → ProcessInventoryInput
  → UseQuickbarSlot(CurrentQuickbarIndex) 或 UsePouchSlot(0到3)
    → UseItem：检查角色状态、消耗品类型和真实数量
      → ConsumableData.Use：原素瓶执行ChangeHP
      → 原RemoveItem扣除一个，OnInventoryChanged刷新各绑定数量
```

空绑定不执行效果；零库存执行OnItemDepleted，由HUD在共用bindingFeedback文本显示“物品已用完”，保留绑定和数量0。效果抛出异常时记录错误，不扣库存；正常返回后扣一个，满血仍扣一次。主栏标题保持位置编号，选择或库存刷新后清除提示。没有新增喝药动画。

随身包只允许消耗品，后两格菜单使用方式仍待确认；不添加关键道具、Other或坐骑的占位使用。

### 3.4 暂停时序（开/关背包）

```
[帧 N]   玩家按 Tab/Options → 原始输入源Update产生开合请求
[帧 N]   InputManager.LateUpdate → 合并两个输入源 → 保存一次性快照
[帧 N+1] PlayerController.Update → 统一领取帧N快照，仅领取一次
         → 先处理OpenInventory（Tab/Options开合）或CloseInventory（Esc只关闭）
         → 完整开启守卫通过（§2.5）后调用InventoryManager打开入口
           1. 保存原时间缩放、输入开关和鼠标状态，Time.timeScale = 0
           2. PI.inputEnabled = false（只改代理；原始输入源继续采集关闭请求）
           3. 更新IsOpen与开合帧号，立即清角色旧动作/位移、代理视角与快照
           4. 显示面板，解锁并显示鼠标，发布打开事件；滚动重置留S4b
         → 丢弃同批其他请求及待领取快照，本帧停止普通动作
[暂停期间] CameraController.FixedUpdate不执行，镜头保持静止
           敌人Animator/物理与已播Director采用scaled更新配置（S4核查）
           InputManager.LateUpdate → 清普通动作/模式/双手持
           → 合并两个输入源新鲜开合请求，快照仅保留开合
           → CopyCameraInput仍可复制数值，但不驱动暂停镜头
[帧 M]   玩家按Tab/Options/Esc → 原始输入源Update采集
         → InputManager.LateUpdate保存关闭相关快照
[帧 M+1] PlayerController.Update统一领取快照，IsOpen==true时允许关闭
         → InventoryManager关闭入口
           1. panel.SetActive(false)
           2. 更新IsOpen与开合帧号，立即清角色旧动作/视角与快照
           3. 恢复原时间/鼠标；存活时恢复原输入，死亡时不启用输入，发布关闭事件
         → 丢弃同批其他请求及待领取快照，本帧不执行残留动作
[帧 M+1] InputManager.LateUpdate因gameplayResetFrame为当前帧，继续清动作/视角
[后续帧] 原始输入源正常采集，代理恢复复制；角色按原输入链读取，恢复控制
         不补执行暂停期间的旧动作，不补转旧视角
```

暂停期间：打开背包成功本帧由动作仲裁停止新战斗/Timeline，后续PI输出由ClearOutput清零；DoAction另有IsOpen守卫，不能仅靠LateUpdate清零阻止同帧新Timeline。已播Timeline冻结依赖Director的scaled更新配置，不依赖Lock方法直接关输入。死亡早退位于PlayerController.Update，背包请求处理在死亡早退之前，S4验证正常状态、进入状态过渡帧、外部暂停CG、打开背包+InteractRequest、打开背包+攻击/跳跃/翻滚、跨设备关闭及关闭残留输入。S4b规划的滚动重置等待下一渲染帧，不能在timeScale=0时等待scaled秒数或FixedUpdate。

---

## 4. 实现顺序（每期结束可编译可运行）

| 阶段 | 内容 | 交付可验证物 | 依赖 |
| --- | --- | --- | --- |
| **S1 数据层核心** | §1.1 数据类型（含QuickUseRequest/栏类型、EstusFlaskData）+ InventoryManager字段/事件/AddItem/RemoveItem/归零删格与整理；归零清绑定已取消，不新增快捷绑定存储；Debugger只开放已完成的数据入口；测试资产只用具体子类，原素瓶/长剑/钥匙/材料分别验证数据 | 编译并运行数据回归；堆叠、拆格、移除、无限新增格、排序和事件；不调用尚未存在的Open/装备/快捷方法 | 无 |
| **S2 输入层扩展** | 源方向与长短按、可配置Options与△+R1组合、两个输入源开合及一次性快照；暂停仅开合 | 独立编译、输入边沿与快照回归；另做Options实机适配和真实输入检查，不将输入请求等同Open、Use或换装 | S1；未定物理与最终使用仲裁不自动拍板 |
| **S3 相机迁移（取消）** | 用户取消暂停转镜头，§2.8保持当前相机逻辑；编号保留不重排 | 不实施，不标为已完成；镜头冻结/恢复在S4验证 | 不再是S4前置 |
| **S4 背包开合与绑定** | S4a玩家绑定、统一快照开合与守卫、面板及暂停恢复；S4b按单格、真实列表与滚动、库存事件刷新分批接入 | 独立编译与开合回归；正式面板配置、列表与滚动、PA/ED/INT、实体设备及学习分别记录结果，不标整阶段提前完成 | S1、S2 |
| **S5 拾取与优先级** | §2.6-C + §2.7；最近Pickup、有效短按松开请求、IsOpen拒绝、Active关闭/残留清理、无效目标处理；场景预放光点，不新增死亡掉落 | IN-01/03/04/05/06；短按一次拾取，长按随身包不拾取；最近目标、处决/开箱/拉杆朝向/Active回归；PA-07 N/A | S4（传递依赖S1/S2） |
| **S6 装备系统** | 左右手武器/盾牌槽兼容、装备事务/初始登记/空手保护/单向事件；背包关闭后R/△+R1切右手单/双手持，左手停用/恢复；背包内双手持菜单取消。持械动作见A12 | EQ-01..05、左右手剑/盾、失败回滚、重量不漏/不重复；背包暂停拒绝且退出不补切换；死亡复活/持械动作待验 | S4；A12持械动作仍有未决项 |
| **S7 快捷栏/随身包** | 两栏绑定API/UI/HUD；↓切主栏选中格、F/□使用当前格；长按E/△方向直用随身包前4格。Estus实际Use/扣减、零库存保留绑定；动作缓冲取消 | QB-01..06、PO-02/03、ED-06/08/09；↓不能使用、模式方向不能普通切换；剩余2格菜单方式先确认。PO-01坐骑N/A | S2、S6；A13剩余规则待确认 |
| **S8 重量与实际档位行为** | 全部装备含任一手盾、防具/护符及双手持临时停用左手计重；30/70/100含端点；轻/中/重实际翻滚参数/动画；轻档距离/无敌帧；超重禁跑/禁滚/慢走；无体力效果任务 | WT-01..08逐条；29.9/30.0/69.9/70.0/100.0/100.1边界，换装即时重算；WT-03只验重翻滚，不要求体力系统 | S6 |
| **S9 Timeline 入包** | §2.11的Player Script末尾奖励、玩家与物品绑定、自然完成/一次性保护；编辑持久化OpenBox模板资产并核对终点 | INT-01一次性奖励；INT-02/03不入包；提前停止/Evaluate/Seek不发奖、暂停恢复后完成仅发一次 | S5（传递依赖S1/S4） |
| **S10 边界回归** | Tooltip、拖拽/锁定整理、丢弃确认及弹窗Esc仲裁；系统空Tab与物品分类/快捷编辑逻辑接口；逐项AC回归并报告未决项 | 每条AC有独立结果和证据；不能把占位/范围未决项标通过；IN-02b/PO-01/PA-07标N/A；其余未决项保留真实状态 | S7、S8、S9（传递覆盖S1-S6） |

直接依赖：`S1 → S2`；`S1/S2 → S4`；`S4 → S5/S6`；`S2/S6 → S7`；`S6 → S8`；`S5 → S9`；`S7/S8/S9 → S10`。S3已取消，不再作为前置；S2使用S1类型和Debugger。每期只新增/订阅已在本期或前期完成的API，不以未知骨架替代依赖清单；未决子任务不阻止其它已明确的子任务，但该阶段相应验收不得宣称全通过。

### 4.1 实际执行按小批次暂停学习

用户已要求每阶段代码写完后先学习，不连续开发。本表的S1–S10是功能里程碑，不是一次实现的批量授权。具体功能、验证及学习任务见[背包系统_阶段开发任务.md](背包系统_阶段开发任务.md)，执行方式见[背包系统_实现提示词.md](背包系统_实现提示词.md)。

| 主阶段 | 小批次顺序 |
| --- | --- |
| S1 | S1a物品/格子 → S1b具体资产/请求类型 → S1c添加/堆叠 → S1d扣除/整理 |
| S2 | S2a旧键盘/字段 → S2b两个输入源方向/长按组合（先修订契约，必要时进一步拆批） → S2c暂停复制/快照 |
| S3 | 已取消：开背包时镜头也暂停，不实施相机迁移 |
| S4 | S4a绑定/空面板开合 → S4b-1单格显示 → S4b-2真实列表/滚动 → S4b-3事件刷新 |
| S5 | S5a优先级 → S5b光点入包 |
| S6 | S6a前置空手保护 → S6a-1资源检查 → S6a-2装备操作与初始登记 → S6b-1装备显示 → S6b-2拖拽装备 → S6b-3右键及拖回卸下 → S6c单/双手持握 → S6d持械回归；各批状态见阶段任务 |
| S7 | S7a绑定/HUD → S7b实际Use；S7c动作缓冲已于2026-10-09取消 |
| S8 | S8a计重/UI → S8b实际档位行为 |
| S9 | S9奖励数据/玩家绑定/一次发奖 |
| S10 | S10aTooltip/分类 → S10b整理/丢弃 → S10c全量回归 |

每小批：先方案并等批准 → 本批实现/验证 → 真实代码导读/小练习 → 停下等用户验证与学习确认；用户明确继续才开下一批方案。拆批清单建立时全部未开始，最新实际进度见阶段开发任务，不在文档规划时顺便实现。技术上可独立的分支不自动并行，默认按S1到S10学习。

每批仍须可编译可验证，不能为了拆小让数据/场景事务不同步，也不提前调用后期API。S6a/S9若工作量仍大，先提出保持闭环的进一步拆批再批准。S4b提前建立只读显示是本次学习任务调整，S6仅追加交互，不重复新建格子UI。

“已验证待学习”与“已完成”分开记录：必要验证完成且用户确认学完并继续后，小批才标已完成；未验证和待决策不能因学习确认标通过。全部必要小批完成才标主阶段完成。

---

S4b学习拆批：S4b-1显示单格并提供临时预览；S4b-2在打开时生成真实列表、格子下标、空库存提示并重置滚动；S4b-3接库存变化事件。格子预制体和布局由用户手动配置。S4收尾只补场景装备占位、两列布局和空库存提示，不接装备或格子交互。具体交付与确认状态统一见阶段任务首页及§32–37。

### 4.2 库存与输入的职责边界

输入职责：InventoryInputBuffer负责请求转换、合并、过滤和一次性快照；InputManager负责设备选择、持续输入与同帧清理，公共领取和丢弃入口供PlayerController使用。库存职责：InventoryStorage保存唯一库存、当前排列、修改保护和数据事件；InventoryManager负责玩家绑定、面板开合及暂停恢复，六个库存方法与事件订阅直接转交，不依赖Awake或Bind初始化库存。

拆分交付、验证证据及用户确认见阶段任务§29–31；当前API和调用关系见[脚本架构文档](../背包系统_脚本架构文档.md)。

## 5. AC 追溯表（PRD §5共58个编号，55个当前适用）

| AC | 实现步骤（阶段-改动点） | 测试方式（§6 分类） |
| --- | --- | --- |
| AC-IN-01 | S5 §2.6-C 分支 + S1 AddItem + S4 UI | 手测 |
| AC-IN-02a | S1 无限容量（List 动态增长） | 数据回归：超过30种/不可堆叠物品验证继续开新格，不把31个同类堆叠数量误当31格 |
| AC-IN-02b | **N/A：Q-04已定无限，有限容量条件不适用** | 不计当前适用项，不是实现阻塞 |
| AC-IN-03 | S1 AddItem 堆叠（先堆叠后开新格） | 数据回归 |
| AC-IN-04 | S1 同上（跨 maxStack 拆格） | 数据回归 |
| AC-IN-05 | S5 §2.6-C优先级扫描、有效目标与最近Pickup | 数据回归（构造overlap列表）+手测 |
| AC-IN-06 | S4同帧打开背包/InteractRequest仲裁 + S5 §2.6-C IsOpen拒绝Pickup，后续ClearOutput清InteractRequest | 手测（包含同帧及保持按住） |
| AC-OUT-01 | S10 TryDrop库存装备数量1，确认后先生成可拾回Pickup再清该格；复用已有拾取入口 | 确认窗及实际丢弃/拾回手测 |
| AC-OUT-01b | S10 TryDrop消耗品数量5，丢弃1后剩4，格保留 | 数据回归+确认窗手测 |
| AC-OUT-02 | S10 TryDrop关键道具拒绝（KeyItemData判定） | 数据回归+菜单拒绝提示手测 |
| AC-OUT-03 | S10 确认窗 Esc 取消 | 手测 |
| AC-EQ-01 | S6 TryEquip + §2.9 TryReplaceWeapon | 高成本联调（Timeline 外全套） |
| AC-EQ-02 | S6 TryUnequip + §2.9空手连带改动 + §2.10初始装备登记 | 手测（空手、受击/死亡/动画事件） |
| AC-EQ-03 | S6 TryEquip替换分支原子性（先校验/准备新模型，成功才移除旧模型） | 数据回归+场景失败保护手测 |
| AC-EQ-04 | S6可装备槽集合兼容校验，左右手各接受武器/盾牌；防具部位不匹配拒绝 | 数据回归+手测（左剑/左盾/右剑/右盾均可装，不能仅测左盾右剑） |
| AC-EQ-05 | S6仅背包关闭后切换右手单/双手持，左手武器/盾牌停用恢复、重量不变；R/△+R1输入已接 | 入/退双手持，组合不交互/轻击；背包暂停拒绝且不重放，实际装备守卫待S6 |
| AC-EQ-06 | 现有Die【ActorManager.cs:199-210】未清装备；S6新增流程也不得清装备；复活后保留须定位实际复活流程再验，不从Die直接推导已满足 | 高成本联调；复活流程未找到时明确标待验证 |
| AC-QB-01 | S7 UseQuickbarSlot 全链（含满血仍扣减断言） | 手测 |
| AC-QB-02 | S7 类型兜底静默 | 数据回归 |
| AC-QB-03 | S7 库存归零保留绑定/显示0、使用拒绝；重新获得后原绑定恢复可用（主栏/随身包） | 数据回归 + HUD/实际Use手测 |
| AC-QB-04 | S7使用守卫拒绝动作中的道具请求，不缓冲；动作结束后重新按键 | 动作中按键及结束后不补用手测 |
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
| AC-PA-03 | S4暂停期间镜头静止、关闭后恢复正常；相机保持现状 | 手测（需求已改，不要求暂停转镜头） |
| AC-PA-04 | S4 Close() 顺序 + 豁免复制 | 手测 |
| AC-PA-05 | S4（动画状态机 timeScale 恢复连续性） | 高成本联调 |
| AC-PA-06 | S4打开背包同帧停止InteractRequest/DoAction守卫；核对Director scaled模式，已播冻结并续播 | 手测（打开背包+InteractRequest同帧、暂停恢复） |
| AC-PA-07 | **N/A：用户明确暂不做敌人掉落系统**，保留原编号 | 不计本期适用项；场景光点拾取仍验，不新增死亡生成 |
| AC-INT-01 | S9 §2.11 三处改动 + Timeline 资产 | 高成本联调 |
| AC-INT-02 | S5 StabFront有效目标、无朝向校验、既有Timeline行为保持；S9处决不发宝箱奖励；本期不做死亡掉落 | 高成本联调（包含非面向目标回归） |
| AC-INT-03 | S5 LeverUp有效交互物体、90°朝向/对齐与Active保持；S9拉杆不发奖励 | 高成本联调 |
| AC-INT-04 | S4打开背包同帧不执行战斗，后续ClearOutput清攻击 | 手测（含打开背包+攻击） |
| AC-INT-05 | S4完整守卫/同帧仲裁，已打开背包时不翻滚 | 手测 |
| AC-INT-06 | S4打开背包停止玩家动作分支，后续清移动，物理暂停 | 手测 |
| AC-INT-07 | S4锁定态打开背包保留有效目标锁定，镜头保持静止 | 手测 |
| AC-INT-08 | S4关闭背包锁定状态连续，恢复正常转向/跟随 | 手测 |
| AC-ED-01 | PlayerController.CanOpenInventory检查Timeline播放、Animator Lock及普通输入；ActorController.OnExecuteEnter仅是关闭输入的回调证据 | 手动检查进入状态过渡帧及已在处决中的情况 |
| AC-ED-02 | PlayerController.Update的死亡早退，以及ProcessInventoryInput先处理已打开背包的关闭请求 | 手测 |
| AC-ED-03 | PlayerController.CanOpenInventory检查Ground当前状态、过渡目标、移动锁和本帧jump/roll请求；ActorController保留原动画回调，不用IsFall | 手测（含过渡帧） |
| AC-ED-04 | S4非背包外部timeScale=0拒绝开启；核查CG锁来源，不假定只设Animator Lock就已关PI | 手测（用外部暂停夹具，不新增CG功能） |
| AC-ED-05 | S10 Close() 里强制 Hide tooltip | 手测 |
| AC-ED-06 | S7两栏归零保留绑定/显示0、重新获得恢复；S10丢弃最后一个的真实入口复验，丢弃未批准不得标通过 | 数据回归 + S10丢弃/HUD手测 |
| AC-ED-07 | S4 timeScale=0 使敌人攻击动画冻结 | 高成本联调 |
| AC-ED-08 | S2快照+S7使用守卫，同帧翻滚优先，道具请求丢弃，不补用 | 同帧动作手测 |
| AC-ED-09 | S2 GetButtonDown/边沿天然满足 | 手测 |

编号校验：PRD §5.1（11）+ §5.2（6）+ §5.3（9）+ §5.4（8）+ §5.5（7）+ §5.6（8）+ §5.7（9）=58个编号；55个当前适用，IN-02b/PO-01/PA-07为N/A。WT-03保留重翻滚、不要求体力。编号齐全不证明实现满足；EQ-06复活未验证和A12/A13未决交互不能标绿，逐条记录结果。

---

## 6. 测试策略

| 分类 | 适用范围 | 做法 |
| --- | --- | --- |
| **可重复数据回归** | AddItem堆叠/拆格、RemoveItem归零、Equip/Swap类型与事务、互放规则、归零保留绑定与重新获得恢复、事件优先级/最近选择、负重求和和30.0/70.0/100.0端点（WT-01..04） | 各阶段由InventoryDebugger调用已完成的数据断言，记录输入/结果/事件次数；组件用临时GameObject+AddComponent，SO用CreateInstance，按§1.2初始化并在结束清理。该执行器不需要新测试asmdef，也不宣称已接入Test Runner |
| **手测（5-15 分钟/条）** | 输入手感、UI 交互、暂停时序、开合背包、丢弃确认、tooltip、快捷栏按键 | 按 `InventoryDebugger` 提供的快捷操作逐条过 §5 追溯表；每阶段结束跑一遍该阶段 AC |
| **高成本联调（30+ 分钟）** | Timeline 相关（AC-INT-01/02/03、AC-PA-06）、同帧输入（AC-QB-04/ED-08）、多系统（AC-EQ-01/06、AC-PA-05、AC-ED-01/07） | 留到 S9/S10 后集中一轮；AC-ED-08 需逐帧分析（可用 Debugger 打印帧号） |

测试创建边界：InventoryManager继承MonoBehaviour，不能直接new；测试夹具须显式处理actorManager反向引用，不能假设AddComponent后Awake已收到外部Bind的赋值。S1c纯入库/查询不访问actorManager，夹具可明确保持null，不创建完整角色依赖链，也不据此声明Bind已通过；后续需要角色上下文的检查必须注入有效引用/按Bind流程连接。InventorySlot/QuickUseRequest/InventoryStorage均为普通C#类，可直接构造；InventoryManager仍须通过组件方式创建。S1不依赖未接通的打开背包/换装UI，S6后才测装备事务及相关事件。

若接入正式Unity Test Runner，先验证当前Unity/Test Framework版本、测试发现与程序集引用。当前脚本没有生产asmdef；单独给Tests建asmdef不能直接引用Assembly-CSharp里的InventoryManager/ActorManager，也不能把“放Editor目录”当成NUnit必然可用。该配置验证是测试接入前置任务，未验证前沿用上述可重复数据回归，不为单测擅自迁移整个项目程序集。每条AC都需独立结果；没有依据时不预估“覆盖22条”。

专项回归夹具：同帧打开背包+InteractRequest/攻击/跳跃/翻滚；动作中快捷Down与同帧快捷+动作；按住InteractRequest只拾取一次、最近光点、失活/销毁残留；暂停期间换输入设备关闭；任一手空时全部相关动画事件；宝箱提前Stop/Evaluate/Seek、自然完成、暂停续播及重复回调。新增左右手剑/盾换装、双手持组合与交互/攻击先后顺序回归。坐骑/敌人掉落/体力不在本期；夹具仍不能替代实际复活验收。

---

## 7. 假设与待确认

> 已拍板的目标不退回待确认。以下区分已核实事实、技术修正与确需用户决定的范围/交互问题。待确认项不视为获批，也不授权实现 agent 自动采用“降级验收”。

| # | 假设/待确认 | 影响与推荐 |
| --- | --- | --- |
| A1 | ✅ 已定：E/Triangle(Y)短按松开交互，Square(X)道具使用；Cross短按滚/长按跑，Circle跳跃后续迁移。现状见PSInput.Update/ReadInventoryRequests | 不再把Cross冲突退回用户；Xbox表为布局参考，不自动交换面部键/新增地图。随身包见A13 |
| A2 | 配置Options，复用现有PSDPadHorizontal/PSDPadVertical轴产生方向边沿；L1/R1字段见【PSInput.cs:14,17】，不误引L2。两套输入组件都启用并正确引用 | 技术修正，S2实施；不假定已有四方向虚拟按钮 |
| A3 | ✅ 用户确认：本期不做体力系统 | 已同步PRD/WT-03，保留重翻滚，删除体力恢复验收；不添加倍率占位/耐力前置 |
| A4 | WeaponManager按model绑定【ActorManager.cs:30】，InventoryManager同Model节点并由ActorManager赋反向引用 | 技术修正；PRD路径/挂载描述已对齐，无需用户选节点 |
| A5 | ✅ 用户确认：不设置坐骑 | PRD及PO-01已同步为N/A；保留随身包及普通消耗品实际Use，不新增坐骑/骨灰召唤 |
| A6 | ✅ 用户确认：敌人死亡掉落系统暂不做 | PA-07为N/A，INT-02无死亡掉落要求；场景拾取、宝箱入包和S10b-3玩家主动丢弃分别沿自己的入口执行，不新增敌人掉落链路 |
| A7 | ✅ 双手持只在背包关闭后：键盘保留R，手柄△按住后新按R1（同帧也算），每次R1按下一次 | 最新取消背包内菜单/R及暂停ToggleTwoHandRequest豁免；R1先按正常攻击、不补组合；成功组合禁止本轮随身包/释放交互。输入已接，实际装备消费守卫留S6 |
| A8 | Q-06已确认两栏仅消耗品；Q-07/08按2026-10-09选择生成可拾回地面物品，库存装备允许、关键道具禁止；Q-03已确认装备上限先设30可调 | Q-21锁定规则已确认；Q-12系统Tab、Q-23护符数量等仍按PRD未决项处理，不把历史默认当批准 |
| A9 | WeaponData只有ATK；EquipmentData.weight作为重量源，ATK继续工厂/JSON【WeaponFactory.cs:24-51】，装备API携带背包源格 | 技术契约已同步PRD，无需用户确认代码结构 |
| A10 | 背包 UI 全部占位（纯色 Image/默认字体）；美术资源、TMP 中文字体配置不在本 plan 范围（禁区） | 无需确认 |
| A11 | 输入代理旧设备切换冷却仍用Time.time；暂停期间无需切换输入源成功也能接收两设备背包开合 | S2c已合并开合及跨源快照，视角仍按当前源复制；物理/Play验收待补，背包内不要求转镜头 |
| A12 | ✅ 用户确认左右手均可装武器或盾牌，不单设盾槽；7槽按默认1护符计算，护符数量未新增拍板 | S6处理槽兼容/类型/左右资产/计重/事件。右手盾轻重击/防御、左手武器防御/攻击键及盾双手持未明确；参考表不等于战斗已实现，相关分支需确认 |
| A13 | ✅ 默认0.3秒长按、短按松开、↑1/↓2/←3/→4、△先按/同帧R1及暂停仅开合已接；2026-10-09确认↓与F/□同帧只切换；随身包方向请求优先于主栏，多个方向同帧不使用任何物品 | 仍需确认Options实机识别、随身包后两格菜单使用方式、多件手部装备/持械动作；输入回归不是真实Use/换装验收 |

---

## 8. 变更记录

本文记录技术方案变更；实现、验证和配置进度统一见[阶段开发任务](背包系统_阶段开发任务.md)。历史方案以对应日期为准。

| 日期 | 变更 | 变更人 |
| --- | --- | --- |
| 2026-10-05 | 进度、验证和学习结果统一引用阶段开发任务；本文保留实现步骤、职责边界、依赖和验证标准。 | 用户批准 / Codex整理 |
| 2026-10-03 | 用户取消背包暂停转镜头需求及S3相机迁移；S4仅依赖S1/S2，PA-03改为镜头冻结/恢复，INT-07/08保留锁定连续性。S4a计划统一领取快照处理开合，验证后清理无调用方的代理重复转发；交互及后期请求逐项迁移。仅改文档，未实施S4。 | 人类确认 / Codex整理 |
| 2026-10-03 | 用户确认PS手柄Options背包开合；默认InventoryToggleKey为JoystickButton9，保留Inspector校准及None禁用，不迁移输入系统。实现与实机验证记录见阶段任务§21及后续批次。 | 人类确认 / Codex整理 |
| 2026-10-01 | 初版：基于PRD与17个引用脚本产出10阶段规划及假设表；原版AC标题误写44条，后经逐项计数为58个编号。 | AI |
| 2026-10-01 | 审查后技术修订：纠正引用/现状外推；补暂停同帧仲裁、动作快照缓冲、最近拾取与Active清理、空手及双持连带任务、初始装备登记、武器单向事件、Player Script末尾宝箱奖励与一次性保护；修正阶段依赖、测试创建方式及58编号追溯。仅改文档，未实现代码；Cross冲突、体力前置、坐骑/掉落范围、全局双持和盾/肩键交互仍待用户确认，不默认降低验收。 | Codex |
| 2026-10-01 | 第2批用户确认：△交互、□道具、△+R1右手单/双手持握，左右手均可装备武器/盾牌；体力/坐骑/敌人掉落移出本期。同步PRD及审查提示词，58个AC编号保留、55个当前适用；手柄选槽/随身包组合、跨帧组合与部分持械动作待确认。仅改文档，不改代码。 | Codex |
| 2026-10-01 | 按用户学习节奏细分25个小批次，新增阶段开发任务、重修实现提示词；每批方案批准/实现验证/真实代码导读/练习后停下等学习确认。S4拆空面板与只读列表，S6拆事务/拖拽/双手持/回归；主阶段依赖保持。仅改文档，未实施。 | Codex |
| 2026-10-02 | 用户取消归零清绑定：移除S1对应任务；S7改为库存归零保留两栏绑定/图标、显示0，使用前拒绝零库存，重新获得后原绑定可用；同步使用流程及AC追溯。仅改文档，不改代码，不将S1补充验证/学习标完成。 | 人类确认 / Codex整理 |
| 2026-10-02 | S2a定义13请求、Tab/Esc来源属性、键盘Down采集、正常代理复制和禁用清理；暂停过滤与跨源快照由S2c接入，PS采集按S2b实施。历史交付与验证见阶段任务§16。 | 用户批准 / Codex整理 |
