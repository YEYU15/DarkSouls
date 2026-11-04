# 敌人AI A6-2：活动范围、返回与重新追击

前置：用户反馈A6-1已经验证，并确认返回途中可以重新发现玩家，恢复追击和攻击。本批不采用最初讨论的“返回途中不再追击”规则。

本批生产代码只修改EnemyController，新增Return状态、两个Inspector参数、出生位置记录，以及BeginReturn和UpdateReturnMovement。复用原导航、动画和刚体移动，不添加场景组件，不回血，不实现巡逻。

当前A6-3已增加固定巡逻：没有配置巡逻点时，本文的返回后待机行为不变；配置了巡逻点时，完成返回后从第0个点重新巡逻，见[A6-3分节学习](敌人AI_A6-3_分节学习.md)。本文保留A6-2接入时的学习流程。

## 先看本批方法怎样连接

```text
Unity调用已有Awake
    → spawnPosition = transform.position：记住出生位置

Unity调用已有Update
    → 原行动条件允许时调用UpdateState
        → Chase：玩家超过12米，或敌人离出生位置超过20米
            → 新增BeginReturn：进入Return并清除旧追击路径
        → Idle / Return / Patrol：双方在活动范围内，玩家通过8米、视野与遮挡检查
            → 进入Chase，清除旧返回路径
    → 仍为Return：新增UpdateReturnMovement
        → 接近出生位置且导航直线畅通：调用BeginPatrol并停止普通移动
            → 有巡逻点从0号点重新Patrol，没有巡逻点则Idle
        → 否则：TryGetNavigationDirection(spawnPosition, out direction)
            → 到刷新时间：RefreshNavigationPath(destination)
            → EnemyInput.SetMoveDirection：保存返回方向
    → 已恢复Chase：原TryStartAttack / UpdateChaseMovement
        → 导航方法传入player.position，不再传出生位置

Unity另行调用已有FixedUpdate
    → CanEnemyMove允许Return移动；仍须通过原行动条件
    → 原ActorController.FixedUpdate把速度和位移交给刚体
```

箭头都是普通方法调用；Awake、Update和FixedUpdate由Unity调用，没有新增事件或监听。Update决定行为和方向，FixedUpdate才实际移动刚体，返回不是第二套物理移动。

## 第一节：出生位置在哪里记录，什么时候开始返回

调用关系：Awake记录spawnPosition；UpdateState的Chase分支 → BeginReturn。

源码：[Awake](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:103)、[UpdateState](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:236)、[BeginReturn](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:428)。

spawnPosition是Awake时敌人根物体的世界坐标，不是玩家位置，也不是世界原点。这里只记一次；停用后重新启用敌人控制器，不会把途中位置覆盖成新的出生位置。OnEnable发现敌人不在出生位置附近时，会进入Return。

两个距离的对象不同：

- disengageDistance默认12米：比较敌人与玩家的三维距离，玩家跑远后停止追击。
- activityRadius默认20米：比较敌人与出生位置的三维距离，防止玩家把敌人一直引走。

两个条件满足任意一个，Chase分支就调用BeginReturn。BeginReturn只做三件事：进入Return、清除近距离停止标记、清除旧导航路径。下一次寻路必须走向出生位置，不能继续沿旧路径追玩家。

20米是触发返回的行为边界，不是刚体碰不到的隐形墙，也不会把敌人瞬移到范围内。已经提交的攻击仍按原节奏挥完并等待；恢复判断后再决定返回。没有因为加入返回功能重写攻击推力和物理碰撞。

## 第二节：返回怎样复用原导航

调用关系：Update → UpdateReturnMovement → HasDirectNavigationPath / TryGetNavigationDirection → RefreshNavigationPath。

源码：[UpdateReturnMovement](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:436)、[TryGetNavigationDirection](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:543)、[RefreshNavigationPath](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:521)。

UpdateReturnMovement先看敌人是否接近出生位置。水平距离不超过returnArrivalDistance（默认0.5米），而且HasDirectNavigationPath(spawnPosition)确认中间没有已烘焙导航边界阻挡，才完成返回。导航直线检查避免隔着薄墙、距离很近时提前停在错误的一侧。

当前完成后调用A6-3新增的BeginPatrol重置下标、停留时间和路径：有巡逻点则从0号点重新Patrol，没有巡逻点则Idle；随后调用StopOrdinaryMovement停下，不修改生命值。A6-2首次交付时只有返回后待机。未到达时，把spawnPosition交给TryGetNavigationDirection。

原来的三个导航方法现在都接收Vector3 destination，表示“这次要走到哪里”：

| 调用位置 | 传入的目标位置 | 用途 |
| --- | --- | --- |
| UpdateChaseMovement | player.position | 沿导航路径追击玩家 |
| UpdateReturnMovement | spawnPosition | 沿导航路径返回出生位置 |
| TryStartAttack | player.position | 检查能否沿导航直线接近玩家 |
| UpdatePatrolMovement（A6-3新增） | 当前巡逻点.position | 沿同一套导航走向固定巡逻点 |

HasDirectNavigationPath不计算完整路径；TryGetNavigationDirection读取拐点，刷新到期才调用RefreshNavigationPath。搜索半径1米、完整路径判断、0.5秒刷新和原刚体移动规则都没有重写。没有完整返回路径时保留Return并停住，等下次刷新，不沿直线撞墙，也不瞬移回去。

## 第三节：返回途中看见玩家后怎么恢复战斗

调用关系：UpdateState的Return分支 → 原CanSeePlayer → 进入Chase并清路径 → 原攻击或追击流程。

源码仍看第一节的UpdateState，再看[CanSeePlayer](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:266)。

Return和Idle共用发现条件：玩家在8米内、模型前方120度且身体之间没有Ground或Obstacle层遮挡。还要求敌人与玩家都在出生位置20米范围内；玩家留在范围外时，敌人继续返回，避免刚回到边界内就追出去、下一帧又返回。

发现成功后先进入Chase，清除近距离停止标记和旧返回路径。随后走原TryStartAttack：玩家已经在2米内且其他攻击条件允许，就可以在这一帧提交攻击；否则重新计算通往玩家的路径。不是只能站在返回路线中挥一刀，也不是无条件忽略视野去追击。

已经重新进入Chase后，不再每帧要求玩家处于视野内，仍沿用A6-1的追击规则；超过12米丢失距离或敌人越过20米活动范围时，再开始返回。

## 第四节：返回时受击、死亡或玩家失效怎么办

调用关系：原IssueTrigger / IssueBool → InterruptActions；原Update / FixedUpdate → UpdateInterruptions及CanEnemyMove。

返回途中受到攻击、弹反或Timeline锁定，仍调用原InterruptActions清方向、速度、攻击位移和路径。BeginRecovery只对Attack生效，所以不会把Return误改成Recover。受击或锁定结束、回到可行动Ground后，敌人继续判断返回或重新追击。

A6-4补充：当前玩家实际打伤敌人且敌人存活时，HitOrDie会调用NotifyDamageReceived记住攻击者。恢复行动后，ReactToDamage检查双方是否仍在20米活动范围内；范围内直接恢复追击，不要求玩家进入前方视野。原攻击等待仍生效，详见[A6-4分节学习](敌人AI_A6-4_分节学习.md)。

敌人自己死亡：取消动作并进入Idle，不再返回。玩家死亡、停用或引用丢失：原来正在战斗的远处敌人开始返回，已经Return或Patrol的敌人不因目标失效取消移动；返回完成后有巡逻点则重新Patrol，否则Idle。原来正在战斗且已在出生位置附近的敌人可直接Idle。返回和巡逻不需要读取玩家位置，但暂停、受击、死亡和动画锁仍然禁止移动。

EnemyController没有实现返回回血、无敌返回或自行复活。存档模块已通过休息与玩家死亡后的场景重载刷新敌人，调用与验证范围见[SAVE-6b学习](../../存档系统/学习/存档系统_SAVE-6b_分节学习.md)，不是敌人控制器自行重生。被当前玩家实际打伤后的发现已经在A6-4接入，不是仅触发受击动画就发现。

## 代码看完后：Unity中怎样验证

不需要新增组件或重新Bake。等编译结束，确认Console没有新错误。EnemyController新增Activity Radius=20和Return Arrival Distance=0.5，先保持默认值。出生位置是本次进入Play时Awake记录的位置，不是你后来拖动敌人的位置。

1. 丢失后返回：先让敌人在空地发现玩家，引敌人离出生位置几米，再让玩家与敌人相距超过12米。Current State应进入Return，敌人走回出生位置约0.5米内后，有巡逻点则从0号点重新Patrol，否则Idle；不要让玩家一直处于返回方向的8米视野内，否则敌人可能正确地重新追击。
2. 活动范围：让玩家始终靠近敌人，引敌人离出生位置超过20米。敌人应停止追击并返回；玩家仍在出生位置20米外时，敌人不应反复追出去。地图需要有足够连续的导航地面。
3. 返回中重新战斗：敌人返回时，让玩家从模型前方、活动范围内接近到8米内，且没有墙壁遮挡。敌人应重新Chase；进入2米攻击距离后应攻击。再从背后或墙后接近一次，不能只凭距离重新发现。
4. 返回绕墙与中断：在已有烘焙路线允许的情况下，让返回路线经过测试墙，确认敌人绕墙。返回中打中敌人或打开背包，敌人应停下；受击结束或关闭背包后继续判断行动。死亡后不能继续返回，不应自动回血。

在Play模式临时停用、再启用EnemyController，敌人应仍返回本次Awake记住的出生位置，不把途中位置当成新家。退出Play会恢复临时设置，不保存测试中的位置改动。实际导航、动画和伤害仍由你在Unity中验证。

练习：只在Play模式把Activity Radius改为8，先预测敌人在何处返回、玩家站在8米范围外能否让返回中的敌人重新追击，再运行观察。退出Play，保留默认20米。
