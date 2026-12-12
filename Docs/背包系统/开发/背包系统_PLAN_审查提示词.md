# 背包系统 PLAN 审查提示词（给外部审查 AI 用）

> 最新现状（2026-10-07）：S6a-2已实现初始剑/盾登记、TryEquip统一首次装备与替换、TryUnequip、指定库存格转移和模型同步，完整提交后才发送库存/武器/装备事件；GameManager旧OnGUI移除。装备记录由普通InventoryEquipment保存，InventoryManager转交调用。同日按ponytail删除重复修改标记与初始化清理，统一使用库存保护；编译和针对性检查通过，见阶段任务§43.4，首次交付验证另见§43.2。Unity实际姿态/运行与学习待用户确认。拖拽、实际双手持和未确认盾牌战斗动作仍未实现。下面带日期的旧说明是历史记录，不覆盖本条。

> 2026-10-04 S4b-2：用户批准真实库存列表与滚动。InventoryManager.Open先Bind(this)，InventoryPanelUI在打开时读取格子副本、复制预制体、显示空库存提示并重置滚动位置；InventorySlotUI新增SlotIndex和带下标的Render重载。独立Unity引用编译及457406项新增列表离线检查通过，原输入/开合/库存回归通过；未操作编辑器或修改场景、预制体、资产，Unity中的配置、布局/滚动运行验证及学习确认由用户完成。S4b-3自动刷新未开始，完整记录见阶段任务§33。

> S4b-1历史交付（2026-10-04）：用户批准先做单个物品格子，新增InventorySlotUI显示图标/名称/数量及临时InventorySlotPreview，不读取真实背包、不接列表/滚动/事件订阅。独立Unity引用编译与192054项单格离线检查通过，Unity配置/画面验证及学习确认由用户完成；本轮未操作编辑器、修改场景或创建预制体。用户此前已反馈R2后的Tab/Esc/Options背包开合正常，仅登记该项运行结果，不代替单格或完整库存验证。S4b-2/3未开始，见阶段任务§32。

> 2026-10-04 R2：用户确认拆分InventoryManager，新增普通InventoryStorage保存唯一库存、修改保护和数据事件；管理器保留玩家绑定与面板开合/暂停恢复，六个库存入口及事件订阅直接转交。独立Unity引用编译、S1三批检查、输入与S4a回归以及755475项新旧库存行为对照通过。Unity中的补充运行验证由用户执行，本轮未运行编辑器、实体按键或Player Build；不需要重新配置组件，不进入S4b，未提交或推送。完整进度见阶段任务§31。

> 2026-10-04 R1：用户批准先做输入请求整理，新增普通InventoryInputBuffer，接管两个输入源的请求转换/合并、过滤、一次性快照保存/领取/丢弃；InputManager保留设备选择、移动/视角复制和当帧清理，公共入口不变，无需重新配置Unity组件。独立Unity引用编译、输入4523660项、S4a 80096项和新旧行为对照2334760项离线断言通过；本轮未做Unity Play/实体按键/Player Build，不把旧Play记录当本轮验证。该R1交付当时R2与S4b未实施，未提交/push，见阶段任务§30；随后R2实现见§31。

> 用法：把本文件「提示词正文」整段复制给审查 AI，并按「附件清单」上传文件。
> 注意：**若审查 AI 拿不到代码文件，第 A 类检查（引用审计）无法执行**，请务必上传。
> 版本：v3（2026-10-01第2批用户确认同步）。使用当前PRD和PLAN；历史审查报告/变更记录中的Cross交互、体力、坐骑与死亡掉落要求不作为最新验收基准。架构文档已完成R4事实修正。
> 2026-10-02历史实现事实（当前以后一行最新记录为准）：S2a当时已实现13请求/Tab-Esc来源属性、键盘Down与正常转发/源检测；禁用代理时清旧请求是分批中间态，当时S2b/c尚未实现。该状态现已被S2b-3/S2c替代；按当前代码评审，不把历史状态或全期规划写成既有能力。
> 2026-10-04现状：S4a已接通玩家绑定、快照开合、打开守卫、空面板及暂停恢复；代理开合bool重复转发已删除。2026-10-03已补Unity Play核心检查（64条通过，输入请求注入，不等于实体按键测试）；2026-10-04已核对用户保存的正式面板及两个输入源引用，配置正确，用户反馈基本无问题。完整硬件/PA/ED/INT验收、Player Build和逐节学习未全部确认；R1输入代理拆分与R2库存职责拆分已实现（最新记录见§30–31），S4b-1单格显示与S4b-2真实库存列表/滚动代码已实现，自动刷新未实现；S4b-1保存的格子引用已核对，初始隐藏、字体/图标及画面验证未全部确认；S4b-2配置、Unity中的实际运行验证及学习确认仍等待用户反馈。用户已反馈R2后的Tab/Esc/Options开合正常，其他检查不据此标通过。
> S2输入批次历史记录（2026-10-03，当前S4a状态见最新记录）：用户批准S2b-3与完整S2c，背包暂停期间只传背包开合，不允许切换双手持。输入侧已接手柄可配置Options（默认JoystickButton9，实机待验证）、△先按/同帧再R1组合、两个输入源开合/一次性快照、领取/丢弃和暂停采集标记；实际Open/换装/Use留S4/S6/S7。独立Unity引用编译及4523656项离线断言通过，本批不调用MCP、不自动push；物理设备/Play/Player Build和用户学习待确认，见阶段任务§20。

---

## 附件清单（上传给审查 AI 的文件）

当前附件必须包含InventoryEquipment、InventoryStorage、InventoryManager、WeaponManager、WeaponFactory及GameManager，才能核对完整装备操作，不只审查资源工厂。expectedItem只是物品引用核对，不是同资产多个库存格子的唯一身份；S6b拖拽身份校验仍待实现。初始化复用场景已有左盾，不扣库存、不重复创建，缺少模型时才创建。

S6a-1的Shield资源和只读检查保留，用户已反馈四个True及MissingWeapon_Test=False，只证明资源检查。S5b改为Caster层后基础拾取正常，其他验收未逐项确认。不要把这两项反馈写成整个S5/S6通过，以阶段任务§40–43及实际代码为准。

**必传**：

1. `Docs/背包系统/开发/背包系统_PLAN.md`（审查对象）
2. `Docs/背包系统/开发/背包系统_PRD.md`（需求基准）
3. `Docs/项目归档_20261111/项目脚本架构文档.md`（现有架构事实基准，2026-10-01已完成R4修订）
4. `Docs/背包系统/背包系统_脚本架构文档.md`（当前背包实现事实，S1a/S1b/S1c/S1d-1/2；S1d-2的关键道具格锁定/同分区插入移动规则已确认；归零清绑定已按用户要求取消，不能当作S1缺失任务。S7规划为归零保留绑定/图标、显示0、拒绝使用及重新获得恢复，不能视为已实现；新增批次编辑器内补充验证待完成）
5. 以下现有脚本（PLAN 中带【文件:行号】引用的全部文件，缺一个就有一条引用无法核实）：

```
Assets/Scripts/Input/UserInputInterface.cs
Assets/Scripts/Input/InputManager.cs
Assets/Scripts/Input/KeyboardInput.cs
Assets/Scripts/Input/PSInput.cs
Assets/Scripts/Input/InventoryInputSnapshot.cs
Assets/Scripts/Controller/ActorController.cs
Assets/Scripts/Controller/CameraController.cs
Assets/Scripts/Controller/InteractiveObjectController.cs
Assets/Scripts/Manager/ActorManager.cs
Assets/Scripts/Manager/ActorManagerInterface.cs
Assets/Scripts/Manager/WeaponManager.cs
Assets/Scripts/Manager/StateManager.cs
Assets/Scripts/Manager/EventCasterManager.cs
Assets/Scripts/Manager/InteractionManager.cs
Assets/Scripts/Manager/DirectorManager.cs
Assets/Scripts/Manager/GameManager.cs
Assets/Scripts/Inventory/Manager/InventoryManager.cs
Assets/Scripts/Inventory/Manager/InventoryStorage.cs
Assets/Scripts/Inventory/Manager/InventoryEquipment.cs
Assets/Scripts/Inventory/InventoryDebugger.cs
Assets/Scripts/WeaponFactory.cs
Assets/Scripts/Controller/WeaponController.cs
Assets/Scripts/ControllClass/ButtonClass.cs
Assets/Scripts/ControllClass/TimerClass.cs
Assets/Scripts/WeaponData.cs
Assets/Scripts/Timeline/StabPlayable/StabPlayableBehaviour.cs
Assets/Scripts/Timeline/StabPlayable/StabPlayableClip.cs
```

**历史附件已移除**：需求发散与初版PRD审查报告已于2026-10-02按用户确认删除，不再要求上传。需求看当前PRD，架构事实看当前两份架构文档及实际代码。

**学习节奏附件**：本次PLAN §4.1引用`Docs/背包系统/开发/背包系统_阶段开发任务.md`，请一并上传以核对25个小批次的功能/依赖/验证与学习停点；`Docs/背包系统/开发/背包系统_实现提示词.md`可作执行约定附件。两者不能覆盖PRD需求，不要求为学习而新增范围外功能。

---

## 提示词正文（从下一行开始整段复制）

你是本项目的独立实现审查 agent。只做审查，不修改任何文件，不写代码。

# 审查对象
`Docs/背包系统/开发/背包系统_PLAN.md`（背包系统的实现规划文档）

# 基准（唯一标准，不得引入"我认为更好的做法"）
1. `Docs/背包系统/开发/背包系统_PRD.md` —— 需求基准（2026-10-01第2批用户确认：△交互、□道具、△+R1右手双手持、左右手武器/盾牌、不做体力/坐骑/敌人掉落）
2. `Docs/项目归档_20261111/项目脚本架构文档.md` —— 现有架构事实基准（2026-10-01已完成R4修订）
3. `Docs/背包系统/背包系统_脚本架构文档.md` —— 当前背包实际实现，区别S1c已存在数据API与后续未实施规划
4. 上传的现有脚本 —— **最终仲裁**（PLAN 的每条【文件:行号】都要打开核对）

**现状事实裁决顺序**：代码 > 架构文档 > PLAN。需求由最新用户确认及同步PRD决定；代码未实现新增需求不表示需求错误，不用旧版“已拍板”撤回本轮确认。
即：若 PLAN 与架构文档不一致，先查代码定谁对；若确证架构文档写错，**该问题仍要写进报告**（它是本项目持续维护型文档，需回改），并注明"应回改架构文档"，而不是简单跳过。

# 已拍板硬约束（视为不可动摇，不得被 PLAN 降级、改写为变量或退回待确认）
- 开背包完全暂停：`Time.timeScale = 0` + `PI.inputEnabled = false`
- 背包无限；负重只算实际装备（左右手各接受武器或盾牌、防具4件、护符），不单设盾槽、每件计重一次，双手持时临时停用左手装备仍计重；30/70/100含端点；超重禁跑/禁滚/慢走。本期不做体力系统，WT-03只验重翻滚。
- 主5格+随身6格不变；普通方向←/→/↑/↓切左手/右手/法术/主栏，↓只选择，F/□用当前格。S2b-2已接默认0.3秒真实时间长按PouchMode、↑1/↓2/←3/→4请求、短按松开且无组合交互；5/6无方向键，真实Use/HUD未接。旧1-5/F1-F6移除，不做滚轮组合/改键；旧Tick API仍scaled，新增重载不能破坏旧行为。
- 交互/拾取共用短按松开E/Triangle，处决>开箱>拉杆>拾取。仅背包关闭后R/△按住再新按R1切换右手持械；同帧有效，R1先按仍攻击、不补组合；成功组合禁止本轮随身包/释放交互。源不执行换装，S6消费仍待接。
- 不做坐骑、敌人死亡掉落；保留场景光点拾取与宝箱完成直接入包。IN-02b/PO-01/PA-07为N/A，58个AC编号保留、55个当前适用，独立复核计数。
- Cross短按滚/长按跑保留；Circle跳跃迁移后续。示例Xbox布局不是授权新增地图/完整战技或交换面部按钮；右手盾动作、左手武器防御/攻击键不能凭装备能力自动推出。
- 暂停只合并两个输入源背包开合及来源，ToggleTwoHandRequest不豁免；12个非开合请求、模式和普通动作清零，快照也只开合。源暂停采集标记防同帧恢复旧动作。游戏未暂停但代理输入锁定时快照记录11快捷意图不代表可执行；后续死亡/CG丢弃及S7动作缓冲待接。
- 最新2026-10-03用户取消S3：开背包时镜头和世界一起暂停，不要求FixedUpdate→Update/unscaledDeltaTime迁移；S4只依赖S1/S2。AC-PA-03验镜头静止/关闭后恢复，INT-07/08验有效目标锁定连续性；历史暂停转镜头要求不得恢复。
- 装备交互统一拖拽；Equip/Swap 永不因背包满拒绝；死亡不清理背包与已装备
- 禁区：只写 plan 不写实现代码；不引入 PRD 之外的功能；UI 只定义逻辑层接口，不管美术资源

# 四类检查（缺一不可）

## A. 引用真实性（最高优先级，逐条做）
对 PLAN 中的**每一条**【文件:行号】引用：
- 打开对应文件，核对该行号是否指向 PLAN 所述内容；
- 核对 PLAN 描述的"现状"是否与代码一致（字段名、方法签名、行为描述）；
- 核对 PLAN 的"改后"是否落在正确的行、是否漏掉连带改动（如同一方法内的其他分支）。

**输出一张独立的"引用审计表"**：引用 → 属实/不符/未核实 → 不符点。行号超范围、文件不存在、内容对不上的，一律标"未核实"或"不属实"，**不得默认通过**。这是本次审查最重要的产出。

## A2. 与架构文档的一致性

核对S5b前插入的攻击输入修复：OnAttack1HandAEnter不再关闭PI.inputEnabled，只清普通走路速度；IsInAttackState直接读当前及过渡目标AttackTagL/R，限制其他动作和交互，原ResetTrigger事件/Animator过渡不改。不能把inputEnabled=true误当作所有玩法消费都允许，也不能把保留根运动代码路径写成原生根运动已通过；实现与验证见阶段任务§39，S5b拾取代码现已接入，Prefab配置/Unity实际运行/学习仍待用户完成（§40）。

核对当前枚举OpenInventory（位0，Tab/Options开合）和CloseInventory（位1，Esc只关闭），以及来源属性InventoryOpenRequested（原InventoryToggleRequested）与InventoryCloseRequested；聚合字段InventoryToggleRequest不变。不要把改名误判为“开合改为只打开”，也不要把请求bool当背包是否打开的状态。
以`Docs/项目归档_20261111/项目脚本架构文档.md`（R4版）为现有架构事实基准，核对PLAN架构陈述：
- PLAN §0「现状事实核查」的每一条，是否与架构文档一致；
- PLAN 对现有组件职责/层级/挂载点的描述（如相机挂载点、输入开关分层、Timeline 绑定链路）是否与架构文档一致；
- 架构文档明确标注的**边界与未接通项**，PLAN 是否误当成"已支持"（重点见下方抽查 8/9/10）。

不一致项一律列出，并给出裁决（代码为准）与"PLAN 改"或"架构文档回改"的建议。

## B. 与 PRD 及硬约束的一致性
- 逐条核对 PLAN 是否覆盖 PRD §4（交互方式）、§5（验收标准）、§6（集成点）的全部要求；
- 重点查：**硬约束是否被静默降级或改写**——例如把已拍板的数值改成"待确认"、把已定键位改回待定、把"必须实现"写成"挂点/占位"；
- 核对已确认方向/短长按/△先按或同帧R1组合/暂停仅开合及PS手柄Options背包键；不得退回待定或恢复背包内双手持。Options默认JoystickButton9，实机适配仍需验证而不是重新决定按键用途。A12持械/多件手部装备、不同意图最终使用顺序仍待确认。快照不能伪造主栏下标，不直接构造当前格的QuickUseRequest；S7负责解析。
- 复核最新范围是否一致写回：WT-03保留实际重翻滚、删除体力要求；PO-01/PA-07保留编号标N/A。不得把用户明确移出本期的系统仍列为缺陷，也不得以日志/占位“通过”原验收；场景拾取与普通随身包使用仍须验证。

## C. 可执行性
- **阶段可编译性**：每个阶段结束时是否真的能编译并能运行？找出"先引用、后创建"的顺序错误（例如某阶段新增了调用，但被调类在后续阶段才建）；
- **依赖图自洽性**：S1..S10 的依赖标注是否与实际引用关系一致，是否遗漏依赖；S3是否已标取消、S4是否只依赖S1/S2，历史“三阶段可并行”说法是否仍误导执行；
- **AC 覆盖完整性**：独立数一遍 PRD §5 各表的编号总数，与 PLAN 声称的数字对照；列出**遗漏、多余、以及"合并同实现项后无法逐条追溯"**的条目；
- **数据流真实性**：PLAN §3 四条数据流中的每一步"调用方 → 被调方"，方法名/字段名是否在代码中真实存在；
- 是否引入了 PRD 之外的功能；是否写了实现代码（禁区违规）。

# 重点抽查（每条都要给出明确结论）
1. PLAN §0的5条代码事实是否与当前实现对齐：F1区分旧DoAction首元素基线与S5a/S5b有效目标扫描，当前Pickup字段/最近对象/AddItem及成功清理代码已接；Prefab配置和原生运行仍待验证。F2无体力系统、F3手柄InteractRequest来自Triangle、F4 WeaponData无weight、F5输入链1帧延迟，不把旧基线当作当前事实；
2. 当前CanOpenInventory完整守卫和独立Close路径能否覆盖 AC-ED-01..04？**举出反例场景**（存在某状态既允许开背包、又应被拒绝，或反之）；
3. `DoAction` 优先级重构后，`StabFront`/`OpenBox`/`LeverUp` 三个分支的行为是否逐字保留（AC-INT-02/03 回归）？"取首个 Active 事件"的扫描逻辑是否与现有 `evt.Active` 闸门语义一致；
4. 相机保持现状，用户已取消S3迁移：
   - PLAN是否仍把暂停转镜头或FixedUpdate→Update迁移列成硬要求？AC-PA-03是否已改为镜头静止/关闭后恢复？
   - 是否区分“输入代理保留视角数值”与“相机实际更新”，不为冻结镜头误删开箱/拉杆现有视角通路？
   - AC-INT-07/08是否保留有效目标锁定连续性，而非要求暂停期间持续转向跟随？
5. R1后InputManager调用InventoryInputBuffer.Capture，辅助类内部ReadInventoryRequests/FilterRequests合并和过滤，CopyInventoryOpenRequests已于S4a删除；S4a是否统一TryConsumeInventorySnapshot领取，不再从兼容bool重复消费？关闭请求能否在暂停和inputEnabled=false时到达ActorController（源与代理的inputEnabled是两个字段）？确认无调用方后是否仅清理代理重复转发，保留输入源采集字段及现有交互；不要引用不存在的CopyPauseExemptInput，也不要把代理CameraInputEnabled当统一相机开关；
6. S6 是否真的实现了"Equip/Swap 永不因背包满拒绝"（结合"容量无限"前提，指出该约束在实际代码里是否退化为无意义校验）；
7. **隐藏工作量**：PLAN 是否有"已解决"但实际需要新增资产或编辑器配置的项（如 Timeline 的 `rewardItem` 绑定、Input Manager 新增按键条目、Sword 的 `EquipmentData.asset`）？逐项列出并评估是否已在阶段任务中体现；
8. **`OpenBox`/`LeverUp` 的角色目标分支未接通**（架构文档明确：代码里虽按 `evt.actorManager != null` 算了目标位置/朝向，但始终把 `evt.interactiveObjectController` 传给 `InteractiveObjectController` 重载）：PLAN 重构 `DoAction` 优先级分流时，是否会把这条**未接通的角色分支**误当作"既有可用能力"而依赖它？优先级扫描遇到"挂在敌人身上的 OpenBox/LeverUp 事件"时的行为，PLAN 是否定义清楚（现有代码会传 null 目标）；
9. PLAN §0的F1当前有效目标/优先级扫描与架构文档是否一致？StabFront不校验朝向、OpenBox/LeverUp校验90°，前三类成功流程和同类顺序仍保留；Pickup最低优先级并选最近，同距离保留列表顺序，基础无效配置跳过，选中后AddItem失败不执行其他目标。核对添加期间暂时Active=false防通知重入、失败恢复、成功移列表/隐藏事件物体；不要把S5b代码/离线完成当作Prefab、原生Trigger、设备或Play验收通过；
10. PLAN 是否遗漏了架构文档登记、但会被背包系统触及的既有约束（例：`IsFall` 为未接入保留字段、`FSMClearSignals` 不发送跨层消息、`LockUnLockActorController` 只设 Animator `Lock` 参数而不直接锁 `inputEnabled`）——特别是最后一条：PLAN 的暂停时序若假设 Timeline 锁输入＝直接改 `inputEnabled`，即为错误。
11. 核对S2b-3/S2c：可配置Options默认JoystickButton9，实机未验；组合轻击/释放交互/模式优先级；两个输入源开合去重及Esc来源；快照Frame/不可变/一次领取/过期/替换/丢弃/领时再过滤；暂停采集标记防同帧恢复。兼容PI字段与快照不能重复消费。S4a Open/Close消费已接，ToggleTwoHand/Use与完整死亡/CG缓冲仍未接，不把离线结果标原生验收。
12. 左右手均可装武器/盾牌是否贯穿数据兼容、工厂/资产、回滚、空手保护、事件与计重；是否把“工厂有L/R参数”误当成右手盾/左手武器战斗能力已完成。

# 输出格式
每条 = 【PLAN 章节/行号】+【原文引用】+【问题】+【证据（对照的 PRD 段落，或 代码文件:行号）】+【建议改法】

严重度：
- **P0**：与硬约束/PRD 冲突、引用不属实、阶段不可编译、AC 遗漏
- **P1**：歧义、依赖缺失、隐藏工作量导致实现分叉
- **P2**：措辞与一致性

只列问题，不要夸奖，不要复述 PLAN 内容。
最后给四样东西：
1. **引用审计表**（独立一节，覆盖全部【文件:行号】）
2. **架构一致性差异表**（PLAN 陈述 vs 架构文档，含裁决与"PLAN 改/文档回改"建议）
3. **总分（1-10）**
4. **最该先修的 3 条**

# 禁区
- 不提新功能、不给"更好的架构"建议、不重写方案
- 不以"我觉得应该"为标准；没有证据的判断必须标"推测"
- 不修改任何文件，只输出审查报告
- 不因 PLAN 写得详细就默认其引用属实

（提示词正文到此结束）
