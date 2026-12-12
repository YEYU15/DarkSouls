# 盾牌动作系统分阶段开发计划

> 本文记录计划和依赖。S0 已完成静态核查。S1 已接入模型和持握切换，参见 [S1 记录](../盾牌动作系统_S1_模型与共持切换.md)。S2 已接入两段盾击，参见 [S2 记录](../盾牌动作系统_S2_两段盾击.md)。S3 已接入共持格挡，参见 [S3 记录](../盾牌动作系统_S3_共持格挡.md)。

## 1. 目标与边界

**盾牌只有在共持状态下才能攻击。即使动作包提供单手盾攻击动画，本次也不使用。** 攻击资格以当前实际手持槽和持握方式判断。盾牌装在左手或右手时都遵循这条规则。举盾、挡击和主动弹反是现有防御动作，单手盾的防御另按当前实现处理。

第一批建议只解决持握、挂点和姿势；接好一记盾击后再增加连段。现有 `Player.controller` 继续管理角色移动、闪避、受击和死亡。按实际装备选择素材；相同状态流程优先用同源动画覆盖，只有盾牌的转换规则确实不同，才在现有状态图里加分支。

## 2. 当前实现与资源依据

| 环节 | 已确认的行为与接入边界 |
| --- | --- |
| 左右装备与共持 | `InventoryEquipment.ToggleTwoHand()` 已在 S1 放开盾牌共持。`WeaponManager.ChangeDualHands()` 记录 `TwoHandSide`，隐藏另一手装备，并设置 `TwoHanded`、`LeftTwoHand` 和镜像参数。成功更换实际手持装备后会回到单手。可复用这些入口及地面许可。 |
| 攻击选择 | `PlayerController.TryGetAttackHand()` 在共持时只接受持握侧的攻击键。`ActorController.CanAttackWithHand()` 检查武器数据与类型。轻击、重击、移动攻击和跳劈共用选手判断，`DirectorManager.CanExecute()` 也依赖攻击资格。开放盾击时应按已接入招式放行，防止触发剑的特殊攻击和处决。 |
| 状态与动画 | `Player1Hand` 和 `Player2Hands` 以同一份 `Player.controller` 为基础。`Ground` 使用 `Right/Forward` 混合树，持握可优先替换对应剪辑；需要核对继承的步频倍率。`Attack` 下有左右剑轻击、重击、移动攻击及挡后反击。剑轻击三段的接招点和第三刀起播偏移与剑素材绑定。建议在 `Attack` 下先加一记盾击，之后扩成左右共用的两段分支。 |
| 伤害 | `WeaponEnable()/WeaponDisable()` 控制伤害触发器，共持时优先按实际槽选碰撞体。接触后经 `BattleManager.OnTriggerEnter()` 和 `ActorManager.TryDamage()` 结算。现有盾牌预制体有默认关闭的伤害触发器，盾牌基础攻击力为 5，现有结算还会加角色攻击力。盾击可以复用伤害链，碰撞体尺寸、实际窗口及伤害手感需验证。 |
| 防御 | 单手持盾可按住本侧轻击键举盾，本侧重击键弹反；挡击后约 0.8 秒内可用另一手的可攻击武器触发挡后反击。`StateManager` 根据 `Ground/Block`、`Defense` 参数和防御层的实际状态判定格挡，普通格挡目前没有独立的正面角度检查。`ShieldSide` 在任意共持时返回空，共持盾防御目前没有定义。 |

当前输入可作为共持和攻击的起点，具体由场景里的输入组件配置决定。

| 盾所在手 | S1 共持组合键 | S2 本侧轻击键 |
| --- | --- | --- |
| 左手 | 三角 + L1 / E + 鼠标右键 | L1 / 鼠标右键 |
| 右手 | 三角 + R1 / E + 鼠标左键 | R1 / 鼠标左键 |

盾牌资源位于 [Shield Animation Set](<../../../../Assets/ThirdParty/Nephilite Studios/Shield Animation Set>)。优先查看 `Animations/Shield Animations/Nephilim Animations (Remastered)` 下的 `Shield Two Hand` 和 `Shield Off Hand`。

| 用途 | 已核对的候选 |
| --- | --- |
| 共持姿势 | `shield_th_idle_01`、八向走跑与冲刺。尚未确认有专门的切换持握片段，先评估短混合是否足够。 |
| 共持轻击 | `shield_th_light_attack_01/02`；重制版 FBX 原片约 1.53 和 1.30 秒。两个版本都只有两段。抽查的导入设置没有项目命中事件。 |
| 共持防御 | `shield_th_guard_up/idle/down_01`、挡击及举盾走跑，另有 `shield_th_guard_counter_01`；未确认共持主动弹反专用片段。副手目录有单手盾防御和弹反候选。 |
| 特殊攻击 | `shield_th_charged_attack_01_*`、`shield_th_run_attack_01`、`shield_th_roll_attack_01`、`shield_th_back_step_attack_01`、`shield_th_jump_light_attack_01`。有素材只说明可试播，接入范围仍由用户决定。 |

静态核查确认关键素材具有动画片段和 Humanoid 导入配置。玩家身上的主手握柄、副手贴合、盾面方向、根位移和命中帧，都要在 Unity 用实际角色和盾牌确认。

## 3. 分阶段开发任务

### S0：核对现状与锁定范围（本轮）

- **目标与内容**：记录现有操作、装备类型限制、状态机结构和候选资源，列出需要确认的规则。
- **复用**：参考现有动作系统重构文档，使用当前工作区的代码和配置作为基线。
- **前置依赖**：项目、参考文档和盾牌资源包可读取。
- **验证**：交叉核对代码、Animator 配置、FBX 和导入设置。文档核查完成，运行表现留给后续阶段。

### S1：左右手盾牌共持与挂点

- **目标与内容**：先用 `shield_th_idle_01` 试共持站姿。确认两只手的握持、盾面朝向和另一手装备的显隐后，在限定验证范围内接入共持切换。待机通过后，再按需要补齐共持 `Ground` 的移动剪辑。
- **复用**：沿用 `ToggleTwoHand()`、`TwoHandSide`、现有手部挂点和 `LeftTwoHand` 镜像。优先使用基于 `Player.controller` 的盾牌共持覆盖，保留现有 Ground 状态与输入方向。
- **前置依赖**：用户确认开始 S1。若要把共持入口开放给正常玩法，先确认该批暂时能否只试持握，还是必须同时交付防御。
- **验证**：左右手各做进入、退出和更换持握侧，检查另一手装备恢复、盾面与副手位置、移动和锁定横移。重复换装、卸下及轮换实际手持装备，确认模型与装备记录一致。仅持握试验时核对攻击碰撞体没有开启。

### S2：先接一记盾击，再接第二段

- **目标与内容**：先让左右共持都能用本侧轻击键从地面打出第一段。按盾面挥动的位置标定碰撞事件并检查收招。第一段验证通过后接入第二段。两段的帧号和合并试玩步骤见 S2 记录。
- **复用**：复用左右输入选择、现有攻击标签、水平根位移、伤害触发器和命中结算。对其他入口保留明确的招式资格，避免跑动、空中或闪避中的输入跳进剑动作，也避免共持盾获得剑处决。
- **前置依赖**：S1 左右挂点和持握切换通过隔离检查，与 S2 一起进行正式场景验收。
- **验证**：先试左右单持盾，确认按攻击相关键只产生允许的防御行为；再试左右共持，同侧按一次出一击，按另一侧不触发盾击。两段各核对假人的 `OPEN`（碰撞已开）和 `CONTACT`（实际接触），再用敌人确认扣血。覆盖收招、连按、转向、受击、死亡及持握切换，检查旧触发器或碰撞不会在恢复后补发。回归剑三连击及处决。

### S3：按确认的规则接入共持防御

已在隔离项目对实际玩家试播重制版 `guard_up`（8 帧）、`guard_idle`（60 帧）、`guard_down`（8 帧）和 `guard_block`（13 帧）。四段均可按左右持握镜像，`guard_idle` 导入时未启用循环，接入时需单独开启。叠加到共持前走时，仅覆盖手臂的 `DualHands.mask` 保持了双手的相对握姿，但握盾手的朝向相对完整动画最多偏约 39°；试播时加上躯干后降至约 13°。建议共持盾使用含躯干的遮罩，保留腿部走路。受击反弹优先评估用完整 `guard_block`。

- **实现**：新增覆盖躯干和双臂的共持防御层，播放举盾、保持和放下；基础层用 `ShieldBlock` 播放完整挡击动作。原有单手防御继续走 `Defense` 和 `Block`。
- **复用**：优先复用 `StateManager` 的防御资格和 `ActorManager.TryDamage()` 的格挡结算。将共持盾能否防御与单手盾弹反、前臂校正分别判断，避免只改 `ShieldSide` 就一并开启旧弹反与挡后反击。
- **前置依赖**：S1 共持姿态通过，S2 的盾击可用来验证攻击和防御的竞争。下节所列与本阶段有关的规则已经确认。
- **验证**：分别试左右共持和左右单持。按住、松开、移动中举盾，按已确认的正背面规则承受来袭。检查攻击与防御同帧、挨打、切持握、卸盾和背包恢复时，防御层、碰撞和反击窗口按规则结束。

### S4：逐项增加已确认的特殊攻击

共持盾跑攻已接入，参见 [S4 跑攻记录](../盾牌动作系统_S4_跑攻.md)。其他招式按需要分别确认。

- **目标与内容**：按需接入重击、跑攻、滚攻、后撤攻击或跳劈；每次只做一种。若需要挡后反击，先确保 S3 的格挡和反击规则清楚，再试 `shield_th_guard_counter_01`。
- **复用**：对应招式可沿用现有输入和上下文入口，例如 `TryRunAttack()`、`TryDodgeAttack()`、`TryJumpAttack()`。只有素材时序、动画事件和收招符合现有转换时才直接覆盖。独立蓄力保持段或不同落地时序另按实测决定。
- **前置依赖**：S2 的命中和中断已验收。涉及防御的动作还依赖 S3。每招先确认触发条件、伤害和可中断时点。
- **验证**：每个已开放招式各测左、右共持的正确输入、起手、位移、碰撞与扣血。重点复测翻滚无敌结束后接招、跳劈接地关闭碰撞，以及盾牌和剑切换后不串招。

## 4. 已确认的防御规则和后续调节

| 事项 | 规则与验收 |
| --- | --- |
| 共持盾如何格挡 | 按住对侧轻击键举盾，本侧轻击键盾击。 |
| 共持格挡的生效时点和效果 | 举到位生效，松手解除，同帧盾击优先。沿用现有格挡结算，无额外的朝向限制。 |
| 共持盾的主动弹反和挡后反击 | 现阶段共持盾的防御范围为普通格挡。后续需要这些招式时，在 S4 单独确认。 |
| 盾击能否被弹反、是否有额外硬直 | S2 沿用现有伤害和弹反结算，盾牌基础攻击力为 5。额外硬直及伤害调节等实际试玩后再定。 |

## 5. 核对入口

| 位置 | 用来核对什么 |
| --- | --- |
| [InventoryEquipment.cs](../../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs#L147)、[WeaponManager.cs](../../../../Assets/Scripts/Manager/WeaponManager.cs#L472) | 持握许可、装备槽、模型显隐和切换清理 |
| [KeyboardInput.cs](../../../../Assets/Scripts/Input/KeyboardInput.cs#L96)、[PSInput.cs](../../../../Assets/Scripts/Input/PSInput.cs#L115)、[PlayerController.cs](../../../../Assets/Scripts/Controller/PlayerController.cs#L225) | 组合键、左右攻击、格挡、弹反与动作选择 |
| [ActorController.cs](../../../../Assets/Scripts/Controller/ActorController.cs#L403)、[Player.controller](../../../../Assets/Art/Animator/Player.controller)、[双手覆盖](../../../../Assets/Art/Animator/Player2Hands.overrideController) | 攻击许可、根位移、状态名、连段和镜像 |
| [StateManager.cs](../../../../Assets/Scripts/Manager/StateManager.cs#L76)、[BattleManager.cs](../../../../Assets/Scripts/Manager/BattleManager.cs#L63)、[ActorManager.cs](../../../../Assets/Scripts/Manager/ActorManager.cs#L161) | 防御生效、身体接触、格挡和伤害结算 |
| [盾牌预制体](../../../../Assets/Resources/Shield.prefab)、[盾牌装备定义](../../../../Assets/Data/Inventory/Shield_Test.asset)、[测试假人脚本](../../../../Assets/Scripts/AttackWindowDummy.cs) | 现有盾模型、伤害触发器、装备数据和试玩记录 |

S3 接入后先在正式场景验收两侧举盾、挡击及原有单手盾动作。

