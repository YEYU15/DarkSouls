# 敌人AI A6-1：首次发现的视野与遮挡

本文保留A6-1的学习流程。当前A6-2已增加活动范围、返回与重新发现，见[A6-2分节学习](敌人AI_A6-2_分节学习.md)；下面涉及丢失后的行为按新规则说明。A6-1只修改EnemyController的发现条件：待机时，玩家在8米内、模型前方120度范围内，而且身体之间没有墙，敌人才开始追击。已经发现后，不再要求玩家一直处于视野内；超过12米仍会丢失目标，A6-2现在会沿导航返回出生位置。死亡、目标失效和中断仍执行原有流程。

没有增加AI状态、感知组件或其他脚本，不修改场景、导航资产、玩家操作和伤害规则。返回出生点、巡逻、搜索最后位置以及被攻击后主动发现玩家都不在本批范围。

## 先看本批方法怎样连接

```text
Unity调用已有EnemyController.Update
    → 原有行动条件允许时，调用已有UpdateState
        → Idle：先检查玩家是否在detectionDistance内
            → 新增CanSeePlayer()
                → Vector3.Angle：玩家是否在模型前方视野内
                → Physics.Linecast：双方身体之间有没有Ground或Obstacle层的实体遮挡
            → 返回true：把currentState改为Chase
        → Chase：不调用CanSeePlayer，A6-2同时检查丢失距离和离出生位置的距离
    → 原TryStartAttack / UpdateChaseMovement继续决定攻击或移动
```

Update由Unity每个画面帧调用；后面的箭头都是普通方法调用，没有登记监听或新增事件。CanSeePlayer不接收参数，直接读取当前EnemyController的player和PlayerModel。

## 第一节：UpdateState什么时候检查视野

调用关系：Update → UpdateState → Idle分支调用CanSeePlayer；A6-2新增的Return分支也复用这一检查。

源码：[UpdateState](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:185)，新增字段：[viewAngle](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:31)。

下面是A6-1首次接入时的核心条件；当前A6-2还在前面增加双方处于活动范围内的判断：

```csharp
if (distance <= detectionDistance && CanSeePlayer()) currentState = EnemyState.Chase;
```

`&&`会从左往右判断：玩家不在发现距离内，就不调用CanSeePlayer，也不进行这次视线检测。距离仍使用双方根物体的三维直线距离，默认包含8米；没有重新加入之前删除的高度差限制。

Chase分支不增加视野检查。玩家绕到敌人背后或躲到墙后，敌人仍继续追击；玩家超过12米或敌人离出生位置超过20米时，按A6-2开始返回；到达出生位置附近后才回到Idle。再次靠近时，敌人需要重新通过发现距离、角度和遮挡检查。

攻击和等待不改：敌人已经提交的攻击按原规则完成或被中断；Recover结束后回到Chase，再按丢失距离判断，不重新要求玩家出现在正前方。

## 第二节：CanSeePlayer怎样判断前方120度

调用关系：UpdateState → CanSeePlayer → Vector3.Angle。

源码：[CanSeePlayer](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:213)。

方法先计算从敌人根物体指向玩家的方向，把direction.y设为0，只比较左右方向。玩家普通跳跃不会因此改变水平视野角；原来的发现距离和真实墙壁检测仍各自生效。

然后比较模型正前方与这个方向的夹角。viewAngle是视野总角度，默认120度，所以左右各允许60度；夹角大于60度就返回false，等于60度仍允许继续检查墙壁。

这里使用PlayerModel.transform.forward，不使用敌人根物体的transform.forward。原因是现有走路转向主要转动视觉模型，根物体不一定同步转动；使用根物体可能出现敌人已经转身，视野却还朝着旧方向的问题。

Vector3.Angle直接返回角度，不需要额外创建视野碰撞体或自己编写点积换算。Range属性让Inspector中的viewAngle显示为0至360的滑动条，默认保持120即可。

## 第三节：CanSeePlayer怎样判断墙壁

调用关系：CanSeePlayer → 角度通过后，调用Physics.Linecast。

仍阅读第二节的方法下半段。检测线从敌人根物体上方1米连到玩家根物体上方1米，用身体高度检查遮挡，避免沿脚底把地面当成墙。

- LayerMask.GetMask("Ground", "Obstacle")：检查Ground与Obstacle层。当前角色、武器和交互触发器不参与检测；Obstacle为2026-10-12固定箱体与拉杆补充，不改变OnGroundSensor的地面检测。
- QueryTriggerInteraction.Ignore：忽略触发器，只让实际墙体等非触发碰撞体参与判断。
- Linecast检测到遮挡时返回true，方法取反后返回false，敌人继续待机；没有遮挡才返回true，让UpdateState进入Chase。

本方法不调用BattleManager.HasClearAttackPath。两者目前都使用身体之间的连线，但调用目的不同：这里决定是否首次发现玩家，BattleManager决定是否允许攻击和命中。发现检查不决定伤害，攻击检查也不决定能否发现玩家。

NavMesh.Raycast则检查导航地面是否能直线通行，不代表视觉；本批视线读取实时碰撞体，导航依旧读取已经烘焙的地图。

## 代码看完后：Unity中怎样验证

仅验证本节视野不需要重新Bake；当前箱体与拉杆的导航配置另需按[A5-1补充步骤](敌人AI_A5-1_分节学习.md#固定箱体与拉杆补充配置2026-10-12)重新Bake。等Unity编译完成，确认Console没有新错误；EnemyHandle的EnemyController中保持Detection Distance=8、View Angle=120、Disengage Distance=12。

测试首次发现时，敌人必须处于Idle。每项从重新进入Play开始，先摆好双方位置，避免敌人在摆放前已经发现玩家；也可以在Play模式临时停用EnemyController，让敌人处于出生位置附近，摆好玩家后重新启用；当前A6-2中远处重新启用会进入Return。敌人的前方以PlayerModel视觉模型朝向为准，不只看EnemyHandle根物体的蓝色轴。

1. 前方空地：玩家在敌人正前方约6米，敌人应进入Chase并靠近。
2. 背后与侧面：玩家在敌人背后约6米，或正侧方约6米，敌人应保持Idle。玩家走入前方左右各60度以内且没有墙时，敌人才开始追击。
3. 首次发现的墙壁遮挡：玩家在前方约6米，但双方之间有Ground或Obstacle层、非触发碰撞体的墙，并且墙实际穿过身体检测线，敌人应保持Idle。玩家绕到没有墙遮挡且仍在视野内的位置后，敌人才追击。只有模型、没有碰撞体或不在这两个层，不会挡住这次检查。
4. 已发现后绕墙：先在空地让敌人发现玩家，再让玩家跑到已有测试墙后面。敌人仍保持Chase并沿原导航路线绕墙，不因看不见就停止。A5-1绕墙测试现在也要先让敌人发现玩家。
5. 丢失与重新发现：让玩家离开敌人超过12米，当前A6-2会让敌人返回；在出生位置附近完成返回后应进入Idle。再从背后接近到6米，敌人不能立即追击；在活动范围内重新进入模型前方视野且没有墙时，才再次发现。返回途中也允许按相同发现条件恢复追击。

保留一次原有近距离攻击和打开背包暂停测试即可，不必重复全部旧章节。测试中临时修改的对象或参数只在Play模式操作，不保存场景。本批没有替你运行Unity，真实碰撞遮挡和动画表现仍由你确认。

边界：当前只用一条身体连线、检查Ground和Obstacle层，不模拟眼睛或完整可见身体，也不加入听觉、受伤发现和搜索最后位置。固定箱体与拉杆底座已配置Obstacle，但低于上方1米检测线时不遮挡视野；Default层实体不参与检查。不要为了视野随意把动态物体改成参与静态烘焙的Ground层。

练习：只在Play模式把View Angle从120改成60，预测玩家站在模型前方偏45度的位置能否被首次发现。让敌人先处于Idle再试；如果已经在Chase，缩小视野角不会让敌人丢失玩家。测试后退出Play，保留默认120度。
