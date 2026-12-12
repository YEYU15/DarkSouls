# 敌人AI A4：取消旧攻击、恢复行动与死亡停止

本批完成A4-1和A4-2。没有增加行为状态、动画或生命值系统，也不用重新配置场景。独立编译和少量离线状态检查通过；Unity实际受击、弹反、处决和死亡仍由你验证。

后续A6已经增加返回和巡逻，下文按当前目标失效规则说明；A7整体验证集中见[收尾与验收](../开发/敌人AI_A7_收尾与验收.md)，不必重新阅读本篇。

## 先看本批方法怎样连接

```text
已有ActorManager.Hit / Stunned / Block / Die
    → EnemyController.IssueTrigger（重写原入口）
        → InterruptActions
            → ClearAttackMotion（父类新增方法）
            → BeginRecovery
        → base.IssueTrigger（原来的Animator触发器提交）

已有Timeline → ActorManager.LockUnLockActorController(true)
    → EnemyController.IssueBool
        → InterruptActions → BeginRecovery
        → base.IssueBool（原来的Lock参数提交）

已有动画退出消息 → EnemyController.OnAttackExit
    → 原来的关闭伤害碰撞体
    → BeginRecovery（和中断共用，不重新计时）

Unity调用EnemyController.Update / FixedUpdate
    → UpdateInterruptions
        → HasValidTarget
        → 需要停止时调用InterruptActions
```

前两条是普通方法调用，最后一条是Unity生命周期回调；OnAttackExit仍由已有FSMOnExit发送消息。本批没有新事件订阅。

## 第一节：谁让敌人立即取消攻击

先看[EnemyController.IssueTrigger](../../../../Assets/Scripts/Controller/EnemyController.cs:332)，再看[IssueBool](../../../../Assets/Scripts/Controller/EnemyController.cs:343)。

ActorManager原来就通过ActorController引用调用这两个方法。现在父类方法允许重写，因此同一个入口遇到EnemyController时，会先执行敌人的实现。ActorManager不需要增加“如果是敌人”的判断。

- OnHit、Stunned、Block、Die：敌人先调用InterruptActions，再让父类提交原来的动画触发器。
- Lock=true：敌人先取消动作，再让父类设置Timeline动画锁。Lock=false只解除锁，不补发攻击。
- 玩家没有重写这两个方法，继续直接提交原动画参数，不进入敌人的Recover。

这里不能只等OnHitEnter：ActorManager刚提交OnHit时，Animator可能仍显示Ground。如果敌人的Update在这之后执行，旧逻辑可能又提交Attack。现在InterruptActions会记住interruptionFrame，CanActOnGround在这一帧直接拒绝行动。

父类对应入口见[IssueTrigger](../../../../Assets/Scripts/Controller/ActorController.cs:543)和[IssueBool](../../../../Assets/Scripts/Controller/ActorController.cs:549)。父类只是加了virtual，参数提交方式没改。

## 第二节：取消什么，什么时候重新行动

沿[InterruptActions](../../../../Assets/Scripts/Controller/EnemyController.cs:350) → [ClearAttackMotion](../../../../Assets/Scripts/Controller/ActorController.cs:351) → [BeginRecovery](../../../../Assets/Scripts/Controller/EnemyController.cs:322)阅读。

InterruptActions依次做这些事：

1. 记住取消动作的帧号，清EnemyInput方向和旧导航路径。
2. StopOrdinaryMovement停止普通走路速度和刚体水平速度。
3. ClearAttackMotion清尚未应用的攻击推力、根运动增量；不修改角色当前位置，也不清掉刚体原有纵向速度。
4. ResetTrigger("Attack")取消尚未播放的攻击请求，WeaponDisable关闭伤害碰撞体。
5. BeginRecovery尝试让Attack进入Recover。

BeginRecovery只有看到当前状态是Attack才记录等待时间。因此：

- 正常挥完：OnAttackExit调用它，从退出时开始等1.5秒。
- 攻击中受击、被弹反或被处决锁定：InterruptActions调用它，从取消时开始等1.5秒。
- 后续又收到OnAttackExit：已经是Recover，不再延长等待。
- 追击中受击：原来不是Attack，不额外添加1.5秒受击冷却。

等待可以和受击、硬直动画同时进行，但等待到期不代表可以立刻攻击。[Update](../../../../Assets/Scripts/Controller/EnemyController.cs:155)仍要求敌人回到Ground、输入允许、没有Lock且玩家有效，才重新判断攻击距离；返回和巡逻不要求玩家有效。打开背包暂停时Time.time不增长，不能把等待时间偷偷消耗完。

## 第三节：死亡与目标失效为什么还要逐帧检查

沿[UpdateInterruptions](../../../../Assets/Scripts/Controller/EnemyController.cs:363) → [HasValidTarget](../../../../Assets/Scripts/Controller/EnemyController.cs:391)阅读，最后看[FixedUpdate的接入位置](../../../../Assets/Scripts/Controller/EnemyController.cs:189)。

IssueTrigger/IssueBool能接住角色管理器的调用，但玩家物体被停用、目标被销毁或EnemyInput被停用，不一定会经过这两个方法。因此Update和FixedUpdate还要检查当前事实：

- 敌人IsDead：取消旧动作并回到Idle，停止追击和伤害。
- 玩家不存在、物体/控制器停用或已经死亡：取消原战斗，远处敌人Return，返回完成后按巡逻配置进入Patrol或Idle；已经Return或Patrol时不因目标失效取消移动。原战斗敌人已经在出生位置附近时可直接Idle。
- 输入停用、Timeline锁定或已经进入不能行动的非攻击动画：取消旧动作；原来正在Attack时保留一次Recover等待。
- 玩家只是跑远：引用仍有效，不取消已经提交的当前一刀。
- 更换player引用：HasValidTarget读取新物体上的控制器，不沿用旧玩家的死亡状态。

FixedUpdate再检查一次，是因为角色可能在Update之后才受击或失去目标。AI已经不在Attack时，FixedUpdate还会清攻击位移并关闭伤害，防止旧攻击动画在过渡中又写入推力或开启碰撞体。

另一个接入位置是[WeaponManager.WeaponEnable](../../../../Assets/Scripts/Manager/WeaponManager.cs:333)：角色已经死亡、控制器或输入组件停用、Timeline锁定时，旧动画事件不能重新开启伤害。这只是限制伤害窗口，原来的伤害数值和命中判断没有重写。

OnDisable也复用InterruptActions并回到Idle。本批不做复活或重新生成敌人。

## Unity验证：代码看完后再做

沿用现有场景和组件，不需要增加组件、修改动画或Timeline资产。下面的临时测试数值和停用操作只在Play模式修改，停止运行后恢复，避免误改正式配置。

1. **保留正常攻击**：靠近敌人，确认敌人仍能挥出第一段攻击；玩家离开攻击距离，敌人挥完当前一刀，再按间隔重新判断。打开背包时动画和等待暂停。
2. **普通受击与恢复**：让敌人受到一次非致命攻击，分别在追击时、挥刀时测试。敌人受击期间不追击、不补发旧刀；回到Ground且原攻击等待到期后，按玩家新位置行动。如果现有伤害会直接击杀敌人，可在Play模式临时调高敌人StateManager的MaxHP和HP，两个都要改。
3. **弹反与处决**：沿用已有弹反操作，让敌人进入Stunned，再按已有交互流程处决。硬直和Timeline锁定期间，敌人不追击、不另外出招，也不因旧刀继续伤害玩家。若敌人存活，解锁并回到Ground后重新判断距离；若死亡，保持停止。不要手动修改Lock代替整条处决流程的验证。
4. **敌人死亡**：击杀正在追击或攻击的敌人。敌人不继续滑行或出招，左右武器碰撞体关闭；没有新增掉落或复活。
5. **玩家失效**：让玩家死亡，或者在Play模式临时停用PlayerHandle。敌人不报错、不继续打尸体；远处可返回，完成后有巡逻点则巡逻，否则待机。已经巡逻的敌人可以继续巡逻，不能把未进入Idle当成失败。目标销毁也使用同一失效检查；不实现自动寻找另一个玩家。
6. **组件停用**：敌人追击/攻击时临时取消EnemyController或EnemyInput组件的启用勾选，确认停止移动和伤害。敌人控制器停用时不会再执行Update，但已有WeaponEnable限制仍阻止旧动画开启伤害。

测试出现异常时，告诉我“敌人当时是追击还是攻击、触发了什么、Inspector的Current State是什么、Console有没有错误”即可。A4运行确认前，不继续A5导航。
