# S8b：负重档位的实际动作效果

> 2026-10-10版本说明：本篇保留该批次交付时的讲解。玩家的ProcessInventoryInput、UpdateCombatActions、UpdateLockOn及背包开合、使用守卫现在位于PlayerController；ActorController保留共用运动、动画回调和公共virtual入口。原玩法规则不变，旧源码行号可能已移动，当前阅读位置见[控制器拆分第一批](../../敌人AI系统/第一批/学习/角色控制器_拆分第一批_分节学习.md)。

S8a 只做计重和显示，本批让重量比真正影响角色动作。轻/中/重三档翻滚的前进速度和动画播放速度不同，超重时禁止奔跑和翻滚、只能慢走。项目只有一套翻滚动画资产，三档用播放速度参数区分；无敌帧复用既有判定，本批不新增受击代码。用户拍板：翻滚前进速度轻 3 / 中 2 / 重 1 米每秒，动画速度 1.15 / 1.0 / 0.85，超重慢走倍率 0.5，静止翻滚改为向前翻出一段。

2026-10-09审查补充：上面的3/2/1是最初方案值；当前脚本默认值及SampleScene玩家PlayerHandle保存的速度已为轻5、中4、重2.5米每秒。实际动作读取Inspector里的组件配置，本次不修改这些数值。以下查看步骤按当前玩家配置说明。

## 1. 新增方法的调用关系

本批新增一个属性和三个私有方法，全部在 [ActorController.cs](../../../Assets/Scripts/Controller/ActorController.cs)。调用关系按角色动作的两条入口排列：

```text
玩家正常移动（每帧）
  UpdateAnimatorMovement / UpdateMovementVelocity
    → GetMoveMultiplier
      → CurrentLoadLevel（读 InventoryManager.LoadLevel）
        超重时返回慢走倍率，其余档位按奔跑键返回奔跑倍率或1

玩家按翻滚键（触发）
  UpdateCombatActions
    → CurrentLoadLevel（判断是否超重，超重则不翻滚）
    → GetRollAnimationSpeed（设置 Animator 的 RollSpeed 参数）
    → animator.SetTrigger("Roll")

Animator 进入 Roll 状态（状态机行为 OnStateEnter）
  FSMOnEnter → SendMessageUpwards("OnRollEnter")
    → CurrentLoadLevel
    → GetRollForwardSpeed
    → 设置 moveSpeedVector 的翻滚前进速度
```

`CurrentLoadLevel` 看起来像变量，实际是属性：每次读取都执行 `get` 里的代码，调用 `InventoryManager.LoadLevel`，后者又读 `EquipLoadRatio`，最终遍历七个装备位置求和。它不另存一份重量，换装后下一次读取自动得到新档位，没有缓存延迟（满足 WT-08 即时切换）。

## 2. 从档位读取倍率：CurrentLoadLevel 与 GetMoveMultiplier

先读 `CurrentLoadLevel`：敌人没有 `inventoryManager`（`ActorManager.Awake` 只给 Player 标签的角色 Bind 背包），或背包组件未就绪时返回 `EquipLoadLevel.Light`，不限制任何动作。所以本批改动只影响玩家，敌人行为不变。

再读 `GetMoveMultiplier`：超重时直接返回 `overloadedWalkMultiplier`（默认 0.5），不看 `PI.run`——超重时奔跑键按未按处理。其余档位按 `PI.run` 返回 `RunSpeedMultiplier` 或 1，与改之前的逻辑一致。

`UpdateAnimatorMovement` 有两处（非锁定单轴、锁定双轴）、`UpdateMovementVelocity` 有一处原本写的是 `PI.run ? RunSpeedMultiplier : 1.0f`，本批都改成调用 `GetMoveMultiplier`。这样超重时：移动速度 = `MoveSpeed × 0.5`（3.0 → 1.5 米每秒），Forward 动画参数也乘 0.5，角色播放走路动画而不是跑步动画。输入层 `run` 字段仍如实记录"玩家按了奔跑键"，只是消费层不采纳——这是有意为之：`run` 是设备快照，超重是角色状态，两者职责不同。

## 3. 超重禁滚：UpdateCombatActions 的触发条件

读 `UpdateCombatActions` 开头的翻滚触发块。原本条件是 `!isAttacking && PI.roll && CheckState("Ground")`，本批增加 `CurrentLoadLevel != EquipLoadLevel.Overloaded`。超重时即使玩家按了翻滚键，也不调用 `SetTrigger("Roll")`，翻滚动画不播放。

注意：`CanOpenInventory` 里有 `PI.roll` 的判断（本帧有翻滚请求则拒绝打开背包）。超重时按键仍算"有请求"，所以超重时按翻滚键同样不能开背包——这个语义保持不变，不是本批要改的点。

触发翻滚前调用 `SetFloat("RollSpeed", GetRollAnimationSpeed(CurrentLoadLevel))`，把当前档位的动画速度写进 Animator 参数。下一节解释这个参数怎么用。

## 4. RollSpeed 参数：Animator 状态的速度乘数

打开 [Actor.controller](../../../Assets/Art/Animator/Actor.controller) 的 Roll 状态。本批给它启用了 Speed 参数，绑定到新增的 float 参数 `RollSpeed`（默认 1，避免未设置时动画静止）。

工作机制：Animator 状态的 Speed Parameter 不是改动画时长，而是改播放速度——`RollSpeed = 1.15` 时动画比原速快 15%，`0.85` 时慢 15%。轻档角色翻得敏捷，重档迟滞，配合前进速度差异，三档肉眼可辨。项目只有 `ybot@Sprinting Forward Roll` 一套翻滚动画，没有轻/中/重三套独立资产；用速度参数区分是当前资产下的实现，WT-01..03 的"动画"维度属于参数级实现，待独立资产到位后可换成动画状态切换，两个方案不冲突。

无敌帧机制：`StateManager.Update` 里 `IsInvincible = IsRoll || IsBackJump`，整个 Roll 状态期间无敌。动画速度改变后，状态时长也跟着变——轻档动画快，无敌时间短；重档慢，无敌时间长。这是"整状态无敌"机制的自然结果，不是专门设计的无敌帧参数。受击入口 `ActorManager.TryDamage` 第三个分支（`IsInvincible` 为真时 `return`）本批没动，翻滚中被攻击不掉血的验证复用这条既有路径。

`Actor1Hand` / `Actor2Hands` 两个 AnimatorOverrideController 都基于 Actor.controller，只覆盖动画片段、继承状态结构与参数。双持切换会重置 Animator 参数值，但每次触发翻滚前都会重新 `SetFloat("RollSpeed", ...)`，所以切换持握后翻滚档位仍然正确。

## 5. OnRollEnter：翻滚前进速度怎么来

这是本批理解的关键。先看翻滚时角色为什么会向前移动。

翻滚动画 `ybot@Sprinting Forward Roll` 自带 root motion，但被 `RootMotionController` 拦截后，`OnUpdateRootMotion` 只在 `Attack1HandC` 状态把位移累加到 `deltaPosition`。Roll 状态的动画位移被丢弃，角色翻滚时的水平移动只来自 `moveSpeedVector`——它是进入翻滚那一刻的移动速度。

进入 Roll 状态时，`FSMOnEnter`（挂在 Roll 状态上的状态机行为）通过 `SendMessageUpwards("OnRollEnter")` 通知 ActorController。`OnRollEnter` 做 `isMovementLocked = true`，之后 `UpdateMovementVelocity` 不再更新 `moveSpeedVector`，所以翻滚期间一直沿用进入时的速度。

改之前的 `OnRollEnter` 没有设置 `moveSpeedVector`，只是锁住它。这意味着：跑着按翻滚，以跑的速度前移；**站着不动按翻滚，速度是零，角色原地翻**。本批改成：

```csharp
Vector3 rollDirection = moveSpeedVector.sqrMagnitude > 0.01f
    ? moveSpeedVector.normalized
    : PlayerModel.transform.forward;
moveSpeedVector = rollDirection * GetRollForwardSpeed(CurrentLoadLevel);
```

方向沿用进入前的移动方向；静止翻滚（速度为零）时改用模型面朝的方向，让角色向前翻出一段。速度按档位读取组件上保存的`lightRollSpeed`、`mediumRollSpeed`和`heavyRollSpeed`，当前玩家配置为5、4、2.5米每秒。翻滚期间移动更新被锁定，这里设置的值一直沿用到翻滚结束。

这是一个行为变化：不管什么档位，静止翻滚从"原地"变成"向前翻一段"。用户已认可，理由是轻/中/重档位需要有"距离"落地，黑魂原作静止翻滚也是向前翻的。

## 6. 在 Unity 中查看

测试装备：测试剑和测试盾 Weight 均为 5，初始总重 10、上限 30，比例约 33.3%，属中档。

1. 进入SampleScene，选择玩家根物体`PlayerHandle`上的`ActorController`，确认“装备负重动作”区段有七个参数（三档翻滚速度、三档动画速度、超重慢走倍率）。当前玩家速度为5、4、2.5；背包组件`InventoryManager`仍在视觉模型上，两者不要混淆。
2. 中档（33.3%）按翻滚，观察动画播放速度为原速（RollSpeed=1.0），翻滚前进速度使用当前的`mediumRollSpeed`，保存值为4米每秒。
3. 打开背包，卸下一件重量5的装备，总重变5、比例16.7%，属轻档。关闭背包后按翻滚：动画加快15%，前进速度使用`lightRollSpeed`，保存值为5米每秒。
4. 先把卸下的装备重新装备，确认总重恢复10。把视觉模型上InventoryManager的`equipLoadMax`改为12，比例约83.3%，属重档：翻滚动画速度0.85，前进速度使用`heavyRollSpeed`，保存值为2.5米每秒。再把上限改为8，比例125%，属超重：按奔跑键仍慢走，基础速度3、慢走倍率0.5时约1.5米每秒；按翻滚键无反应。检查后把上限恢复30。
5. 跨档即时切换（WT-08）：中档状态下翻滚一次，等待翻滚结束，再打开背包卸下一件装备到轻档，关闭背包后再次翻滚。第二次应立即使用轻档速度与动画速度，不需要重新进入Play。
6. 翻滚受击无敌：放一个能打到你的敌人，轻/中/重档分别翻滚穿过其攻击判定，确认翻滚期间不掉血（无敌帧复用既有 `IsInvincible`）。注意超重档无法翻滚，这条不适用。
7. 检查玩家变为超重前后，已有敌人的输入与普通移动没有随玩家负重改变。当前EnemyInput只计算方向，没有主动奔跑或翻滚流程，不能要求现有敌人演示翻滚来验证本批。

退出 Play 前把 Inspector 改过的 `equipLoadMax` 恢复 30；退出 Play 不会保存运行时修改。

## 7. 本批能做和不能做

能做：轻/中/重三档翻滚有不同前进速度和动画播放速度；超重禁跑、禁滚、慢走；换装后档位即时生效；翻滚期间无敌（复用既有判定）。

不能做或不完整：没有轻/中/重三套独立翻滚动画资产，靠速度参数区分；动画速度同时改变无敌时长，不是独立的"无敌帧参数"；静止翻滚行为从原地变为向前（全档位生效，非仅负重相关）；受击入口为既有代码，本批未改。这些项未在 Unity 实测，等待你的运行确认与学习确认。

验证：Unity 编辑器自动编译通过（Library/ScriptAssemblies/Assembly-CSharp.dll 含全部新成员，Editor 日志无 C# 错误）；29.9/30.0/69.9/70.0/100.0/100.1 六个端点的档位→参数数值已静态推演。没有新增或运行功能测试，没有进入 Unity Play；三档翻滚距离/动画差异、超重禁跑禁滚慢走、换装跨档即时切换、翻滚受击无敌、敌人不受影响均由你实测。

## 8. 练习

先预测，再验证：假设给测试剑的 Weight 从 5 改成 18（在 Inspector 改 EquipmentData 资产或调试入口），总重变成 18+5=23，上限 30，比例约 76.7%。

- 预测：这个比例落在哪个档位？翻滚前进速度和动画速度分别是多少？
- 验证：进 Play，按翻滚，观察实际表现是否符合预测。
- 再预测：把剑 Weight 改成 26，总重 31，比例超过 100%，这时按翻滚和按奔跑分别会怎样？
- 验证后把剑 Weight 恢复 5。

这个练习帮助你确认档位端点归属（76.7% 属重档、100% 是重档上限、超过 100% 才超重）和"换数值即换行为"的即时性。
