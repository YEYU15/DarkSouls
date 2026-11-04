# 敌人AI A5-1：沿导航路径绕过固定墙

本批功能代码只改EnemyController，不改玩家控制器、共用移动或攻击动画。独立编译和少量路径读取检查通过。此前自动配置和烘焙曾通过Unity真实路径查询；用户随后要求撤销场景配置、自己尝试，当时已移除新增导航物体、测试墙及烘焙资产，Humanoid半径恢复0.5米。功能代码一直保留，后续手动配置进度见下段。

敌人AI第一版已暂告一段落，当前运行结果与未验证范围见[A7第四节](../开发/敌人AI_A7_收尾与验收.md#4-a7-2实际结果与当前交付状态)。本文保留导航基础及首次配置教程，不需要重复创建测试墙或重新做全部验证。

阅读说明：导航查询仍没有额外的高度差和导航点距离容差限制。A6-2让三个导航方法接收destination参数：追击传玩家位置，返回传出生位置；原搜索和拐点规则不变。A5-2身体物理遮挡及A6-2返回分别按对应文档学习。

注意：敌人追击和新攻击都需要附近存在导航地面。没有导航地面时，敌人可能进入Chase但站着不动，不要通过添加NavMeshAgent或修改刚体来解决。

## 先看本批方法怎样连接

```text
已有EnemyController.Update
    → 已有TryStartAttack
        → 新增HasDirectNavigationPath：隔着已烘焙的墙，不提交新攻击
    → 没有发动攻击：已有UpdateChaseMovement
        → 新增HasDirectNavigationPath：隔墙时不按近距离停住
        → 需要追击：新增TryGetNavigationDirection
            → 到刷新时间：新增RefreshNavigationPath
            → 读取当前拐点，输出单位水平方向
        → 已有EnemyInput.SetMoveDirection

已有OnEnable / TryStartAttack成功 / InterruptActions
已有UpdateChaseMovement中的待机或近处停止分支
    → 新增ClearNavigationPath

原来的ActorController.FixedUpdate
    → 仍然负责把速度和位移交给Rigidbody
```

上面的箭头都是普通方法调用。Update、OnEnable和FixedUpdate由Unity在对应时机调用；没有新增事件登记，也不是NavMesh自己移动敌人。

你只需要学习下面四个新增方法，以及旧方法接入它们的几行代码，不需要重读整个角色控制器。

## 第一节：为什么隔墙不能按距离停住或出招

调用关系：TryStartAttack / UpdateChaseMovement → HasDirectNavigationPath。

源码：[HasDirectNavigationPath](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:575)，接入位置：[TryStartAttack](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:283)、[UpdateChaseMovement](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:399)。

原来只看两人水平距离。敌人与玩家隔着薄墙也可能只有1米，于是敌人会停在墙的另一边，甚至开始挥刀。

HasDirectNavigationPath先用SamplePosition在双方根物体附近1米内寻找导航点，再用NavMesh.Raycast检查两个导航点之间能否直接通行。Raycast返回true表示被导航边界阻挡，所以这里取反：没有阻挡才返回true。

- TryStartAttack：距离合适还不够，导航直线也必须畅通，然后才调用原来的TryLightAttack。
- UpdateChaseMovement：导航直线被挡住时，清除近距离停止标记，继续找绕路方向。直线畅通时，仍使用原来的2米停止、超过2.5米恢复。

这个检查不是Physics.Raycast，也不是视野判断。A6-1已经增加首次发现的视野角和真实墙壁检查；尚未发现时墙会阻止发现，已经开始追击后墙不会让敌人丢失玩家。导航检查也不能保证攻击开始后武器不会穿过其他物体；A5-2已另加身体之间的物理遮挡检查，但不模拟完整刀刃轨迹。

## 第二节：敌人怎样沿路径拐点走

调用关系：UpdateChaseMovement → TryGetNavigationDirection → 到刷新时间才调用RefreshNavigationPath → EnemyInput.SetMoveDirection。

源码：[TryGetNavigationDirection](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:543)、[RefreshNavigationPath](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:521)，输出入口：[EnemyInput.SetMoveDirection](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Input/EnemyInput.cs:20)。

先读TryGetNavigationDirection的第一行：游戏时间到达nextPathRefreshTime，才重新计算路径，默认间隔0.5秒。玩家移动后，敌人的路径会在下次刷新时更新，不是每个画面帧都重新寻路。

RefreshNavigationPath做三件事：

1. 记住下次刷新时间，清除上一条路径。
2. 在双方脚下附近寻找导航点，调用CalculatePath计算路径。
3. 只有路径状态为PathComplete，才保存corners数组，从下标1开始走。下标0是本次路径的出发点，不是需要绕过去的第一个目标。

CalculatePath返回true不一定表示完整路径，也可能只有部分路径，因此需要额外检查PathComplete。没有附近导航点或没有完整路径时，不输出移动方向；敌人等待下一次刷新，不退回直线撞墙，也不每帧打印警告。

回到TryGetNavigationDirection：敌人与当前拐点的水平距离超过0.15米，就返回朝向它的单位方向；已经足够近，就把下标加1，查看下一个拐点。所有拐点都走完则返回false。

方向随后交给已有EnemyInput。Update只计算方向、动画和速度，真正刚体移动仍在[ActorController.FixedUpdate](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/ActorController.cs:116)，没有增加第二套移动代码。

## 第三节：为什么需要清除旧路径

调用关系：OnEnable、TryStartAttack成功、InterruptActions、UpdateChaseMovement停止追击 → ClearNavigationPath。

源码：[ClearNavigationPath](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:513)，中断接入：[InterruptActions](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:350)。

ClearNavigationPath只做三件事：清空拐点、把下标归零、把下次刷新时间设为当前游戏时间。

例如敌人绕墙途中受到攻击：原来的InterruptActions已经负责清移动、取消攻击和关闭伤害，现在再清旧路径。等敌人恢复追击，TryGetNavigationDirection立即计算当前位置到玩家的新路径，不继续追着受击前的旧拐点走。

普通攻击开始、离开追击、在玩家附近停住和重新启用也一样。清路径不移动物体，不修改NavMesh地面，也不改变原来的1.5秒等待规则。

## 代码看完后：在Unity中配置导航地面

本项目已安装AI Navigation 2.0.12，不需要再安装寻路插件。以下为手动配置步骤，自动配置已按用户要求撤销。

下面保留完整操作和解释，供学习对照。用户已完成手动配置并反馈绕墙测试正常，不要重复添加导航组件或测试墙。NavigationGeometry不在原点，但采用All Game Objects收集，不需要为了位置归零而重新配置。A5-2只修改代码，没有要求重新烘焙现有地图。

目标配置：NavigationGeometry上添加NavMeshSurface，只收集Ground层的地面和固定障碍；原Plane、Cube及角色位置和层级保持不变。测试墙可以先不放，先确认空地移动，再测试绕墙。

### 先认识几个名字

- NavMesh：导航网格。可以先把它理解成一张“角色可以走在哪里”的地图。地图记录可通行地面及连接关系，不负责播放动画，也不会自己移动敌人。
- NavMeshSurface：负责收集场景中的地面、墙等物体，生成并加载导航地图的组件。本批把它放在单独的空物体上，不放在敌人身上。
- Bake：烘焙。Unity根据场景形状和角色尺寸，提前算出导航地图。这里不是烘焙灯光，也不是生成一张背景图片。
- Agent Type：导航使用的角色尺寸和通行能力配置，例如半径、高度、能跨过多高的台阶。Humanoid是本项目已有的类型名称，不表示Unity会自动识别角色骨骼。
- NavMeshAgent：Unity提供的自动沿路径移动等功能的组件。本项目只使用NavMesh查询路径，实际移动已经由Rigidbody负责，因此本批不添加它。

本批各部分的关系是：

```text
地面和墙的碰撞体 + Humanoid的尺寸配置
    → 点击Bake，生成导航地图
    → EnemyController查询到玩家的路径，取得拐点
    → EnemyInput记录朝向下一个拐点的移动方向
    → 已有角色控制器通过Rigidbody移动敌人
```

下面先完成第1～7步，确认敌人在空地上能移动；之后再做第8步，添加测试墙。不需要一开始同时排查所有设置。

### 第1步：退出Play，保存当前场景

操作：退出Unity的Play模式，按Ctrl+S保存场景。

意义：这次要保留的是场景配置。Play模式下对场景物体的普通修改通常会在退出Play后恢复，容易出现“刚才明明设置过，退出后又没了”。先保存，也方便区分原来的场景与接下来添加的导航配置。

### 第2步：创建存放导航组件的空物体

操作：在Hierarchy空白处右键，选择Create Empty，命名为NavigationGeometry。在Inspector中把Transform的Position、Rotation都设为0，Scale设为1，然后通过Add Component搜索并添加NavMeshSurface。

意义：NavigationGeometry只是存放导航组件的物体，不是新地面，也不是敌人的控制器。使用单独的空物体，方便以后找到导航设置，不用在角色或地面组件里翻找。

位置归零、旋转归零、缩放为1，是为了让这个物体本身不额外引入位置、旋转和缩放变换，方便观察。原来的Plane、Cube和角色都不需要移动到它下面；下一步会设置为收集整个场景。

### 第3步：确认地面和固定墙的Layer及碰撞体

操作：选择已有Plane及作为固定障碍的Cube，查看Inspector顶部的Layer是否为Ground，并确认它们有碰撞体。Plane通常使用MeshCollider，Cube通常使用BoxCollider；已有组件就保留，不要重复添加。

意义：本批按碰撞体生成导航地图，因此“看得见模型”还不够，Unity还需要读取它的碰撞形状。这样生成的路线更接近角色实际能走的地方，而不是只参考模型外观。

Ground是本项目的物体Layer，用来筛选哪些物体参与烘焙。它不是后面Default Area里的Walkable，也不是界面的Sorting Layer。

本场景已有地面和固定墙在Ground层。2026-10-12补充：箱体和拉杆底座固定占地，因此TreasureBoxHandle与LeverHandle改为Obstacle层，不改成Ground；各自的NavMeshModifier将实体标为Not Walkable，Apply To Children关闭。交互触发器、视觉模型和会动的动画部件保持原层。PlayerHandle、EnemyHandle、武器和拾取物仍不参与烘焙。这里只烘焙固定占地，不处理整个箱子被推走等动态障碍。

### 第4步：设置NavMeshSurface收集什么、怎样生成地图

操作：选中NavigationGeometry，在NavMeshSurface中填写下面的设置。

| 配置 | 本批设置 | 这个设置的意义 |
| --- | --- | --- |
| Agent Type | Humanoid | 使用项目已有的角色尺寸配置。地图要考虑角色有多宽、多高，不是只判断一个点能否通过。 |
| Collect Objects | All Game Objects | 从整个场景查找参与烘焙的物体，不要求地面和墙是NavigationGeometry的子物体。代码中的枚举名为All。 |
| Include Layers | Ground和Obstacle | Ground收集地面和固定墙，Obstacle收集箱体和拉杆底座；不把角色、武器、拾取物和交互触发器一起烘焙。 |
| Use Geometry | Physics Colliders | 读取碰撞体形状。角色实际被碰撞体挡住，所以导航也以碰撞体为依据。 |
| Default Area | Walkable | 为生成的可走区域指定默认区域类型。本批不区分泥地、危险地面等不同区域。 |
| Generate Links | 关闭 | 不自动生成连接断开地面的通道。本批只处理连续地面上的绕路，还没有实现沿连接跳跃或跨越缺口的动作。 |

Include Layers是多选项。检查最终只勾选Ground和Obstacle，不要保留Everything，也不要误选成Nothing。

箱体和拉杆底座还要通过NavMeshModifier开启Override Area并选择Not Walkable。当前Humanoid的Step Height为0.75米，而箱体和拉杆的实体碰撞体更低；只把实体纳入收集，烘焙仍可能把顶面当成可以跨上的台阶。Not Walkable明确禁止从这些实体上面走过去，不需要为了它们修改全局台阶高度。Ignore From Build保持关闭，否则实体会被排除，导航又会忽略障碍。

Default Area设成Walkable，不是说“墙也允许走”。烘焙还会根据坡度、台阶高度和角色尺寸判断哪里能通行：竖直墙面不能当平地走。不过，足够大的平坦墙顶可能也生成导航区域；它是否能从地面到达，还要看两者有没有可通行的连接。

### 第5步：设置Humanoid的半径和高度

操作：打开Agent Type下拉中的Open Agent Settings，选择Humanoid，将Radius设为0.7、Height设为2，其余设置先保持原样。自动配置撤销后，Radius恢复的是原来的0.5，需要你在这里手动修改。

Radius表示生成路线时，为角色中心到墙边预留的距离。可以想象一个有宽度的圆柱沿地面移动：圆柱中心不能紧贴墙，否则身体会撞进去。因此烘焙后的可走区域通常会与墙边保持一段距离。

本场景敌人的CapsuleCollider半径是0.5米，导航Radius建议先用0.7米，多留约0.2米空间。敌人目前通过刚体朝路径拐点移动，并不是精确贴着路径线行走，额外空间有助于减少转弯时身体擦墙或卡住。

Height表示这类角色需要的通行高度，例如低矮通道能不能容纳它。本场景敌人的胶囊高2米，所以这里也先用2米。

这里修改的是导航配置，不会把敌人的CapsuleCollider变大，不需要跟着改胶囊。Radius也不是越大越好：半径过大会让窄通道无法生成可走路线，测试墙两端应留出充足空间。

Humanoid是共享配置。修改后，使用这一类型的导航地图在重新烘焙时都会采用新尺寸，不是只改变某一个敌人。本批继续使用现有类型，不额外创建新的Agent Type。

### 第6步：点击Bake，生成导航地图

操作：回到NavigationGeometry的NavMeshSurface，点击Bake。此时先不添加新的测试墙，使用已有地面和固定障碍生成地图。

意义：前面的步骤只是告诉Unity“用哪些物体、按照多大的角色来计算”；Bake才真正把这些设置转换成可供CalculatePath查询的导航数据。只添加组件、不烘焙，敌人没有地图可以查询。

观察Scene视图中的导航网格显示，通常是覆盖在地面上的蓝色区域。角色脚下应有可走区域，障碍周围应留出距离，敌人与玩家所在的地面之间应有连续路线。如果看不到显示，选中NavMeshSurface，检查Scene视图的导航显示开关；没有显示不一定等于没有生成数据。

注意：蓝色区域表示“角色中心可走的范围”，不要求它完全覆盖到地面边缘或墙根。边缘留白通常是角色半径所需的空间，不要为了填满地面就把Radius改成0。

### 第7步：保存，并保留原来的移动组件

操作：烘焙完成后按Ctrl+S保存场景。Bake生成的NavMeshData是导航资产，NavMeshSurface会引用它，不需要你手动创建一个空资产代替烘焙。

保存场景和Bake不是同一件事：Bake负责生成导航地图，保存场景负责保留导航组件的设置及资产引用。以后移动或缩放固定墙、修改地面或导航Radius，都要重新Bake；只保存场景不会重新计算路线。

确认EnemyController.player仍指向PlayerHandle。这个引用告诉敌人“路径终点要找谁”，NavMeshSurface本身并不知道谁是玩家。

保持敌人已有的EnemyController、EnemyInput、Rigidbody和CapsuleCollider配置，不添加NavMeshAgent，也不把Rigidbody改成Is Kinematic。导航在本项目只提供路线，原来的刚体仍负责实际移动；不需要再加入另一个组件来移动同一个敌人。

做到这里，可以先进入Play，验证下面第1项。空地追击正常后，退出Play，再添加测试墙。

### 第8步：添加测试墙，再次Bake

操作：退出Play，新建Cube，命名为NavigationWall_Test，Layer设为Ground。参考设置如下：

| Transform字段 | 参考值 | 意义 |
| --- | --- | --- |
| Position | X=-6.325，Y=1.5，Z=9.28 | 这是此前测试时放在玩家与敌人之间的位置。Y=1.5配合3米高度，让墙底位于Y=0的地面。 |
| Rotation | X=0，Y约-37.4，Z=0 | 按此前两人的站位，让墙横在接近路线中间。不是NavMesh要求的固定角度。 |
| Scale | X=0.5，Y=3，Z=4 | 默认Cube边长为1，因此得到约0.5米厚、3米高、4米长的墙。墙足够高，敌人不能把它当普通台阶直接跨过去。 |

Cube保留BoxCollider，可以放到NavigationGeometry下面，方便整理Hierarchy。但Collect Objects选的是All Game Objects，所以是否作为子物体不影响本次收集；Layer为Ground才是筛选条件。

这些位置和角度只是参考。如果你已经移动了玩家或敌人，就把墙放到两者之间，墙两端留出绕行空间，不需要强行照抄坐标。

添加墙后，再选中NavMeshSurface点击Bake，并保存场景。意义是把“这里现在有一堵墙”写进导航地图。没有重新Bake时，旧地图仍可能认为这里是空地，敌人会沿旧路线走向墙；反过来，删除墙后不重新Bake，地图也可能仍保留原来的障碍。

本批不在运行时自动更新导航地图，也没有配置动态障碍避让。因此先用固定墙学习，不用会移动的箱子测试这一步。

### 固定箱体与拉杆补充配置（2026-10-12）

代码没有增加新的调用方法：EnemyController仍查询同一份NavMesh，追击与返回共用路径。CanSeePlayer和BattleManager.HasClearAttackPath的Physics.Linecast改为检查Ground与Obstacle；OnGroundSensor仍只检查Ground，不把Obstacle当成脚下地面。

以下是2026-10-12修改磁盘上的SampleScene时的交付记录，当时尚未重新Bake，不代表当前仍未烘焙：

- TreasureBoxHandle、LeverHandle：Layer为Obstacle（第12层），原BoxCollider和运动学Rigidbody保留。
- 两个NavMeshModifier：Override Area开启、Area为Not Walkable、Ignore From Build关闭、Apply To Children关闭；作用于所有导航角色类型。
- NavigationGeometry上的NavMeshSurface：Include Layers为Ground和Obstacle，Use Geometry仍为Physics Colliders。
- Physics碰撞矩阵：Obstacle沿用原Default层规则；不是让新层与所有触发器额外发生碰撞。

在Unity退出Play后，确认加载了磁盘上的新场景配置；如果Unity提示重新加载，先确认没有尚未保存的个人场景修改，不要用旧场景直接覆盖新配置。选中NavigationGeometry，在NavMeshSurface上点击Bake，再保存场景。观察箱体和拉杆底座占地处不再是可走区域，周围仍有连续绕行路线。

运行时只需先检查三项：玩家引敌人从箱体和拉杆两侧绕行；敌人返回时也能绕开；玩家开箱和拉杆交互仍能正常触发。Obstacle参与物理遮挡并不代表矮箱子一定挡住视线或攻击：目前检测线在双方脚下上方1米，低于这条线的障碍不会被命中。没有改为完整刀刃检测，也没有增加动态避障。

## Unity中怎样验证

每项测试的目的不同，按顺序做，出问题时更容易知道应该检查哪一部分。

A6-1接入后，首次发现还要求模型前方120度且没有真实墙壁遮挡。下面的绕墙测试要先让敌人在空地发现玩家，再让玩家绕到墙后；如果玩家一开始就在墙后，敌人不因本次视野检查进入Chase是正确结果，不是寻路失败。有巡逻点时敌人仍可能按原Patrol移动，不要求固定为Idle。

1. 空地追击：先不放测试墙，配置地面并Bake后进入Play，敌人应正常靠近玩家，进入合适距离后攻击。这一步确认导航数据、玩家引用及原来的刚体移动能一起工作，暂时不检查绕墙。
2. 绕过固定墙：退出Play，添加测试墙并重新Bake，再运行，敌人应绕过墙壁后接近玩家。这一步确认代码使用的是路径拐点，而不是仍然直接朝玩家撞墙。仅隐藏墙而不重新烘焙，导航仍会把原位置当作障碍。
3. 隔墙不能按近距离停住或出招：玩家贴墙站在另一侧，两人直线距离即使小于2米，敌人也应继续绕路。这一步检查HasDirectNavigationPath，避免敌人把“距离近”误判为“可以直接接近并攻击”。
4. 原有中断规则：打开背包，敌人应停止行动，关闭后继续。绕路途中打中敌人，敌人应沿用原受击规则，恢复后重新追击；死亡后不再移动。这一步确认加入导航后，没有破坏暂停、受击和死亡逻辑。
5. 可选的地图缺失测试：临时停用NavMeshSurface并启动游戏，敌人应不再追击或发动新攻击，不持续报错。停用组件会移除它加载的导航数据，这一步确认“没有地图”时敌人停止，而不是退回直线撞墙。测试后恢复组件，再重新运行。部分路径和导航地面缺失的代码分支已经做离线检查；当前不处理复杂高台和多层地图。

如果敌人不动，先观察Current State：Idle时检查发现距离、模型前方视野和墙壁；已经Chase时检查双方脚下是否都有连续导航地面，再看Console编译错误和Ground动画状态。不要先改距离、攻击逻辑或添加第二个移动组件。

此前自动配置的真实API查询曾找到双方导航点、墙体直线阻挡及完整绕行路径；这份旧证据只对应后来撤销的配置。随后用户已手动配置并反馈A5-1测试正常，当前A7也确认了巡逻与空地追击，但本轮未逐项验证最新箱体和拉杆绕行。如果转角卡墙，不要直接把拐点到达距离调得很大，那会更容易切过墙角。

本次临时编辑器配置脚本已经移除，不参与游戏运行。配置前的场景和导航设置副本保留在.workbuddy/navigation-scene-before.unity及.workbuddy/navigation-settings-before.asset，方便需要时对照，不要直接覆盖当前场景。

## 联网调研：成熟敌人AI怎样分工

调研日期：2026-10-11。下面是官方文档和开发团队公开资料，不是对某款魂类游戏未公开源码的猜测。

| 要解决的问题 | 资料中的做法 | 当前项目怎么对应 |
| --- | --- | --- |
| 玩家在哪里，敌人是否感知到了 | Unreal将视觉、听觉、受伤刺激交给独立感知系统 | A6-1在距离上增加视野与遮挡，A6-4从实际扣血入口通知受伤发现；不加入听觉或搜索最后位置 |
| 敌人现在应该做什么 | Unreal行为树根据条件执行行为，Blackboard保存决策使用的信息 | 当前Idle、Chase、Attack、Recover、Return、Patrol六状态表达第一版行为，暂时保留EnemyController状态机 |
| 敌人怎样绕过环境 | Unity NavMesh提供可走区域和路径查询 | 本批读取路径拐点，刚体负责实际运动 |
| 更复杂的行为与多敌人配合 | Guerrilla公开介绍《地平线：零之曙光》结合HTN任务规划、Utility行为评分，以及群体协调系统 | 说明成熟作品可能组合不同方法，不代表本项目需要立即加入这些系统 |

来源：[Unreal AI Perception](https://dev.epicgames.com/documentation/en-us/unreal-engine/ai-perception-in-unreal-engine)、[Unreal Behavior Tree Overview](https://dev.epicgames.com/documentation/en-us/unreal-engine/behavior-tree-in-unreal-engine---overview)、[Guerrilla：The AI of Horizon Zero Dawn（2017）](https://www.guerrilla-games.com/read/the-ai-of-horizon-zero-dawn)。Guerrilla条目依据公开摘要，不宣称已经核对其完整演讲实现。

我的判断：先让当前敌人可靠绕墙，再按项目需要加入视野、丢失目标后的行为和不同战斗选择。行为树是组织决策的一种工具，单纯改成行为树并不会自动增加这些玩法。本批没有因此扩大到群体战术或更换AI框架。

导航API参考：[CalculatePath：true可能是完整或部分路径](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/AI.NavMesh.CalculatePath.html)、[SamplePosition：寻找附近导航点，不检查遮挡](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/AI.NavMesh.SamplePosition.html)、[NavMesh.Raycast：检查导航直线阻挡](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/AI.NavMesh.Raycast.html)、[NavMeshSurface配置与烘焙](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/NavMeshSurface.html)。
