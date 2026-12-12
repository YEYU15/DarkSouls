# Animator 配置核查

> 当前配置核查于 2026-11-10。前半部分对应工作区的玩家控制器和场景绑定，末尾保留 S0 的原始配置作为对照。

## 1. 打开哪份控制器

| 对象 | Unity 中对应的配置 |
| --- | --- |
| 玩家 | `Player.controller` 定义状态、参数和连线。`Player1Hand` 与 `Player2Hands` 覆盖指定剪辑，共用同一张状态图。双手持握左槽武器时也使用 `Player2Hands`，武器仍按左槽结算。 |
| 敌人 | `SampleScene` 中的敌人绑定 `Actor.controller`。它有自己的移动、攻击、硬直和死亡状态，`BackstabDeath` 与 `RiposteDeath` 用于处决致死。 |
| 双人处决 | `BackstabTimeline.playable` 和 `RiposteTimeline.playable` 各有攻击者、受击者轨道，`DirectorManager` 负责站位、播放、结算和解锁。 |

资源位置见 [玩家基础控制器](../../../Assets/Art/Animator/Player.controller)、[单手覆盖](../../../Assets/Art/Animator/Player1Hand.overrideController)、[双手覆盖](../../../Assets/Art/Animator/Player2Hands.overrideController)、[敌人控制器](../../../Assets/Art/Animator/Actor.controller)和 [SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity)。

## 2. 玩家状态所在位置

```text
Base Layer
├─ LocalMotion
│  ├─ Ground
│  ├─ Roll
│  ├─ BackJump
│  └─ Jumping
│     ├─ Jump
│     ├─ Fall
│     ├─ JumpAttack
│     ├─ JumpHeavyAttack → JumpHeavyLand
│     ├─ JumpAttackLeft
│     └─ Land
├─ Attack
│  ├─ RightLightCombo   Attack1HandARight → BRight → CRight
│  ├─ LeftLightCombo    Attack1HandALeft → BLeft → CLeft
│  ├─ Heavy             HeavyAttackWindup → HeavyAttack
│  ├─ MovementAttacks   RunAttack、RollAttack、BackStepAttack
│  └─ Guard             GuardCounter
├─ Stunned              Stunned → StunnedIdle
└─ OnHit、Die、Block、CounterBack、Lock

Defense 层             Idle ↔ Defense
```

日常待机在 `Ground` 混合树的中心，横轴为 `Right`，纵轴为 `Forward`。`Defense` 层里另有同名 `Idle`，供防御层在未举盾时使用。看重击收招时，沿 `HeavyAttack` 的 `Exit` 回到基础层的 `Ground`。

## 3. 常用连线和脚本分工

| 路径 | 进入与结束 |
| --- | --- |
| `Ground → Jump` | 代码检查当前动画、接地和负重，再发 `Jump`。进入 `Jump` 时 `OnJumpEnter()` 提交向上速度。普通跳跃接地后用 0.08 秒回 `Ground`。下降且跳跃播过约第 18 帧后，传感器按当前水平速度查看预计落脚的位置。那里没有近处落脚面时设 `JumpLongFall`，提前混入 `Fall`。仍悬空时保留原片段结束后的 `Fall` 过渡。走下边缘也可由 `Ground` 进入 `Fall`。 |
| `Jump → JumpAttack / JumpAttackLeft` | 已离地且处于主动跳跃时按轻击。`L1R0` 为真时进左手状态，否则进 `JumpAttack`。两条起手连线的混合时间都是 0。两种跳劈或 `Fall` 接地后进入 `Land`，从普通跳跃剪辑约第 32 帧接落地。`Land` 到约第 41 帧直接回 `Ground`，若再次离地则回 `Fall`。 |
| `Jump → JumpHeavyAttack → JumpHeavyLand` | 主动跳起后按持剑手的重击。单手和共持使用不同的举剑下劈与落地剪辑，左槽按持剑手镜像。单手在 PlayerOneHandJumpHeavy 第 8 帧开窗，共持在第 15 帧开窗。接地进入落地段，第 5 帧关窗，倍率为普通武器攻击的 1.5 倍。 |
| `Ground → Roll / BackJump` | 闪避键短按后松开。有方向进 `Roll`，无方向进 `BackJump`。`Roll` 第 3 帧开启无敌、第 14 帧关闭，第 20 帧进入起身，第 23 帧可开始混入 `Ground`。`BackJump` 也用动画事件开关无敌。 |
| `Ground → Attack → 左右轻击连段` | `Attack` 和 `L1R0` 选手。当前 A→B 为 0.16 秒、B→C 为 0.12 秒；共持 C 起播 0.04，其他起播为 0。旧阶段的 0 秒和 0.07 秒记录对应当时版本，见 3.5～3.6。 |
| `Ground → HeavyAttackWindup → HeavyAttack` | 重击按下开始抬剑。松手或蓄力片段播完均可接挥刀。收招在挥刀第 30 帧开始，默认用 0.20 秒混回 `Ground`。收招混合期间可以接下一次重击。过渡和退出条件见 §3.3。 |
| `Block / Ground → GuardCounter` | 盾牌格挡成功后，在许可窗口内按重击。两条过渡都要求 `GuardCounter` 和 `IsGround`。 |
| `Ground → RunAttack` | 在稳定接地、有方向的快跑中按轻击，触发 `RunAttack`。 |
| `Roll → RollAttack` | 两条入口都需要接地，分别处理第 22 帧之前和之后的轻击。查看方式见下节。`RunAttack` 和 `RollAttack` 正常结束后回 `Ground`，离地时可进入 `Fall`。 |
| `BackJump → BackStepAttack` | 两条过渡分别接收第 20 帧之前和之后按下的轻击，均要求接地。攻击结束回 `Ground`，离地时进入 `Fall`。 |
| `Any State → OnHit / Die / Block / Stunned / Lock` | 相应触发器或 `Lock` 参数使 Animator 切换状态。进入和退出回调负责清理速度、输入和碰撞，具体取决于状态。 |

**定位时分别看三件事。** `PlayerController` 决定能不能提交动作，Animator 决定是否满足连线和何时切换，`WeaponManager` 在动画事件到达时开启正确武器的碰撞体。`IsGround` 是物理接地参数，`Ground` 是 Animator 状态。角色可能已经离地，动画还在从 `Ground` 向 `Fall` 过渡。

当前脚本、素材与验证见 [11 月 9 日学习记录](../学习/动作系统_2026-11-09_战斗动作与状态整理.md)。

### 3.1 在 Unity 里查滚攻连线

打开 `Player.controller` 的 Animator 窗口，进入 `Base Layer → LocalMotion`，选中 `Roll` 方块。在 Inspector 的 `Transitions` 列表里找到两条指向 `RollAttack` 的过渡。它们的目标方块都在 `Base Layer → Attack → MovementAttacks`。

| Conditions | Has Exit Time | Exit Time | Fixed Duration / Transition Duration |
| --- | --- | --- | --- |
| `RollAttack` 和 `IsGround` | 勾选 | 0.6666667，33 帧翻滚的第 22 帧 | 勾选，0.08 秒 |
| `RollAttackLate` 和 `IsGround` | 未勾选 | 不参与切换 | 勾选，0.08 秒 |

`Roll → Ground` 从约第 23 帧开始混合，时长为 0.30 秒。锁定时，模型在这段混合内从翻滚方向平滑转回目标。`Interruption Source` 设为 `Next State then Current State`，所以仍在混入 `Ground` 时，玩家按轻击可以通过 `RollAttackLate` 改接滚攻。切换完成后，轻击重新走地面攻击入口。 [玩家基础控制器](../../../Assets/Art/Animator/Player.controller) · [PlayerController.cs](../../../Assets/Scripts/Controller/PlayerController.cs)

#### 2026-12-01 翻滚起身与跳重实测

使用主项目副本的 `SampleScene` 运行 Unity Play，以 60 fps 采样。后台测试向玩家输入组件提交按键状态，动画、刚体接地、武器触发器和扣血均走场景原有流程。

- 锁定石像向后滚，起身混合期间模型与目标方向的夹角依次经过约 180°、142°、91°、40°、5°，最后对齐。自由翻滚能回到站地，翻滚中按轻击能进入滚攻。
- 正前方放置站定石像，每次从 500 HP 开始。初始间距 1.25 米时，右手直剑跳轻击后剩 376 HP，单手及双手持右槽直剑跳重后均剩 314 HP。起跳状态出现后推迟 10 个采样帧输入重击也命中。间距 1.7 米和 3 米时，原地右手跳重挥空。
- 左手装备直剑，单手与共持左槽剑都实际开启左剑碰撞并打掉 186 HP。左手持盾时按左重击未触发跳重。跳重开窗后被受击动作打断，碰撞关闭，未进入跳重落地段。
- 在 `Player.controller → Base Layer → LocalMotion → Jumping` 查看 `JumpHeavyAttack` 和 `JumpHeavyLand`。右手直剑可用空格起跳、离地后左 Ctrl 加鼠标左键复看，左手直剑换为鼠标右键。

#### 跳重的起跳惯性和单手挥砍（12 月 1 日复测）

- 在 `SampleScene` 后台 Play 中，为已经起跳的刚体运动指定 3 米/秒的初始水平速度。原版刚混入跳重就降到零。调整后，单手和共持都沿起跳方向前进。共持接地后的水平速度依次测得 2.4、1.8、1.2、0.6 和 0 米/秒，约 0.17 秒停止。原地起跳仍是原地落下。
- 原单手片段是直剑跳重的 `straight_sword_main_jump_attack_01_charge`。实测右手腕先收到角色原点后方约 24 厘米，挥到身前后，姿势曾连续数帧保持不动。现在播放专用剪辑 `PlayerOneHandJumpHeavy.anim`。前 5 帧衔接原片起势与第 11 帧，随后展开原片第 11～17 帧的下挥，最后 6 帧提前混入同套落地姿势。整个着地恢复仍由接地传感器触发的 `JumpHeavyLand` 播放。共持沿用素材包的 `straight_sword_th_jump_attack_02_charge / end`。
- 在正前方 1.25 米处，右手单持、共持和延后输入跳重均使站定石像从 500 HP 降到 314 HP。左手直剑和共持左槽剑也各命中一次；跳重被打断时关闭碰撞，原地对 3 米目标挥空。

[单手与共持跳重的同机位连续画面](跳重_单手与共持连续姿势.jpg)

#### 先按手柄圈，再按 R2

在 SampleScene 后台 Play 中按项目映射回放两个独立的按下事件，经过 PSInput、InputManager 和玩家控制器。上面的剪辑验收直接提交攻击快照，没有覆盖普通输入切换到空中输入的这一帧。

- 修改前，在 60 和 144 fps 下都复现了先圈、下一帧 R2：PSInput 读到两次按下，起跳时 R2 还在普通输入字段里，角色随后只播 `core_main_jump_01` 并回到站地。普通跳跃展开剑盾的姿势和单手跳重开头很接近，可继续观察持剑手是否举过头顶并向前下挥。
- 现在从角色接受这次起跳起，就接收持剑手的重击按下。切入空中动作时，角色同时读取输入锁定前后的按下快照，Animator 仍从 `Jump` 接 `JumpHeavyAttack → JumpHeavyLand`。
- 60 fps 下，圈后隔 1 帧，以及隔 0.10、0.20、0.30、0.40、0.50、0.60 秒再按 R2 的单手用例全部进入跳重和落地。共持测试了隔 1 帧和 0.30 秒。越接近地面，接地前能播的挥砍帧数越少。仅按圈仍是普通跳跃，仅在地面按 R2 仍是地面重击。以上为按键回放，未采集用户实体手柄的扳机信号。

[顺序按键的修改前后同机位对照](手柄先圈后R2_跳重输入对照.jpg)

### 3.2 在 Unity 里查后撤攻击连线

在 `Base Layer → LocalMotion` 选中 `BackJump`，在 `Transitions` 列表中查看两条指向 `BackStepAttack` 的过渡。目标状态在 `Base Layer → Attack → MovementAttacks`。

| Conditions | Has Exit Time | Exit Time | Fixed Duration / Transition Duration |
| --- | --- | --- | --- |
| `BackStepAttack` 和 `IsGround` | 勾选 | 0.6666667，30 帧后跳的第 20 帧 | 勾选，0.08 秒 |
| `BackStepAttackLate` 和 `IsGround` | 未勾选 | 不参与切换 | 勾选，0.08 秒 |

`BackJump → Ground` 的 `Exit Time` 仍为 0.7413793，混合仍为 0.25 秒。`Interruption Source` 改为 `Current State`，所以这段混合期间还可以改接后撤攻击。后跳无敌仍由原剪辑事件在第 15 帧关闭。 [玩家基础控制器](../../../Assets/Art/Animator/Player.controller)

### 3.3 在 Unity 里查格挡反击和蓄力

本轮通过编辑器后台核对了备份场景 `Assets/_Recovery/0 (17).unity`。`PlayerHandle` 子物体的 Animator 使用 `Fixed` 更新模式，单双手覆盖控制器的基础资源均为 `Assets/Art/Animator/Player.controller`。运行时输入检查与 Animator 更新频率不同，重击提交后暂时仍显示 `Ground` 属于需要等待动画消费请求的阶段。

在 `Base Layer → Attack` 下，`Guard` 与 `Heavy` 同级。打开 `Guard` 查看 `GuardCounter`。它的两条入口可分别从基础层的 `Block` 和 `LocalMotion → Ground` 选中查看。出招结束走 `Guard → Exit`，再回到 `Ground`。打开 `Heavy` 可查看 `HeavyAttackWindup` 和 `HeavyAttack`。两条挥刀连线都从 `HeavyAttackWindup` 出发，可在左侧状态的 `Transitions` 列表分别选中。

| 过渡 | 条件与时间 |
| --- | --- |
| `Block / Ground → GuardCounter` | `GuardCounter` 与 `IsGround`，不开启退出时间，固定混合 0.08 秒。 |
| `Ground → HeavyAttackWindup` | `HeavyAttack` 触发器，`Has Exit Time` 关闭。固定混合 0.04 秒，`Interruption Source` 为 `Next State`，起手混合中也能接提前松手。 |
| `HeavyAttackWindup → HeavyAttack`，提前松手 | 条件为 `HeavyAttackRelease`，`Has Exit Time` 关闭，固定混合 0.04 秒。 |
| `HeavyAttackWindup → HeavyAttack`，自动挥刀 | `Has Exit Time` 开启，`Exit Time` 为 `1`，无参数条件，固定混合 0.04 秒。抬剑片段播完即开始过渡。 |
| `HeavyAttack → Exit` | 从第 30 帧开始，`Exit Time` 为 `0.75`，固定混合 0.20 秒。选中 `HeavyAttack` 指向 `Exit` 的箭头，`Interruption Source` 为 `Next State`，允许在混回 `Ground` 时接重击。 |
| 重击准备或挥刀 → `Fall` | `IsGround` 变为假时进入下落。准备状态还可由 `HeavyAttackCancel` 退出回地面。这两条中断连线排在自动挥刀之前。 |

选中 `HeavyAttackWindup`，`Motion` 是 `_charge`，`Speed` 为 `0.6`。选中 `HeavyAttack`，`Motion` 是 `_release`，可看到 `FSMOnEnter` 的 `OnHeavyAttackEnter` 回调和收招用的 `Foot IK`。单手、双手各用自己的蓄力和挥刀剪辑。原 `_hold` 剪辑仍在素材包中。 [玩家基础控制器](../../../Assets/Art/Animator/Player.controller)

### 3.4 左剑与右盾的镜像参数（2026-11-10）

本批不增加状态、不改变过渡。`Player.controller` 新增 Bool 参数 `RightShield`，由玩家动作入口根据实际盾牌槽更新。

| 参数 | 使用参数镜像的状态 |
| --- | --- |
| `L1R0` | `HeavyAttackWindup`、`HeavyAttack`、`RunAttack`、`RollAttack`、`BackStepAttack`、`GuardCounter` |
| `RightShield` | 基础层 `Block`、`CounterBack`，防御层 `Defense`、`Idle` |

左手三连击保留原固定镜像。单持 `JumpAttackLeft` 使用专用副手素材；左槽共持时覆盖为双手跳劈并镜像。

同日追加左右手对称修改：

| 参数 | 当前用途 |
| --- | --- |
| `L1R0` | 左侧攻击为 true，包括左槽共持。选择左分支及镜像共用特殊攻击。 |
| `LeftTwoHand`（Player） | `Ground`、`Jump`、`Fall`、`Land`、`Roll`、`BackJump`、`JumpAttackLeft`、`OnHit`、`Die` 的参数镜像。锁定横移的选片输入同步反向，物理方向不变。 |
| `ExecutionLeft`（Actor） | 敌人 `BackstabDeath`、`RiposteDeath` 按左手处决方向保持倒地姿势。 |

本次不新增状态或过渡。左侧配套处决使用新增镜像 Timeline，与普通 Animator 状态镜像分开处理。当前资源、验证边界见[左右手对称说明](../学习/动作系统_2026-11-10_左右手对称与左手处决.md)。

### 3.5 轻击连段混合（2026-11-10 后续调整）

左右三连击均使用 A→B 0.16 秒、B→C 0.12 秒固定混合，第一轮目标起播进度均为 0；随后共持第三刀改为 0.04，见 3.6。两套持握覆盖共用状态图。开关碰撞事件保持原剪辑时间，Play 隔离检查确认三段开关完整且开启时已结束混合。详见[轻击衔接说明](../学习/动作系统_2026-11-10_轻击连段衔接与攻击窗口.md)。

### 3.6 脚部稳定与共持第三刀起点（2026-11-10 后续修正）

- `RightLightCombo` / `LeftLightCombo` 的六个轻击状态开启 Foot IK；`PlayerController.Awake()` 设置 `Animator.stabilizeFeet=true`。
- 新增 Bool `TwoHanded`，由 `WeaponManager.ChangeDualHands()` 在切换覆盖后写入。`LeftTwoHand` 继续只负责左侧共持镜像。
- 左右 B→C 各有两条互斥转换：`TwoHanded=false` 起播 0；`TwoHanded=true` 起播 0.04。共同保留 Attack、L1R0、0.12 秒固定混合与 0.6864644 退出进度；两条连段都排在 Exit 之前。
- A→B 和收招混合保持上一轮配置，源事件没有改动。Play 隔离检查确认左右单持和共持在 20、30、60、120 FPS 下三段碰撞均开关完整，开启时不在混合中。关卡观感待试玩。
- 详见[轻击连段说明](../学习/动作系统_2026-11-10_轻击连段衔接与攻击窗口.md)第 7 节。

## 4. S0 调研快照

原始快照取自 S0 的 Actor.controller，顺序沿用当时的序列化配置。exit=a/b 分别记录退出时间开关和归一化退出进度，blend 是当时的混合配置值。

### 状态及转换

```text
STATE Stunned motion {fileID: -236268819287650220, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 1
 -> StunnedIdle [] exit=1/0.8928571 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnStunnedEnter 
STATE Attack1HandBLeft motion {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3} mirror 1
 -> Attack1HandCLeft [Attack=true & L1R0=true] exit=1/0.6846711 blend=0.3481195
 -> Exit [] exit=1/0.8369565 blend=0.25
MACHINE Attack
STATE Attack1HandARight motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3} mirror 0
 -> Attack1HandBRight [Attack=true & L1R0=false] exit=1/0.5534474 blend=0.16743189
 -> Exit [] exit=1/0.8333334 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnAttack1HandAEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnUpdate   OnUpdateMessages:   - OnAttack1HandAUpdate 
STATE Roll motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Sprinting Forward Roll.fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.78571427 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnRollEnter 
STATE StunnedIdle motion {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> Exit [] exit=1/0.875 blend=0.25
STATE Lock motion {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> LocalMotion [Lock=false] exit=0/0.664366 blend=0
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnExecuteEnter 
STATE Block motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield impact.fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.67391306 blend=0.099230826
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnBlockEnter 
STATE Idle motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield idle (4).fbx, type: 3} mirror 0
 -> Defense [Defense=true] exit=0/0.8972603 blend=0.08683753
MACHINE Base Layer
 Any -> Lock [Lock=true] exit=0/0.75 blend=0
 Any -> Block [Block=true] exit=0/0.70951194 blend=0.055151135
 Any -> OnHit [OnHit=true] exit=0/0.75000006 blend=0.013077021
 Any -> Die [Die=true] exit=0/0.75 blend=0.25
 Any -> Stunned [Stunned=true] exit=0/0.75 blend=0.25
STATE Die motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield death.fbx, type: 3} mirror 0
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnDieEnter 
MACHINE LocalMotion
STATE Jump motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Jump.fbx, type: 3} mirror 0
 -> Roll [IsGround=true & Forward<1.1] exit=0/0.75 blend=0.25
 -> Ground [IsGround=true] exit=0/0.75 blend=0.1
 -> Fall [] exit=1/0.75 blend=0.09706658
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnJumpEnter 
STATE Attack1HandCRight motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3} mirror 0
 -> Exit [] exit=1/0.82558143 blend=0.25
STATE Defense motion {fileID: 1660466477617088996, path: Assets/Art/Models/YBot/HomeMade/shieldUp 1.fbx, type: 3} mirror 0
 -> Idle [Defense=false] exit=0/0.16666669 blend=0.25
STATE Fall motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Falling Idle.fbx, type: 3} mirror 0
 -> Roll [Roll=true] exit=0/0.6428572 blend=0.25
 -> Ground [IsGround=true] exit=0/0.6428572 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnFallEnter 
STATE Attack1HandBRight motion {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3} mirror 0
 -> Attack1HandCRight [Attack=true & L1R0=false] exit=1/0.6864644 blend=0.26837432
 -> Exit [] exit=1/0.8369565 blend=0.25
STATE Ground motion {fileID: 7877826919108529379} mirror 0
 -> Fall [IsGround=false] exit=0/0.8228347 blend=0.25
 -> BackJump [Roll=true & Forward<0.1] exit=0/0.8228347 blend=0.25
 -> Roll [Roll=true] exit=0/0.82427466 blend=0
 -> Jump [Jump=true] exit=0/0.8228347 blend=0.25
 -> Attack [Attack=true] exit=0/0.754902 blend=0.25
 -> CounterBack [CounterBack=true] exit=0/0.74402726 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnGroundEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMClearSignals   ClearAtEnter:   - Jump   - Roll   - Attack   - OnHit   - Stunned   - CounterBack   ClearAtExit: [] 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnExit   OnExitMessages:   - OnGroundExit 
STATE CounterBack motion {fileID: 5936081455157605705, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> LocalMotion [] exit=1/0.7876459 blend=0.24999994
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnCounterBackEnter 
STATE OnHit motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield impact (3).fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.6428573 blend=0.12820512
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnHitEnter 
MACHINE Defense
STATE Attack1HandALeft motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3} mirror 1
 -> Attack1HandBLeft [Attack=true & L1R0=true] exit=1/0.5534474 blend=0.16560382
 -> Exit [] exit=1/0.8333334 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnAttack1HandAEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnUpdate   OnUpdateMessages:   - OnAttack1HandAUpdate 
MACHINE Stunned
STATE BackJump motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield jump (2).fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.7413793 blend=0.25
 callback   m_Enabled: 0   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnJBackJumpEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: '::'   OnUpdateMessages:   - OnJBackJumpUpdate 
STATE Attack1HandCLeft motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3} mirror 1
 -> Exit [] exit=1/0.82558143 blend=0.25
```

### 子状态机 Attack

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Attack
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: -5620461776085333971}
    m_Position: {x: 350, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 692553518023809241}
    m_Position: {x: 600, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -578182844925211392}
    m_Position: {x: 850, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 8723988983122270374}
    m_Position: {x: 850, y: 260, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -7443582061837146973}
    m_Position: {x: 600, y: 260, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 5851503901902501716}
    m_Position: {x: 350, y: 260, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions:
  - {fileID: -2450436794568011541}
  - {fileID: 8640237956224503991}
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours:
  - {fileID: 2859355339847727341}
  m_AnyStatePosition: {x: 90, y: 30, z: 0}
  m_EntryPosition: {x: 370, y: 140, z: 0}
  m_ExitPosition: {x: 620, y: 130, z: 0}
  m_ParentStateMachinePosition: {x: 520, y: -100, z: 0}
  m_DefaultState: {fileID: -5620461776085333971}
```

### 子状态机 Base Layer

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Base Layer
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 4798325639072264496}
    m_Position: {x: -180, y: 300, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -1075412776059859253}
    m_Position: {x: -410, y: 190, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -3668219171917350042}
    m_Position: {x: 70, y: 200, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 4669191615468142164}
    m_Position: {x: -180, y: 400, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -4509539881530092595}
    m_Position: {x: -410, y: 400, z: 0}
  m_ChildStateMachines:
  - serializedVersion: 1
    m_StateMachine: {fileID: -6377316153157889032}
    m_Position: {x: 70, y: 400, z: 0}
  - serializedVersion: 1
    m_StateMachine: {fileID: -731704319760448605}
    m_Position: {x: 70, y: 300, z: 0}
  - serializedVersion: 1
    m_StateMachine: {fileID: 5982534267932317987}
    m_Position: {x: -180, y: 120, z: 0}
  m_AnyStateTransitions:
  - {fileID: -2051897607419389864}
  - {fileID: -1041096659068763771}
  - {fileID: -6983425534959314808}
  - {fileID: -4882536311788601575}
  - {fileID: 1564790765589946606}
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: -160, y: 200, z: 0}
  m_EntryPosition: {x: 330, y: 310, z: 0}
  m_ExitPosition: {x: 320, y: 210, z: 0}
  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}
  m_DefaultState: {fileID: 768722529208331064}
```

### 子状态机 LocalMotion

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: LocalMotion
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 768722529208331064}
    m_Position: {x: 300, y: 100, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -705272026773296075}
    m_Position: {x: 300, y: 0, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 642343475756091739}
    m_Position: {x: 600, y: 0, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -5609011207895696859}
    m_Position: {x: 600, y: 100, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 6798184785111370699}
    m_Position: {x: 300, y: 210, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 300, y: -100, z: 0}
  m_EntryPosition: {x: 100, y: 0, z: 0}
  m_ExitPosition: {x: 500, y: -100, z: 0}
  m_ParentStateMachinePosition: {x: 30, y: 100, z: 0}
  m_DefaultState: {fileID: 768722529208331064}
```

### 子状态机 Defense

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Defense
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 162458487028366779}
    m_Position: {x: 260, y: 10, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -2378473349639837137}
    m_Position: {x: 260, y: 120, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 50, y: 20, z: 0}
  m_EntryPosition: {x: 50, y: 120, z: 0}
  m_ExitPosition: {x: 500, y: -40, z: 0}
  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}
  m_DefaultState: {fileID: -2378473349639837137}
```

### 子状态机 Stunned

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Stunned
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: -9221816302317227615}
    m_Position: {x: 270, y: 90, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -4632551590239015428}
    m_Position: {x: 530, y: 90, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 60, y: 30, z: 0}
  m_EntryPosition: {x: 60, y: 90, z: 0}
  m_ExitPosition: {x: 550, y: 0, z: 0}
  m_ParentStateMachinePosition: {x: 270, y: 20, z: 0}
  m_DefaultState: {fileID: -9221816302317227615}
```

### 参数与层

```yaml
  m_AnimatorParameters:
  - m_Name: Forward
    m_Type: 1
    m_DefaultFloat: 1
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Right
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: BackJumpVelocity
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: AttackVelocity
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Jump
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Roll
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Attack
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: OnHit
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Die
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Block
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Stunned
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: CounterBack
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: IsGround
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 1
    m_Controller: {fileID: 9100000}
  - m_Name: L1R0
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Defense
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 1
    m_Controller: {fileID: 9100000}
  - m_Name: Lock
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: RollSpeed
    m_Type: 1
    m_DefaultFloat: 1
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  m_AnimatorLayers:
  - serializedVersion: 5
    m_Name: Base Layer
    m_StateMachine: {fileID: -1599803031142037396}
    m_Mask: {fileID: 0}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 0
    m_IKPass: 1
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {fileID: 9100000}
  - serializedVersion: 5
    m_Name: Defense
    m_StateMachine: {fileID: 4957894065094788312}
    m_Mask: {fileID: 31900000, guid: 313cf7c88aebfbe41be7518fe555aab3, type: 2}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 1
    m_IKPass: 0
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {fileID: 9100000}
  m_EvaluateTransitionsOnStart: 1
```

### Assets/Art/Animator/Actor1Hand.overrideController

```yaml
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!221 &22100000
AnimatorOverrideController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Actor1Hand
  m_Controller: {fileID: 9100000, path: Assets/Art/Animator/Actor.controller, type: 2}
  m_Clips: []
```

### Assets/Art/Animator/Actor2Hands.overrideController

```yaml
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!221 &22100000
AnimatorOverrideController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Actor2Hands
  m_Controller: {fileID: 9100000, path: Assets/Art/Animator/Actor.controller, type: 2}
  m_Clips:
  - m_OriginalClip: {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0000out.fbx, type: 3}
  - m_OriginalClip: {fileID: 1660466477617088996, path: Assets/Art/Models/YBot/HomeMade/shieldUp 1.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0001out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield walk.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0200out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield walk (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0201out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield strafe.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0203out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield run (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0501out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield run.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0500out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield strafe (4).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0503out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4000out.fbx, type: 3}
  - m_OriginalClip: {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4001out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4002out.fbx, type: 3}
```

### Blend Tree与入口/收尾行为补充

下列保留源配置，便于核查方向坐标、入口选择和子状态机挂接的收尾回调。

```yaml
# fileID: -2450436794568011541
AnimatorTransition:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: 
  m_Conditions:
  - m_ConditionMode: 2
    m_ConditionEvent: L1R0
    m_EventTreshold: 0
  m_DstStateMachine: {fileID: 0}
  m_DstState: {fileID: -5620461776085333971}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  serializedVersion: 1
```

```yaml
# fileID: -2430938923378319942
BlendTree:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: BlendTree
  m_Childs: []
  m_BlendParameter: Forward
  m_BlendParameterY: Blend
  m_MinThreshold: 0
  m_MaxThreshold: 1
  m_UseAutomaticThresholds: 1
  m_NormalizedBlendValues: 0
  m_BlendType: 0
```

```yaml
# fileID: 2859355339847727341
MonoBehaviour:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 8411e73e86cb988498efcd5f819355c0, type: 3}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::FSMOnExit
  OnExitMessages:
  - OnAttackExit
```

```yaml
# fileID: 7877826919108529379
BlendTree:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Ground
  m_Childs:
  - serializedVersion: 2
    m_Motion: {fileID: 8943612588035411156, guid: b96c15486a70bbc4d9c35cffa9506aa2, type: 3}
    m_Threshold: 0
    m_Position: {x: 0, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 06ecddf80773d7047b67421c49f71b44, type: 3}
    m_Threshold: 1
    m_Position: {x: 0, y: 1}
    m_TimeScale: 1.2
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ff39722c6e51da1449fe51444d6d38ff, type: 3}
    m_Threshold: 2
    m_Position: {x: 0, y: 2}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: f20256b87f75e404da97ffb66d093a21, type: 3}
    m_Threshold: 3
    m_Position: {x: 0, y: -1}
    m_TimeScale: 1.2
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ca128265afc9a4e4bb61b76cbf43939a, type: 3}
    m_Threshold: 4
    m_Position: {x: 0, y: -2}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 64e114b258e0f374b9a9bee15fecfa49, type: 3}
    m_Threshold: 5
    m_Position: {x: 1, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 1a691e0ad9c30f249905effc398e6372, type: 3}
    m_Threshold: 6
    m_Position: {x: 2, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 64e114b258e0f374b9a9bee15fecfa49, type: 3}
    m_Threshold: 7
    m_Position: {x: -1, y: 0}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 1a691e0ad9c30f249905effc398e6372, type: 3}
    m_Threshold: 8
    m_Position: {x: -2, y: 0}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ca128265afc9a4e4bb61b76cbf43939a, type: 3}
    m_Threshold: 9
    m_Position: {x: -2.01, y: -2.03}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  m_BlendParameter: Forward
  m_BlendParameterY: Right
  m_MinThreshold: 0
  m_MaxThreshold: 9
  m_UseAutomaticThresholds: 0
  m_NormalizedBlendValues: 0
  m_BlendType: 2
```

```yaml
# fileID: 8640237956224503991
AnimatorTransition:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: 
  m_Conditions:
  - m_ConditionMode: 1
    m_ConditionEvent: L1R0
    m_EventTreshold: 0
  m_DstStateMachine: {fileID: 0}
  m_DstState: {fileID: 5851503901902501716}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  serializedVersion: 1
```
