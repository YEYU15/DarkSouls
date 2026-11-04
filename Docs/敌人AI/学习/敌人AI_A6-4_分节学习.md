# 敌人AI A6-4：受伤后发现玩家

本批实现用户确认的规则：敌人实际被当前玩家打伤且存活，就记住攻击者；待机和返回途中都能生效。敌人能行动、原攻击等待结束后，双方仍在出生位置20米范围内，才恢复追击，不要求玩家先进入前方视野。

A6-3原来安排的是候选巡逻，A6-4交付时没有开始巡逻，也没有修改它的编号。新增受伤发现记为A6-4，按用户选择先实现这一批。当前固定巡逻已另行接入，见[A6-3分节学习](敌人AI_A6-3_分节学习.md)。

生产代码只修改ActorManager和EnemyController，新增一个攻击者引用、两个方法，没有新增AI状态、事件或场景组件。

## 先看本批方法怎样连接

```text
已有ActorManager.HitOrDie
    → 记住扣血前的HP，执行原ChangeHP
    → 存活：按原规则决定是否调用Hit播放受击
        → HP确实减少，且受伤角色是EnemyController
            → 新增NotifyDamageReceived(攻击者根物体)
                → 攻击者是当前绑定的player：记住pendingDamageAttacker
    → 死亡：执行原Die，不发送受伤发现通知

Unity调用已有EnemyController.Update
    → 原CanActOnGround允许行动
    → 原Recover已经到期（如果本来就在攻击后等待）
        → 新增ReactToDamage
            → 取出并清除本次受伤记录
            → 双方在20米活动范围内：进入Chase，清旧路径
            → 任一方在范围外：调用原BeginReturn
        → 原UpdateState、TryStartAttack或UpdateChaseMovement
```

NotifyDamageReceived是普通方法调用，不是事件登记；它只记住攻击者，不立即执行ReactToDamage。后者由后续Update在行动条件允许时调用，两者不是同一时刻执行。

## 第一节：什么情况才通知敌人

接入位置：[ActorManager.HitOrDie](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Manager/ActorManager.cs:218)。

HitOrDie先记住hpBeforeDamage，再执行原ChangeHP。只有HP实际减少、敌人仍存活，才调用NotifyDamageReceived。传入的是武器所属ActorManager的transform，也就是攻击者根物体，不是剑的Transform。

- 无敌躲过和不扣血的格挡：TryDamage不进入本次扣血流程，不通知发现。
- 攻击力为0、生命值没有减少：不通知发现；原动画规则不在这批修改。
- 不播放受击动画但实际扣血：仍通知发现，不能只靠OnHit触发器判断是否受伤。
- 致死伤害：执行原Die，不安排追击。玩家受伤也仍走原流程，不使用敌人的发现逻辑。

通知放在原Hit调用之后。敌人正在攻击时，Hit通过已有IssueTrigger先取消攻击并进入Recover；新通知不能把Recover直接改成Chase，跳过原1.5秒等待。

## 第二节：为什么先记住攻击者

新增方法：[NotifyDamageReceived](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:205)。

方法只接受与player相同的攻击者，并保存到pendingDamageAttacker。例如玩家从背后砍中敌人，敌人知道谁打了自己，但此时仍先播放受击，不能在受击中转身或挥刀。

本批仍只有Inspector绑定的一个玩家目标，不让敌人互相攻击，也不增加攻击者列表。停用、重新启用或死亡时清除旧记录，避免下次启用后补一次旧追击。

## 第三节：恢复行动后怎样追击

新增方法：[ReactToDamage](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:212)，接入位置：[Update](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:172)。

Update只在可行动Ground且不处于Attack或尚未结束的Recover时调用。ReactToDamage先取出并清除记录，同一次受伤不会每帧重复处理；攻击者已不是当前玩家，或者玩家已经死亡、停用，就不使用旧信息。

这里才检查敌人与玩家到出生位置的距离。例如玩家砍中敌人时还在范围内，但趁敌人受击跑出20米，敌人恢复后仍开始或继续返回。范围内才进入Chase，并清除原近距离停止标记和返回路径。

受伤发现不检查8米发现距离、前方120度或当前视线，玩家从背后攻击也能被发现。随后仍执行原UpdateState，所以12米丢失距离、敌人越界返回、完整导航路径、出招与实际命中遮挡都保留。发现攻击者不代表可以穿墙攻击或追到活动范围外。

转身继续使用原追击方向和模型旋转；已经足够近、允许攻击时，TryStartAttack仍在出招时对齐朝向，没有新增受击转身动画或旋转系统。

## 代码看完后：Unity怎样验证

本批不用添加组件、填写新参数或重新Bake。此前箱体与拉杆的Obstacle配置仍需单独完成Bake，不能把这批代码检查当成导航烘焙已经完成。

1. 待机或巡逻中从背后受伤：玩家从敌人背后普通攻击，敌人实际掉血后先受击，恢复后转向玩家并追击或攻击，不要求玩家先绕到正面。有巡逻点时通常处于Patrol，没有巡逻点时才是Idle，不必为了测试删除正式巡逻配置。
2. 返回背后受伤：先引敌人离开出生位置并让它进入Return，再在双方均处于活动范围内时从背后攻击。敌人先停下受击，随后停止返回、恢复追击。
3. 范围外保持返回：在活动范围边缘攻击返回中的敌人，让玩家在敌人受击期间离开20米范围。敌人恢复后仍返回，不跟随玩家越界；不要为了测试保存玩家或敌人的临时场景位置。
4. 原节奏与死亡：攻击中的敌人被打断后，原1.5秒等待仍有效；敌人被打死后不转身反击。再确认一次玩家被敌人攻击的原扣血与受击流程正常。

独立编译和使用替代动画、物理返回值的小范围检查已通过，Unity真实动画、转向和近战表现仍由用户验证。本批未操作Unity，没有提交或推送。

2026-10-12用户反馈：已经看完并验证本批受伤发现，没有问题。该反馈不代替随后A6-3巡逻的场景配置与实际运行验证。
