# 敌人AI A6-3：固定巡逻点与到点停留

本批只修改生产脚本EnemyController，新增Patrol状态、两个方法和巡逻所需字段。敌人按固定点循环行走，到点停留；发现玩家或实际被当前玩家打伤后，进入已有战斗流程。丢失玩家先返回出生位置，再从第0个巡逻点重新开始。

没有配置巡逻点的敌人仍待机。功能代码没有新增移动组件、随机漫游或巡逻管理器；后续按用户要求配置了测试场景中的三个空巡逻点，记录见配置章节。第一版已暂告一段落，当前实际结果见[A7第四节](../开发/敌人AI_A7_收尾与验收.md#4-a7-2实际结果与当前交付状态)，不需要重复阅读本篇。

用户已反馈A6-4受伤发现正常；2026-10-13另已实际确认完整巡逻循环及到点停留期间的背包暂停，其余巡逻衔接没有在本轮逐项验证。

## 先看本批方法怎样连接

```text
已有OnEnable：敌人在出生位置附近
    → 新增BeginPatrol
        → 重置巡逻下标和停留时间
        → 配置了巡逻点：Patrol；没有配置：Idle

已有UpdateReturnMovement：敌人已经完成返回
    → 新增BeginPatrol
        → 同样从第0个巡逻点重新开始

已有Update：原行动条件和攻击等待允许继续
    → 原ReactToDamage、UpdateState先判断能否发现玩家
    → 判断后仍是Patrol
        → 新增UpdatePatrolMovement
            → 正在停留：到时间才切换下一个点
            → 已到点：停止移动，记录停留结束时间
            → 尚未到点：调用原TryGetNavigationDirection(巡逻点位置)
                → 原EnemyInput.SetMoveDirection保存方向
```

OnEnable和Update是Unity生命周期回调。BeginPatrol和UpdatePatrolMovement都是普通方法调用，没有订阅或发送新的事件。导航只提供方向，实际刚体移动仍由已有ActorController.FixedUpdate执行。

## 第一节：什么时候开始巡逻

新增方法：[BeginPatrol](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:454)。接入位置：[OnEnable](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:134)、[UpdateReturnMovement](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:436)。

BeginPatrol把patrolPointIndex设为0、patrolWaitEndTime设为-1，再按patrolPoints.Length选择Patrol或Idle，并清掉旧导航路径。

- patrolPoints：Inspector里配置的Transform数组，数组顺序就是巡逻顺序。
- patrolPointIndex：敌人当前走向或正在停留的点的下标，不是导航拐点下标。
- patrolWaitEndTime：当前点的停留结束时间；-1表示还没有开始停留。

敌人在出生位置附近启用时直接开始；远处启用时仍先Return。战斗后也是先走完原返回流程，再从第0个点重新开始，不接着走战斗前的旧巡逻点。

## 第二节：怎样走到一个巡逻点

调用关系：已有Update → UpdatePatrolMovement → 原TryGetNavigationDirection → 原EnemyInput.SetMoveDirection。

新增方法：[UpdatePatrolMovement](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:464)。已有Update只增加Patrol对应的方法调用，不修改角色移动算法。

方法先检查敌人是否已经超出activityRadius；超出时先返回。随后取出当前巡逻点，空引用或离出生位置超过20米的点直接跳过，每个画面帧最多跳过一个，不在一帧里反复循环找点。全部点都无效时敌人留在Patrol但不移动，需要修正配置。

敌人还没到点时，只把原寻路方法的destination改为point.position。没有附近导航点或完整路径时不发方向，下一次寻路时间到达再尝试；不会跳到下一个不可达点，也不会沿直线撞墙。

到点需要同时满足：

1. 敌人与巡逻点的水平距离不超过patrolArrivalDistance，默认0.5米。
2. HasDirectNavigationPath返回true，表示导航直线没有被已烘焙障碍挡住。

第二个条件用来防止敌人在薄墙另一侧就认为已经到点，不是新的视野或物理射线检查。

## 第三节：怎样停留，再走向下一个点

调用关系仍是Update → UpdatePatrolMovement，不启动协程，也不添加停留状态。

到点时，方法记录patrolWaitEndTime = Time.time + patrolWaitDuration，并停止普通移动。默认patrolWaitDuration为2秒；后续每帧在结束时间之前不发移动方向。

到时间后，方法把下标改为(patrolPointIndex + 1) % patrolPoints.Length，清除停留记录和旧路径，再走向下一个点。例如三个点的下标循环为0 → 1 → 2 → 0。只有一个点时，敌人到达后留在该点，不会继续向前走。

Time.time受游戏暂停影响，所以打开背包暂停期间不消耗停留时间。受击或Timeline锁定仍禁止移动，但不单独冻结这个游戏时间计时；本批不增加第二套暂停计时机制。

## 第四节：巡逻怎样让位给战斗

接入位置：[UpdateState](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:236)、[UpdateInterruptions](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:363)、[CanEnemyMove](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:589)。

Update仍先执行ReactToDamage和UpdateState，再选择移动方法。因此敌人走路或到点停留时都能发现玩家：视野仍检查8米、模型前方120度、Ground/Obstacle身体连线和活动范围；实际受伤仍走A6-4，不要求先进入视野。发现后清旧路径，追击或出招，不再执行本帧的巡逻移动。

UpdateInterruptions不因为玩家死亡、停用或引用为空就取消Patrol；巡逻和Return都不依赖玩家目标。CanEnemyMove允许Patrol使用原物理移动，但仍要求可行动Ground、未死亡、未暂停、输入允许且没有动画锁。敌人自己死亡时仍立即停下并进入Idle。

## 代码看完后：Unity怎样配置

功能代码交付时没有自动修改场景。以下保留手动配置步骤，方便学习；2026-10-12已按用户要求在编辑器完成配置，不需要重复创建。

SampleScene的场景根目录已创建EnemyPatrolPoints_Test，其下PatrolPoint_0、PatrolPoint_1、PatrolPoint_2按顺序绑定到EnemyHandle的EnemyController。到点停留2秒，到达距离0.5米；实际位置以用户当前Inspector配置为准，不要求恢复首次创建的位置。

首次配置时，编辑器查询确认三个点及循环路线具有完整路径并保存场景，但这不等于实际巡逻通过。后续Play排查发现1号点贴着导航边缘：敌人已经走到约0.1米附近，NavMesh.Raycast仍在终点返回阻挡，UpdatePatrolMovement的到达条件没有通过。路径拐点已走完，敌人因此停在那里，不能开始停留或切换下一点。

用户把1号点往可行走区域内部调整后，2026-10-13已实际确认0 → 1 → 2 → 0并开始第二圈。按配置问题处理，没有修改巡逻代码或重新烘焙；移动空巡逻点也不需要重新Bake。布点时仍需避开导航边缘，不要只凭“CalculatePath返回PathComplete”判断到达检查一定能通过。

需要自己重新配置时，先退出Play，等待Unity编译结束，确认Console没有新错误，再按以下步骤操作。

1. 在Hierarchy场景根目录创建空物体EnemyPatrolPoints_Test，下面创建PatrolPoint_0、PatrolPoint_1、PatrolPoint_2三个空子物体。这个父物体不要放在EnemyHandle下面，否则敌人移动时巡逻点也会跟着移动。
2. 用移动工具把三个点摆在敌人附近已经烘焙的可行走地面内部，点之间先间隔约3–5米，不紧贴导航边缘。所有点到敌人初始出生位置都应小于20米；先在空地测试，不放进箱体、墙内或悬空区域。
3. 选择EnemyHandle，找到已有EnemyController的Patrol Points数组，Size设为3，把三个点按顺序拖入Element 0、1、2。
4. Patrol Wait Duration保持2，Patrol Arrival Distance保持0.5；原玩家引用和导航配置不变，不添加NavMeshAgent。
5. 保存场景。巡逻点只有Transform，不需要碰撞体、触发器、导航组件或Ground层；仅放置这些空物体不需要重新Bake。此前箱体与拉杆的Obstacle烘焙仍是独立事项，本批没有替你完成。

## Unity怎样验证

1. 循环与停留：让玩家一开始在敌人发现距离以外，进入Play。敌人应按0 → 1 → 2 → 0循环，到点约停留2秒；观察EnemyController的Current State为Patrol。
2. 随时发现：敌人正在行走和到点停留时，分别让玩家进入前方视野；敌人应停止巡逻并追击。再测试从背后实际打伤巡逻中的敌人，敌人应先受击，恢复后追击。
3. 战斗后返回：让玩家离开丢失距离，敌人应先Return；到达出生位置附近后进入Patrol，从第0个点重新开始，而不是直接走向战斗前的旧点。
4. 暂停与死亡：在巡逻行走和停留时分别打开背包，敌人不能继续移动或消耗停留时间；关闭背包后继续。敌人死亡后不再巡逻。
5. 原行为保留：退出Play，把Patrol Points的Size临时改为0，再进入Play，敌人应恢复原来的待机、发现和战斗流程。完成后退出Play并恢复三个点的配置。

首次代码交付时独立编译及小范围逻辑检查通过，不能代替Unity真实运行。2026-10-13已实际确认完整循环与巡逻到点停留期间的背包暂停；其他衔接未逐项验证，完整学习未逐项确认。第一版已暂告一段落，统一见[A7第四节](../开发/敌人AI_A7_收尾与验收.md#4-a7-2实际结果与当前交付状态)，不要求补做上方全部步骤。
