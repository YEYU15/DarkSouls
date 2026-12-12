# 敌人AI A3：单次攻击、固定方向与攻击后的等待

> 本文以A3的单次攻击为学习主线，源码链接已按当前方法位置更新。A4已将等待开始提取为BeginRecovery，并增加即时中断；A5增加导航和身体遮挡检查，A6增加返回与巡逻，当前整体验证集中见[A7收尾与验收](../开发/敌人AI_A7_收尾与验收.md)。用户已确认关闭敌人防御动画层后的挥刀表现，不等于完整命中和中断已经逐项验证。

本批实现A3-1和A3-2，可以分三节学习，不需要重新阅读整套角色系统。敌人在默认2米内使用右手第一段单手攻击；出招后保持方向，动画退出后额外等待1.5秒，再判断玩家的位置。

独立编译和少量离线状态检查通过；没有操作Unity，没有验证实际动画或伤害。场景、预制体、动画和武器数据库文件没有修改。

## 先看新增方法的调用关系

```text
Unity在所有Awake之后调用EnemyController.Start
    → 关闭Defense参数，把防御动画层权重设为0
    → WeaponManager.WeaponDisable（已有方法）
    → WeaponFactory.TryReadWeaponDefinition("Sword", ...)（已有方法）
    → WeaponFactory.InitializeWeapon（已有方法）
    → 给右手WeaponController写入WeaponData

Unity每帧调用EnemyController.Update
    → CanActOnGround
    → 不在Attack，且Recover已经到期时：UpdateState
    → TryStartAttack
        → ActorController.TryLightAttack("R")
            → CanAttackWithHand（已有方法）
            → 设置L1R0，触发Attack
        → 对齐根物体和模型，进入Attack
    → 没有发动攻击才UpdateChaseMovement（已有方法）
    → base.Update → 共用运动流程 → EnemyController.UpdateModelRotation

稍后，Animator退出攻击，现有FSMOnExit发送消息
    → EnemyController.OnAttackExit
        → base.OnAttackExit（已有关闭武器碰撞体的操作）
        → 进入Recover，记录等待结束时间
    → 后续Update等待到期，再重新判断攻击或追击
```

Start、Update由Unity调用；Update不会直接调用OnAttackExit。动画退出消息也不是登记一个C#事件监听，它是现有FSM脚本调用SendMessageUpwards，按方法名找到控制器。

Unity仍另行调用EnemyController.FixedUpdate；它不由Update直接调用，也不新增第二套物理移动。

## 第一节：已有的剑怎么获得伤害数据

入口：[EnemyController.Start](../../../../Assets/Scripts/Controller/EnemyController.cs:113)。先看这个方法即可，不需要重读武器工厂。

1. Unity已经完成各组件Awake，ActorManager和WeaponManager的引用、手部挂点都已建立，Start才使用它们。
2. Start先调用WeaponDisable，关闭左右手伤害碰撞体。这样敌人站着拿剑碰到玩家时不会造成伤害。
3. Start复用DataBase和WeaponFactory，读取Sword定义。数据库目前的武器ATK是114，没有额外写一个敌人攻击力常量。
4. Start从已有右手挂点找到剑的Collider，InitializeWeapon为其所在物体补WeaponData或复用已有组件，写入攻击力并关闭碰撞体。
5. Start把这份数据交给右手WeaponController，供共用攻击校验和原伤害流程读取。

Start在武器初始化之前，还会把Defense参数设为false、防御动画层权重设为0。共用Animator原来默认开启防御，防御层使用双臂遮罩，会覆盖攻击层的手臂动作；玩家会在自己的战斗方法里控制防御，但当前敌人没有主动防御功能，所以启动时关闭即可。这两行只影响敌人的Animator实例，不修改玩家防御或共用动画资源。

这里没有替换剑、重置模型姿态或创建敌人背包。GameManager仍只负责玩家初始装备，敌人不等待GameManager.Start，也不依赖两个Start谁先运行。

最终伤害仍按原WeaponController.GetAtk计算：武器ATK加角色StateManager.ATK，再经过原防御、弹反等判定。不是“114必定直接扣掉114点生命值”。

碰撞体或Sword配置缺失时会输出警告；没有有效WeaponData，TryLightAttack就不能成功。实际碰撞体只会在原WeaponEnable动画事件到来时打开。

## 第二节：2米内怎么只发动一次攻击

依次看[EnemyController.Update](../../../../Assets/Scripts/Controller/EnemyController.cs:155) → [CanActOnGround](../../../../Assets/Scripts/Controller/EnemyController.cs:596) → [TryStartAttack](../../../../Assets/Scripts/Controller/EnemyController.cs:283) → [ActorController.TryLightAttack](../../../../Assets/Scripts/Controller/ActorController.cs:293)。当前UpdateState负责发现、丢失与活动范围；目标失效由UpdateInterruptions处理，远处返回，返回完成后按配置巡逻或待机。

### 什么时候允许提出攻击

CanActOnGround要求敌人启用、未死亡、普通输入允许、游戏未暂停、没有移动锁或Animator的Lock，并处于正常Ground及允许的过渡。它供追击和新攻击共同使用，不在多个方法里复制同一组判断。

Update还会排除Attack，以及尚未到期的Recover。随后TryStartAttack检查：

- 当前行为是Chase，并且原canAttack开关允许攻击。
- 玩家与敌人的水平距离不超过attackDistance，默认2米。
- A5后还要求导航直线畅通，且双方身体之间没有Ground或Obstacle层物理遮挡。
- 共用TryLightAttack确认右手有可攻击的武器。

TryLightAttack只负责武器检查和提交Animator参数，不负责AI距离或恢复时间。玩家也调用这个方法，但玩家的出招条件依旧在[PlayerController.UpdateCombatActions](../../../../Assets/Scripts/Controller/PlayerController.cs:192)，原左右手优先级和ResetTrigger连段节奏没有变化。

### 为什么不会每帧重复攻击

TryLightAttack成功后，TryStartAttack立即把行为改为Attack。下一帧即使Animator还在过渡，Update也不会再提交一次攻击。敌人不持续设置RB，不需要等待Animator更新后才记住“已经出招”。

这里的Attack是AI行为，不是Animator动画名称；实际播放的仍是已有Attack1HandARight。没有后续Attack请求，就不主动接第二、第三段攻击。

### 固定方向在哪里做

TryStartAttack用玩家当前位置算出水平方向，同时设置根物体和PlayerModel的forward。两人位置重合时继续使用模型原朝向，避免把零向量当作方向。

根物体和模型都要调整，是因为BattleManager的攻击方向检查读根物体forward，而挥刀和原攻击推力使用模型forward。只转模型，可能出现视觉上挥中了，但伤害方向检查拒绝命中的情况。

随后[EnemyController.UpdateModelRotation](../../../../Assets/Scripts/Controller/EnemyController.cs:303)在Attack期间跳过共用转向。玩家绕到侧面或跑开，敌人不会追着玩家转，也不会取消当前挥刀。原攻击推力仍保留，“停止追击”不等于“攻击动画完全不能向前移动”。

## 第三节：动画结束以后，为什么再等待1.5秒

先看[EnemyController.OnAttackExit](../../../../Assets/Scripts/Controller/EnemyController.cs:313) → [BeginRecovery](../../../../Assets/Scripts/Controller/EnemyController.cs:322)，再回到[Update中的Recover分支](../../../../Assets/Scripts/Controller/EnemyController.cs:164)。

1. 现有Animator退出攻击时，FSMOnExit发送OnAttackExit消息。
2. 敌人先调用父类OnAttackExit，沿用原来的关闭武器碰撞体操作。
3. OnAttackExit调用BeginRecovery；只有当前行为是Attack才改为Recover，并记住`recoveryEndTime = Time.time + recoveryDuration`。
4. 后续Update发现时间还没到，保持原地，不提交攻击。重复收到退出通知时，行为已是Recover，不会重新延长等待。
5. 等待到期，并且敌人回到可行动的Ground后，Update恢复Chase，清旧停止标记，再判断目标、攻击距离或追击方向。

本批“动画结束”以原Animator退出攻击的通知为准，不是另加计时器等待FBX播放到100%；现有Animator过渡设置没有修改。动画里的前摇和后摇都属于Attack，Recover只是动画退出之后额外的等待。

Time.time受Time.timeScale影响。打开背包暂停世界时，时间不会继续增长；恢复游戏后，敌人继续等剩余时间，不是在背包打开期间偷偷等完。

如果玩家移到2.2米，等待结束时会清除上一次的近距离停止标记，敌人重新接近，不必一直等玩家超过2.5米。玩家仍在2米内且其他出招条件通过，则重新发动一次攻击；超过丢失距离则进入Return，返回后按巡逻配置行动。

攻击被受击等动画中断时，A4已通过InterruptActions调用BeginRecovery，从取消时开始等待；后来的退出通知不重新计时。等待可能与受击动画重叠，但CanActOnGround继续阻止敌人在受击、死亡或Timeline锁定期间行动。详细规则见[A4分节学习](敌人AI_A4_分节学习.md)，没有新增一套Hit/Dead状态。

## 读完三节后，再到Unity验证

不需要新增组件或手动给敌人加WeaponData。敌人仍使用EnemyController和EnemyInput，player仍绑定PlayerHandle，右手保留原来的剑。

1. 等Unity编译完成，确认Console没有新的错误。查看EnemyController，确认Attack Distance为2，Recovery Duration为1.5；当前停止/恢复距离保持2/2.5。敌人CameraController保持原来未锁定目标的配置，本批AI不使用玩家相机锁定来转向。
2. 在Play模式靠近敌人，观察Current State从Chase进入Attack；敌人应能看到完整的右手挥刀，不只是身体转动，并且不连出第二段。敌人Animator的Defense参数应为false、防御层权重应为0。开始攻击后立刻绕到侧面，敌人应沿出招方向挥完。
3. 查看右手剑的WeaponData，ATK应为114。观察其伤害Collider：待机时关闭，挥刀的原动画窗口内开启，攻击结束关闭。真正命中时检查玩家HP；没有挥中不应扣血。2米是发动距离，不保证武器一定够得到。
4. 观察Attack退出后进入Recover，约1.5秒后才再次行动。等待期间离开，敌人应在等待结束后根据新位置追击或返回，不沿旧位置继续出招。
5. 在Recover期间打开背包，等待几秒再关闭，敌人仍应等待暂停前剩余的时间。暂停期间不追击、不出招。
6. 简单确认玩家键盘、手柄的轻攻击与原连段仍正常。若敌人卡在Attack，请记录Current State及Animator当前状态，优先核对现有FSMOnExit的OnAttackExit消息，不要自行添加第二个攻击结束计时器。

可以做的小练习：临时把Recovery Duration改为3，观察攻击动画速度不变，只是Recover更久；理解后改回1.5。

当前整体验证已集中到[A7收尾与验收](../开发/敌人AI_A7_收尾与验收.md)。已明确验证过的相同项目不用重复执行；敌人自动连段仍未实现，不因开始收尾自动开发。
