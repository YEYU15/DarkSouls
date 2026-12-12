# 敌人AI A2：实际追击与近距离停止

> 2026-10-10版本说明：本篇保留A2交付时的流程、旧源码行号和检查记录。控制器第二批拆分已将状态、目标、距离和CanEnemyMove迁入EnemyController，EnemyInput只保存方向与动作字段；当前调用顺序、配置位置和验证步骤见[控制器拆分第二批](角色控制器_拆分第二批_分节学习.md)。A2当时的追击距离背景保留；A3攻击和后续导航、巡逻已实现，当前状态以阶段任务为准。

本批合并A2-1和A2-2：敌人在空地发现玩家后靠近，水平距离小于等于2米时停下；停下后，玩家超过2.5米才继续靠近。两项数值可以在Inspector调整，不代表攻击距离。敌人仍不会攻击或绕墙。

当前进度统一见[阶段开发任务](../开发/敌人AI_阶段开发任务.md#11-a2追击移动与停止记录)。这次没有修改场景、资产、玩家输入或玩家移动规则。

## 1. 先看本批方法的调用关系

Unity调用EnemyInput的生命周期方法：

```text
Awake → 缓存同物体的ActorController
OnEnable → StopMovement，重置待机和近距离停止标记
Update → StopMovement
       → ActorController.CanEnemyMove
       → 允许移动时：UpdateState → UpdateChaseMovement
OnDisable → StopMovement
```

上面各个Unity回调不是互相调用。Update内部列出的方法才是普通方法调用。本批没有新增事件。

ActorController仍由Unity独立调用：

- Update沿用已有UpdateAnimatorMovement、UpdateModelRotation、UpdateMovementVelocity，读取EnemyInput保存的方向；两个组件的Update不是直接互相调用，也没有指定它们的执行先后。
- FixedUpdate新增CanEnemyMove判断，不允许普通追击时先清moveSpeedVector，再沿原流程提交刚体速度、根运动和推力。

## 2. 第一节：先清旧方向，再判断敌人能不能追击

阅读[EnemyController.Update（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:155) → [EnemyInput.StopMovement](../../../../Assets/Scripts/Input/EnemyInput.cs:31) → [EnemyController.CanEnemyMove（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:589)。

StopMovement把DirectionForward、DirectionRight、DirectionMagnitude和DirectionVector全部清零。Update每帧先调用它，因此后面的条件拒绝移动时，不会留下上一帧的追击方向。

CanEnemyMove读取现有角色事实，不另外保存一份“能不能行动”的状态：

- 角色控制器或敌人输入组件停用、角色死亡、普通输入关闭、游戏暂停：返回false。
- 动画移动锁或Animator的Lock开启：返回false。Timeline沿用现有Lock参数限制角色。
- 当前不是Ground，或者正在过渡到非Ground动画：返回false。受击刚开始过渡时就停止追击，不等StateManager更新。

返回false时，EnemyInput保留原来的Idle/Chase行为状态，但不更新距离、不输出追击方向。角色回到可行动的地面状态后，下一次Update重新判断。

Awake只缓存角色控制器引用；OnEnable从待机开始，OnDisable清旧方向。不要在场景里再添加一份ActorController。

## 3. 第二节：选择状态，再计算追击方向

阅读[EnemyController.UpdateState（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:236) → [EnemyController.UpdateChaseMovement（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:399)。

UpdateState沿用A1规则：8米内发现玩家，已经发现后超过12米才丢失。这个距离包含高度差。没有玩家引用时返回Idle。

UpdateChaseMovement只在Chase时继续：

1. 玩家位置减去敌人位置，得到指向玩家的向量。
2. 把y设为0，只使用水平方向和水平距离；AI不通过方向输入让敌人飞向高处。
3. 判断停止与恢复距离。
4. 需要继续靠近时，DirectionVector保存单位世界方向，DirectionMagnitude设为1。
5. InverseTransformDirection把同一个方向转成相对敌人根物体的方向，填写DirectionForward和DirectionRight，供观察和兼容共用输入字段。

这里不调用CalculateDirectionMagVec。那个方法用于键盘/摇杆的方形输入转圆形输入；AI已经有准确世界方向，再转换会改变追击方向和速度。

## 4. 第三节：为什么停止和恢复不是同一个距离

仍阅读UpdateChaseMovement中的isStoppedNearPlayer判断：

| 当前情况 | 默认水平距离 | 结果 |
| --- | --- | --- |
| 正在靠近 | 小于等于2米 | 记住已经靠近，停止输出方向 |
| 已经停住 | 2米到2.5米 | 保持停止 |
| 已经停住 | 大于2.5米 | 清除停止标记，继续靠近 |

敌人不会因为玩家在2米边界附近小幅移动而反复走停。停住时仍然是Chase，因为敌人没有丢失玩家。回到Idle时清除这个停止标记。

当前停止时保持已有朝向，不额外跟随玩家原地转身；攻击前如何面向玩家留到A3讨论。

## 5. 第四节：角色控制器才是真正移动物体的地方

本批接入位置：[ActorController.FixedUpdate](../../../../Assets/Scripts/Controller/ActorController.cs:116)。

已有UpdateMovementVelocity使用DirectionVector、MoveSpeed和奔跑倍率算出moveSpeedVector，FixedUpdate再把它提交给Rigidbody。EnemyInput没有直接改Transform.position，也没有另加NavMeshAgent。

FixedUpdate在提交速度前再次调用CanEnemyMove，是因为敌人可能在采集方向之后才受击、死亡或被Timeline锁定。这个判断只对EnemyInput生效，防止旧追击速度继续推动敌人；不会改变玩家的判断路径，也不会清除动画根运动和推力。

速度仍在敌人ActorController的Move Speed里调整，默认使用现有3米/秒。追击没有新增独立的速度配置。

## 6. Unity配置与验证

1. 等Unity编译，确认Console没有新的错误；不需要新增组件。
2. 退出Play，选择敌人根物体，在EnemyInput中把Player绑定到玩家根物体PlayerHandle。保留Detection Distance=8、Disengage Distance=12、Stopping Distance=2、Resume Distance=2.5。停止距离应小于恢复距离，恢复距离应小于丢失距离。
3. 确认EnemyInput和ActorController启用，Input Enabled开启，Move Speed大于0；使用平坦空地，先不要隔墙测试。
4. 进入Play，走到敌人8米内。预期敌人转向并走近玩家，在约2米处停住；敌人当前状态仍为Chase。距离按根物体位置计算，不是模型边缘间距。
5. 玩家稍微走开，距离没有超过2.5米时敌人不动；超过后继续靠近。从侧面接近，检查敌人没有沿错误角度走斜线。
6. 快速拉开到12米外，敌人返回Idle并停止。正常走路可能被敌人追上，可在Play中暂停编辑器，把玩家临时移远，再恢复；退出Play后位置不会保留。
7. 打开背包，世界和敌人都暂停；关闭背包后继续追击。打中敌人时检查它不顶着受击动画走路，动画结束回到Ground后才恢复；击杀后不继续普通追击。
8. 顺便确认玩家移动、转向、锁定和背包开合没有变化。

练习：退出Play后把停止/恢复距离改为3和3.5，先预测敌人在哪里停，再运行观察。结束后恢复2和2.5。

## 7. 本批检查和未做内容

独立Unity引用编译通过；少量离线检查覆盖原状态距离、水平追击、停止/恢复边界、暂停、输入停用、死亡、动画锁和受击过渡。检查复用`.workbuddy/validation/enemy-ai-a1/CheckEnemyState.ps1`，使用实际EnemyInput和CanEnemyMove源码，Unity类型使用最小替代。

没有运行Unity，检查不能代替实际动画、物理碰撞、场景引用、脚本回调顺序或真实移动验证。Unity验证与学习确认等待用户反馈。

未实现自动攻击、导航绕障碍、视野遮挡、返回出生点、玩家死亡后的完整目标规则或独立的受击行为状态。没有提交或推送代码。
