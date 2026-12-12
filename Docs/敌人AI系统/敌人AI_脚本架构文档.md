# 敌人AI脚本架构文档

> 定位：持续维护的当前代码说明，登记敌人状态、参数归属、主要方法、动画/伤害/导航接入边界。
> 核对基准：2026-11-04工作树源码、SampleScene和现有资源。进度与验收见[阶段开发任务](第一批/开发/敌人AI_阶段开发任务.md)、[A7收尾与验收](第一批/开发/敌人AI_A7_收尾与验收.md)；本文不重复把历史验收清单登记为全部通过。
> 总入口：[Docs首页](../README.md)；共用角色基础见[项目脚本架构文档](../项目归档_20261111/项目脚本架构文档.md)，效果实现见[渲染架构](../渲染/渲染与场景设计_脚本架构文档.md)。

## 1. 当前范围与目录

敌人第一版使用EnemyController内部枚举选择待机、巡逻、追击、单次攻击、等待和返回。EnemyController继承ActorController，复用动画、模型朝向、刚体运动和根运动；EnemyInput保存方向供共用代码读取。项目没有另建行为树、通用AI调度器或敌人ScriptableObject配置资产。

| 目录或资源 | 用途 |
| --- | --- |
| [Assets/Scripts/Controller](../../Assets/Scripts/Controller) | EnemyController决策；ActorController共用运动；PlayerController是玩家入口，不处理敌人决策 |
| [Assets/Scripts/Input](../../Assets/Scripts/Input) | EnemyInput继承UserInputInterface，保存方向、强度和普通动作字段 |
| [Assets/Scripts/Manager](../../Assets/Scripts/Manager) | ActorManager连接生命、武器、战斗、交互和Timeline；不另存AI状态 |
| [Assets/Scripts/FSM](../../Assets/Scripts/FSM) | Animator的进入、退出和更新消息桥接；不是EnemyState状态机的另一份实现 |
| [Assets/Art/Animator](../../Assets/Art/Animator) | Actor.controller、Actor1Hand/Actor2Hands覆盖控制器，驱动Ground、Attack、Die及动画事件 |
| [SampleScene.unity](../../Assets/UnityDefaults/Scenes/SampleScene.unity) | 当前可核对的EnemyHandle实例、玩家引用、三个巡逻点、NavMeshSurface及导航数据连接 |
| [Assets/Scripts/Effects](../../Assets/Scripts/Effects) | 血液和可选死亡消融，只承接已经发生的伤害/死亡 |
| [Assets/Scripts/Save](../../Assets/Scripts/Save) | SaveGameManager休息/死亡后重载场景，间接刷新场景敌人 |

当前敌人配置在场景组件上，不从独立Enemy prefab或配置SO加载行为参数。本文确认SampleScene中的实例，不把所有旧场景、恢复场景或学院街区变体写成已迁移。

## 2. 数据所有权

| 数据 | 当前所有者 |
| --- | --- |
| 行为状态、玩家目标、出生点 | 每名EnemyController的currentState、player、spawnPosition；出生点在Awake记录，重新启用不改为当前所在位置 |
| 巡逻进度与等待 | 同一实例的patrolPoints、patrolPointIndex、patrolWaitEndTime；BeginPatrol从0号点重新开始 |
| 导航路径与重算时间 | navigationPath、pathCorners、pathCornerIndex、nextPathRefreshTime；没有NavMeshAgent替角色移动 |
| 攻击等待、最近一次中断 | recoveryEndTime、interruptionFrame；使用Time.time和当前帧号，暂停时等待不会按现实时间跳过 |
| 待处理攻击者 | pendingDamageAttacker只记住player造成的实际非致命伤害；恢复可行动后消费，不是仇恨列表 |
| 本帧方向 | EnemyInput.DirectionVector/DirectionMagnitude/DirectionForward/DirectionRight；SetMoveDirection写入，StopMovement清除 |
| 速度、推力、根运动、死亡/处决标志 | ActorController及其继承实例；FixedUpdate统一应用刚体运动；AI不复制运动数据 |
| HP、武器攻击力与伤害开启窗口 | StateManager、WeaponData、WeaponManager；行为状态Attack不等于伤害碰撞体已经开启 |

每名敌人有自己的路径与计时字段，但共享玩家引用、巡逻点或动画/材质资源仍由场景接线决定；实例字段独立不能代替双敌人实际运行验收。

StateManager.Start会执行HP=MaxHP。SampleScene敌人保存的MaxHP为100、HP为2000，但正常启动会先重设为100；Inspector中的序列化HP不是启动后的最终生命值。

## 3. 当前脚本清单

| 脚本 | 当前职责与主要入口 | 直接依赖/连接 |
| --- | --- | --- |
| [EnemyController.cs](../../Assets/Scripts/Controller/EnemyController.cs) | Awake/Start/OnEnable初始化，Update决定行为，FixedUpdate前检查中断；NotifyDamageReceived记攻击者；CanEnemyMove限制运动；重写IssueTrigger、IssueBool和OnAttackExit接中断/等待 | EnemyInput、ActorController、NavMesh、ActorManager及各Manager |
| [EnemyInput.cs](../../Assets/Scripts/Input/EnemyInput.cs) | OnEnable清RB和方向；OnDisable清方向；SetMoveDirection和StopMovement供控制器调用 | UserInputInterface普通字段；不采集玩家按键、不选择状态、不改刚体 |
| [ActorController.cs](../../Assets/Scripts/Controller/ActorController.cs) | UpdateCommonMovement准备动画/方向/速度；FixedUpdate应用位移；TryLightAttack提交触发器；StopOrdinaryMovement与ClearAttackMotion分别清普通运动和攻击残余 | Rigidbody、CapsuleCollider、PlayerModel.Animator、PI；支持派生控制器 |
| [CameraController.cs](../../Assets/Scripts/Controller/CameraController.cs) | Start从角色取得同一份PI；维护共用LockState和既有镜头层级连接。IsEnemy=true时不操作玩家主相机，也不读取玩家专用视角请求 | ActorController更新动画/转向、ActorManager.Die仍直接读取此引用；不是AI的视野发现器 |
| [ActorManager.cs](../../Assets/Scripts/Manager/ActorManager.cs) | Awake通过Bind连接Manager；TryDamage、HitOrDie处理实际伤害；Die处理死亡；DoAction提交交互 | StateManager、BattleManager、WeaponManager、DirectorManager、InteractionManager；只为Player绑定背包 |
| [StateManager.cs](../../Assets/Scripts/Manager/StateManager.cs) | 保存HP/MaxHP，ChangeHP修改生命；读取角色状态供伤害及动画判断 | ActorManager，不维护EnemyState |
| [WeaponManager.cs](../../Assets/Scripts/Manager/WeaponManager.cs)、[WeaponController.cs](../../Assets/Scripts/Controller/WeaponController.cs) | 管理左右手武器和伤害碰撞体；WeaponEnable/Disable连接动画窗口；GetAtk、GetSwingDirection提供伤害及喷血方向输入 | WeaponData、Animator事件、ActorManager；受停用/死亡/处决/Lock限制时不能被旧事件重开伤害 |
| [BattleManager.cs](../../Assets/Scripts/Manager/BattleManager.cs) | OnTriggerEnter接收武器进入身体；计算攻击/弹反几何和命中信息；HasClearAttackPath检查Ground/Obstacle连线 | Sensor身体触发器、WeaponController、ActorManager.TryDamage |
| [FSMOnEnter.cs](../../Assets/Scripts/FSM/FSMOnEnter.cs)、[FSMOnExit.cs](../../Assets/Scripts/FSM/FSMOnExit.cs)、[FSMOnUpdate.cs](../../Assets/Scripts/FSM/FSMOnUpdate.cs) | Unity的StateMachineBehaviour回调按配置用SendMessageUpwards向角色发送动画消息 | Actor.controller上的消息数组，例如OnAttackExit、OnDieEnter |
| [RootMotionController.cs](../../Assets/Scripts/Controller/RootMotionController.cs) | OnAnimatorMove把animator.deltaPosition通过OnUpdateRootMotion消息交给角色 | 模型Animator、ActorController；不独立再移动一次敌人 |
| [OnGroundSensor.cs](../../Assets/Scripts/OnGroundSensor.cs) | 检查地面并发送落地相关消息 | 共用角色动画/运动，不决定是否发现玩家 |
| [InteractionManager.cs](../../Assets/Scripts/Manager/InteractionManager.cs)、[DirectorManager.cs](../../Assets/Scripts/Manager/DirectorManager.cs) | 选择有效交互；导演检查处决条件、锁双方、播放Timeline并在命中时结算/结束时收尾 | EventCasterManager、ActorManager、StabPlayable轨道及ActorController处决入口 |
| [EnemyDeathDissolve.cs](../../Assets/Scripts/Effects/EnemyDeathDissolve.cs)、[BloodHitEffect.cs](../../Assets/Scripts/Effects/BloodHitEffect.cs) | 可选死亡后消融和实际扣血后喷血 | ActorManager调用；AI本身不负责粒子与Shader参数 |
| [SaveGameManager.cs](../../Assets/Scripts/Save/SaveGameManager.cs) | 玩家死亡Respawn或休息时重载当前保存场景并恢复玩家与持久场景记录 | SceneManager；敌人因重新创建场景实例刷新，不是AI定时复活 |

## 4. EnemyController字段、状态与方法

### 4.1 Inspector参数和当前配置

下面数值同时见源码默认值和当前SampleScene的EnemyController序列化值；运行中仍以当前实例为准。

| 参数 | 值与作用 |
| --- | --- |
| player | 指向PlayerHandle根Transform；HasValidTarget还要求目标启用且存活 |
| detectionDistance / viewAngle | 8米、前方总角度120度；角度使用PlayerModel.forward，发现还需无遮挡 |
| disengageDistance / activityRadius | 双方距离超过12米或敌人离出生点超过20米时，Chase转Return |
| patrolPoints / patrolWaitDuration / patrolArrivalDistance | 场景绑定3点；每点等2个游戏秒；水平到达阈值0.5米，还需导航直线可达 |
| returnArrivalDistance | 0.5米；返回到达也需要导航直线可达 |
| stoppingDistance / resumeDistance | 2米停追、超过2.5米重新走，减少距离边缘反复启停；要求导航直线可达才进入近处停追 |
| attackDistance / recoveryDuration | 2米内可尝试一刀；正常退出后额外等1.5个游戏秒；不是自动连段 |
| pathRefreshInterval / cornerReachDistance | 每0.5个游戏秒重算一次路径；水平距拐点超过0.15米才继续朝该拐点走 |

### 4.2 六种行为状态

| 状态 | 进入与主要离开条件 |
| --- | --- |
| Idle | 无巡逻点或停止行为；满足发现条件后Chase；死亡也停在Idle，但仍由IsDead禁止行动 |
| Patrol | BeginPatrol选择0号点；依序到达、等待并循环；发现/受伤后Chase，离出生范围过远则Return |
| Chase | 沿路径靠近；符合出招条件则Attack；距离或自身活动范围越界则Return |
| Attack | TryLightAttack成功提交一次Attack触发器后进入；正常动画退出或取消才开始Recover |
| Recover | 原地等待到recoveryEndTime；允许行动且等待结束后重新Chase，再判断目标/出招/移动 |
| Return | 走回Awake出生点；到达后BeginPatrol；重新发现或受伤后可再次Chase，但需满足活动范围限制 |

发现或受伤重新追击时，敌人和玩家都需位于出生点activityRadius内。已经Chase时不再每帧要求前方视野；仅玩家跨过出生点20米边界，不单独强迫仍在范围内且相距不超过12米的敌人立即返回。

### 4.3 方法按职责阅读

| 方法 | 条件、动作与调用方 |
| --- | --- |
| Awake / Start | Awake缓存EnemyInput、指定PI、记录出生点并new NavMeshPath后调用base.Awake；Start关闭防御及武器伤害，用DataBase/WeaponFactory初始化现有右手Sword的攻击数据，不创建敌人背包 |
| OnEnable / OnDisable | 启用清攻击者与方向；远离原出生点则BeginReturn，否则BeginPatrol；停用InterruptActions并清状态/待处理攻击者 |
| Update / FixedUpdate | 处决接管时直接返回；否则Update先清方向、处理限制，再选择行为并调用base.Update；FixedUpdate再检查限制，必要时停普通运动，非Attack清攻击残余并关伤害，最后base.FixedUpdate |
| UpdateState / CanSeePlayer / HasValidTarget | 分别判断状态转换、前方视野与一条物理遮挡线、目标有效性；不把导航连线当视野线 |
| TryStartAttack / UpdateModelRotation | 检查Chase、canAttack、水平距离、导航直线、身体遮挡和TryLightAttack；成功后固定根和模型朝向、停止移动、清路径、设Attack；Attack期间不持续追着目标转向 |
| OnAttackExit / BeginRecovery | 动画退出消息先调用基类，仅向模型发送WeaponDisable关闭伤害；再在状态仍为Attack时记额外等待。输入/移动/攻击许可由OnGroundEnter恢复；未处于Attack时BeginRecovery不改状态 |
| IssueTrigger / IssueBool | OnHit、Stunned、Block、Die触发器或Lock=true先InterruptActions，再调用基类提交Animator参数 |
| InterruptActions / UpdateInterruptions | 清输入、路径、普通移动、攻击位移、Attack触发器和武器伤害；当前Attack进入Recover。UpdateInterruptions分别处理死亡、目标失效、输入/动画/Lock限制 |
| NotifyDamageReceived / ReactToDamage | 前者只记player攻击者；后者在可行动且等待结束后消费一次，检查目标和双方活动范围，再追击或返回 |
| BeginReturn / UpdateReturnMovement | 记录Return、清路径；水平到达且导航直线可达后BeginPatrol，否则沿出生点路径移动 |
| BeginPatrol / UpdatePatrolMovement | 重置0号点及停留时间；检查活动范围、空配置、等待结束、无效点及到达；空/越界点跳到下一点，路径不可达则停住等待重算 |
| ClearNavigationPath / RefreshNavigationPath | 清拐点与刷新时间；在双方1米范围SamplePosition后CalculatePath，只保存PathComplete，从第1个拐点开始 |
| TryGetNavigationDirection / HasDirectNavigationPath | 前者按刷新时间取路径并逐个跳过到达的拐点，输出单位水平方向；后者SamplePosition后NavMesh.Raycast检查可否在网格内直走 |
| CanEnemyMove / CanActOnGround | 仅Return、Patrol或有效目标Chase可普通移动；还要求组件/输入开启、存活、非暂停、非中断当帧、非移动锁与Lock、Base Layer当前及过渡目标允许Ground |

## 5. 生命周期、动画消息与普通调用

```text
Unity分别调用Update和FixedUpdate
  Update → UpdateInterruptions → CanActOnGround
    → 等待结束 → ReactToDamage → UpdateState
    → 巡逻/返回/尝试攻击/追击 → EnemyInput保存方向
    → base.Update → UpdateCommonMovement准备动画、朝向、速度
  FixedUpdate → 再查中断/运动许可 → base.FixedUpdate应用刚体

Animator进入/退出/更新状态
  → FSMOnEnter / FSMOnExit / FSMOnUpdate
  → SendMessageUpwards → ActorController或EnemyController相应方法
Animator.OnAnimatorMove → RootMotionController → OnUpdateRootMotion保存位移
```

Update不调用FixedUpdate。NotifyDamageReceived是ActorManager直接调用的普通方法；OnAttackExit是Animator退出后发送的消息；WeaponEnable/Disable由动画伤害窗口调用。它们不是同一种事件，也不表示“进入Attack状态时立即扣血”。

ActorManager.Awake还会登记OnAction的DoAction监听；登记不是立即执行交互。玩家请求交互后，InteractionManager选择有效事件，DirectorManager才可能执行处决。

Animator进入Ground时，通过FSMOnEnter调用ActorController.OnGroundEnter，恢复PI.inputEnabled、解除isMovementLocked并设置canAttack=true；OnAttackExit不承担这项恢复。AI的Recover额外等待与Animator回到Ground是两项条件，都允许后才会重新行动。

## 6. 跟踪核心流程与系统边界

### 6.1 一次巡逻、发现、追击与返回

1. Awake固定spawnPosition，OnEnable从BeginPatrol开始；没有点就Idle。
2. 巡逻方向由TryGetNavigationDirection生成，EnemyInput保存，共用运动在物理帧执行。到点需满足距离和NavMesh.Raycast，两者通过后才开始停留。
3. Idle/Patrol/Return中，双方在活动范围、玩家在8米和视角内且Ground/Obstacle连线无遮挡时，清旧路径并Chase。
4. 已发现后可绕墙追击，不因每帧失去视线立即退出；完整路径缺失时不直穿障碍，停住等下次重算。
5. 双方超过12米或敌人越出生范围时Return，沿网格返回；到点后重新从0号巡逻点开始，不回血。

### 6.2 一次挥刀、实际伤害与等待

EnemyController.TryStartAttack检查水平2米、导航直线和BattleManager.HasClearAttackPath，随后TryLightAttack只设置Animator手别和Attack触发器。动画进入攻击段、开启武器碰撞体后，受击方BattleManager.OnTriggerEnter把武器、命中位置/方向和几何判断交给ActorManager.TryDamage；后者再检查遮挡、格挡/弹反与伤害条件，最终HitOrDie改HP。

实际掉血触发BloodHitEffect；非致命伤害可通知受击敌人的NotifyDamageReceived。出刀后玩家跑远不会单独取消这刀；动画正常退出时OnAttackExit关闭伤害并进入Recover，额外等待后重新判断位置。AI没有自行连续发送连段信号。

### 6.3 受击、处决、死亡与刷新

- 受击/硬直/格挡/死亡：ActorManager提交相应触发器，敌人重写入口先InterruptActions。攻击被取消后清旧触发器、位移与伤害，防止恢复时补发旧刀。
- 受伤发现：只有实际掉血且仍存活才记攻击者；恢复Ground及攻击等待后消费，不在受击动画中强行追击。
- 处决：玩家DoAction选目标 → DirectorManager.BeginExecution检查并使双方ActorController.BeginExecution接管 → DirectorManager.Update比较playableDirector.time与executionHitTime，到时调用一次ApplyExecutionDamage复用HitOrDie，可延迟死亡 → stopped回调EndExecution解除接管，必要时补结算已到时伤害并进入死亡。处决伤害由导演检查时间，不是StabPlayable轨道回调直接扣血；该轨道的Lock消息是另一条既有连接，不能用手动勾Lock替代完整处决验证。
- 死亡：ActorManager.Die关闭输入、设置IsDead，AI停止旧动作。若有EnemyDeathDissolve，则等待Die动画后消融并隐藏；缺少该效果时不能推断敌人会自动消失。
- 刷新：EnemyController不复活自己；SaveGameManager休息或玩家死亡后重载场景，重新生成场景敌人。没有敌人击杀持久记录或掉落流程接入本AI。
- 暂停：背包/菜单暂停世界时Time.timeScale为0，普通移动不允许，巡逻与恢复等待基于Time.time；AI不接收玩家背包按键，也不创建自己的InventoryManager。

## 7. 场景组件、导航与资源配置

SampleScene中的EnemyHandle根物件使用EnemyController、EnemyInput、ActorManager、Rigidbody、CapsuleCollider及生命/导演组件；模型承接Animator、RootMotionController和WeaponManager；Sensor承接战斗/交互检测。EnemyController还引用自身CameraHandle/CameraPosition层级上的CameraController，当前IsEnemy=1；它仍为共用运动和死亡流程提供锁定状态连接，不能因敌人不控制玩家镜头就删除引用。ActorManager.Bind可补建并建立Manager双向引用，因此不能只按场景中预先序列化组件数量判断运行时完整结构。不要在EnemyController旁再挂一份ActorController。

当前三个巡逻点Transform由场景引用，点位应放在导航内部并独立于敌人根，避免跟随敌人运动。导航由SampleScene的NavMeshSurface提供，使用AI Navigation 2.0.12，收集Ground/Obstacle的实体碰撞体（layer mask=4160），引用[NavMesh-NavigationGeometry.asset](../../Assets/UnityDefaults/Scenes/SampleScene/NavMesh-NavigationGeometry.asset)。固定障碍/收集设置变化需要重新烘焙；移动空巡逻点无需烘焙。静态引用存在不等于本轮重新烘焙或验证了路径。

物理视野与伤害遮挡使用[TagManager](../../ProjectSettings/TagManager.asset)的Ground、Obstacle；角色和武器使用各自层/Weapon标签。视野与伤害检查的是双方根位置上方1米的一条线，不保证低矮箱体挡住视线/刀刃。NavMesh.Raycast检查网格直行，不能替代Physics.Linecast。

动画依赖Ground、Defense层、Attack触发器、Die状态以及攻击退出消息；EnemyController.Start直接读取Defense层并关闭防御。右手已有剑Collider和Resources中的Sword定义必须正确，初始化失败只警告并返回，不会自动生成另一套武器。骨骼、动画覆盖与武器引用的完整接线以当前SampleScene为准，不把文档默认值当作新敌人自动装配流程。

武器数据由DataBase读取[weaponData.json](../../Assets/Resources/weaponData.json)，WeaponFactory使用[Sword.prefab](../../Assets/Resources/Sword.prefab)等Resources定义；敌人Start初始化的是场景中已有右手剑。处决StabFront引用[StabTimeline.playable](../../Assets/Art/Timelines/StabTimeline.playable)，运行时由DirectorManager创建Timeline副本，避免多个角色改同一份轨道绑定。

## 8. 验证、已知限制与维护

本轮只静态核对，不编译、不操作Unity、不修改导航、场景、Animator或运行脚本。A7已有七项实际检查，但未覆盖整张清单；返回重发现、活动边界、墙体遮挡、受击/弹反/处决、双敌人独立状态等没有在A7这一轮逐项验证，不扩大为全部通过；也没有Player Build结果。详见[A7实际结果](第一批/开发/敌人AI_A7_收尾与验收.md#4-a7-2实际结果与当前交付状态)。

已知边界：没有动态避障、群体协作、听觉、搜索最后位置、随机漫游、Boss阶段和自动连段。巡逻曾在网格边缘出现“PathComplete但到达直线检查不通过”，调整点位后循环通过；Play热重载曾丢失navigationPath，当前未实现热重载恢复。两项都不是本文修复的功能。

仍待确认：学院街区等其他关卡是否完成同等敌人/导航接线、完整目标平台构建结果，以及没有逐项运行证据的中断/多敌人组合；保持“当前未反馈异常、未逐项验证”的原状态。后续若修改行为条件、动画消息、伤害窗口或场景绑定，更新本文对应入口和边界，进度仍维护在阶段任务。

目录核查与独立审查结果见[整理与交叉审查记录](../项目归档_20261111/渲染与敌人AI_架构文档整理与交叉审查.md)。


## 9. 第二批验收项目实现与接入状态

本节的专用控制器、动作图和行为树来自「敌人动作验收」，仍待合入主项目。主项目通用实现见前八节，各阶段的实测、出处和接入依赖见[实施与合并边界](第二批/开发/敌人动作验收_实施与合并边界.md)。原[阶段开发计划](第二批/开发/敌人动作状态机_阶段开发计划.md)保留迁移前的估计和安排。

| 职责 | 验收项目入口 |
| --- | --- |
| 战况采样与选招 | [GreatswordCombatBrain](../../../敌人动作验收/Assets/Scripts/Controller/GreatswordCombatBrain.cs)采集距离、朝向、遮挡和动作状态。[GreatswordDecisionTree](../../../敌人动作验收/Assets/Scripts/Controller/GreatswordDecisionTree.cs)维护判断规则，[GreatswordBehaviorTasks](../../../敌人动作验收/Assets/Scripts/Controller/GreatswordBehaviorTasks.cs)执行 Behavior Designer 条件和行动节点。[石像行为树](第二批/开发/敌人AI_B5_石像验收.md)使用独立的 GolemCombatBrain 和节点。 |
| 动作接收与执行 | [GreatswordEnemyController](../../../敌人动作验收/Assets/Scripts/Controller/GreatswordEnemyController.cs)和 [GolemEnemyController](../../../敌人动作验收/Assets/Scripts/Controller/GolemEnemyController.cs)处理出招许可、Animator 参数、刚体位移和中断。大剑兵的 AimComboStrike 记录每段玩家位置，实际窗口开启后固定本刀朝向。 |
| 伤害与中断 | 动画事件调用 [WeaponManager](../../../敌人动作验收/Assets/Scripts/Manager/WeaponManager.cs)开启和关闭攻击盒，[BattleManager](../../../敌人动作验收/Assets/Scripts/Manager/BattleManager.cs)与 ActorManager 执行遮挡、命中去重和伤害结算。石像按拳脚或投石选择命中源，并在韧性触发时清理当前攻击。 |
| 手动收剑验收 | [EnemyCombatB4Panel](../../../敌人动作验收/Assets/Scripts/Testing/EnemyCombatB4Panel.cs)摆位和提交手动请求。[GreatswordRecoveryPreview](../../../敌人动作验收/Assets/Scripts/Testing/GreatswordRecoveryPreview.cs)先安装覆盖器，再调用原出招接口。Animator 求值后协调右手与剑并处理收势。R9–R12 下劈二专用曲线只由该覆盖器启用。 |
| Play 验证 | [EnemyB5CombatPlayCheck](../../../敌人动作验收/Assets/Editor/EnemyB5CombatPlayCheck.cs)走实际面板入口，记录片段、状态混合、刚体、骨盆、刀尖、剑面、伤害盒和扣血。R9–R12 当时的普通 E03/W16 下劈使用刀身中央 35% 判定，R9–R12 收剑面板的下劈二在有效段将同等长度移向护手。 |

自动选招与手动面板共享动作入口。行为树登记出招请求，控制器接受请求后开始动作，Animator 发出动画事件，运动与伤害系统各自执行，最后由动作入口反馈完成或中断。

## 9.1 大剑兵攻击窗口的历次验收

已在敌人动作验收工程验证，待主工程接入。下列五步摘自[验收工程架构原文](../../../敌人动作验收/Docs/敌人行为树/敌人行为树_脚本架构文档.md)，保留 R9–R12 收剑面板的执行顺序。

1. 自动选招由 GreatswordCombatBrain 提交。手动点击收剑按钮时，GreatswordRecoveryPreview 先安装临时动画覆盖器，再从 TryStartMove 或 TryPreviewAirAction 提交动作。
2. GreatswordEnemyController 设置 Animator 参数。连招前摇事件调用 AimComboStrike 锁定当时的玩家位置，开窗时停止本刀的转向。
3. WeaponManager 根据动画中的 OpenGreatswordWindow 和 WeaponDisable 事件开关武器碰撞盒。三种跃劈使用刀身长度的 35% 作为判定段。普通入口采用中央段。收剑面板中的下劈 2 自 R9 起在伤害段将同样长度的判定移向护手，关窗后归位。
4. 大剑兵接地后完成原末段与收势。GreatswordRecoveryPreview 的骨盆补偿作用于模型姿势，刚体位置由 GreatswordEnemyController 更新。
5. Unity 编辑模式可从 Tools → Enemy 运行现有检查。收剑覆盖与下劈落地检查会保存实际片段、刚体、骨盆、刀尖、剑面、碰撞盒和扣血记录。检查的具体场景、站位和结果以各轮记录为准。

后续 B5 实测中，W16 改用半径 0.20 米的整刃胶囊。动画事件控制开关窗，GreatswordBladeSweep 沿相邻剑位补扫，同一刀对同一目标只结算一次。四连斩 4 第三段关剑身判定，由右脚踏地单独结算；配对处决沿用独立定时结算。各轮旧窗口、摆位与逐段 Console 原文见[B5 Boss 攻击验收](第二批/开发/B5%20Boss攻击验收.md)。
