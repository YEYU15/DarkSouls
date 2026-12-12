# 敌人AI A1：待机与追击状态切换

> 当前开发、验证与学习进度统一见[敌人AI阶段开发任务](../开发/敌人AI_阶段开发任务.md)；本文保留本批交付时的阅读说明与操作步骤。
> 控制器拆分第二批已将原EnemyInput中的状态与距离判断迁入EnemyController；本篇旧代码位置和配置步骤不再代表当前结构，当前学习与验证见[第二批学习文档](角色控制器_拆分第二批_分节学习.md)。
> 后续输入整理：敌人仍继承UserInputInterface，玩家专用字段已移至PlayerInputInterface，说明见阶段任务§9–10。A2现已接入追击移动，当前调用与验证步骤见[A2分节学习](敌人AI_A2_分节学习.md)；下面“敌人不动”的验证结果只适用于A1交付时的版本，不再适用于当前代码。

本批指A1交付时：敌人根据与玩家的距离，切换`Idle`（待机）和`Chase`（已发现玩家），当时不移动或攻击。当前A2已经补上移动，本文保留状态切换的学习背景。

生产代码只修改了[EnemyInput.cs](../../../../Assets/Scripts/Input/EnemyInput.cs)。没有修改ActorController、场景或资产。按ponytail最小实现原则，复用现有组件，不增加状态基类或状态管理器。

## 1. 先看调用关系

Unity在组件启用时调用`EnemyInput.OnEnable()`，把状态设为待机，并清除原占位攻击信号与移动方向。

随后，Unity每帧调用`EnemyInput.Update()`。游戏没有暂停、`inputEnabled=true`时，`Update`调用`UpdateState()`；后者读取玩家距离并修改`currentState`。

`OnEnable`和`Update`都是Unity生命周期回调，不是互相调用。`UpdateState`是普通方法，由`Update`调用。本批没有订阅或发送事件。

原有接入：`ActorController.Awake()`在敌人分支取得同物体的`EnemyInput`作为`PI`。这一批没有修改该接入，也没有给控制器增加追击或攻击调用。

## 2. 第一节：OnEnable从待机开始

阅读[EnemyController.OnEnable（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:134)。

- `currentState = EnemyState.Idle`：敌人组件启用后从待机开始。
- `RB = false`：删除旧脚本在`Start`里设置`RB=true`的占位行为，不再默认发送右手轻攻击信号。
- A1原来先清两个方向字段，再调用CalculateDirectionMagVec；当前A2改为调用StopMovement直接清除方向和强度，结果仍然是从静止开始。

`EnemyState`枚举只列出当前支持的两个行为。`currentState`保存敌人当前选择的行为；它与Animator中的`Ground`、攻击动画状态不是同一份状态。

## 3. 第二节：Update决定是否继续判断

阅读[EnemyController.Update（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:155)。

A1原来直接检查Time.timeScale和inputEnabled。当前A2先清方向，再通过CanEnemyMove检查这两项及角色动作限制；拒绝时仍保留当前行为状态，不继续判断距离。

允许时，Update调用UpdateState；A2随后增加UpdateChaseMovement计算实际追击方向。状态判断仍没有计时器或额外的状态管理器。

## 4. 第三节：UpdateState如何切换

阅读[EnemyController.UpdateState（迁移后）](../../../../Assets/Scripts/Controller/EnemyController.cs:236)。

没有绑定玩家，或玩家物体已销毁时，方法把状态设为待机后返回。游戏暂停时不会执行到这里，恢复更新后才重新判断。

有玩家引用时，`Vector3.Distance`计算敌人和玩家根物体的世界空间直线距离，包含高度差。然后，`switch`根据原状态选择不同条件：

| 原状态 | 当前距离（使用默认值） | 结果 |
| --- | --- | --- |
| Idle | 小于等于8米 | 改为Chase |
| Idle | 大于8米 | 保持Idle |
| Chase | 大于12米 | 改为Idle |
| Chase | 小于等于12米 | 保持Chase |

例如玩家在10米处：敌人原来是待机，就继续待机；敌人之前已经发现玩家，就继续追击。两个不同的距离可以避免玩家在8米附近走动时，敌人反复切换状态。

`detectionDistance`和`disengageDistance`可在Inspector调整，丢失距离应大于发现距离。这一批没有自动纠正两个数值的大小关系，需要配置时保持正确。

本批只按距离发现玩家，隔着墙也会进入Chase；尚未实现视野、墙壁遮挡、导航或死亡行为状态。

## 5. A1交付时的Unity配置与验证（当前请使用A2步骤）

1. 等待Unity编译，确认Console没有新的编译错误。退出Play后，选择敌人根物体`EnemyHandle`，找到已有的`EnemyInput`，不要重复添加组件。
2. 把玩家根物体`PlayerHandle`拖到`Player`字段；不要拖玩家视觉模型。保留`Detection Distance=8`、`Disengage Distance=12`，确认组件已启用、`Input Enabled`已勾选，然后保存场景。
3. 进入Play，选中敌人，观察`Current State`。它是普通序列化字段，Inspector仍允许修改，但本批只用它观察，不要手动选择状态。
4. 让玩家远离敌人超过12米，观察状态为`Idle`；走到8米内，观察状态变为`Chase`。敌人仍站在原地，这是本批预期。
5. 从8米内走到约10米，状态仍应为`Chase`；超过12米才回到`Idle`。再从远处走到约10米，状态应保持`Idle`，直到进入8米内。

精确的8米、12米边界已经做过小范围离线检查，实际游玩时不用手工卡到小数点。需要精确摆放时，可在Play中暂停编辑器，调整玩家位置，再恢复播放观察；不要在打开背包造成游戏暂停时期待AI继续切换。

## 6. 交付状态与下一批

2026-10-10：独立Unity引用编译通过；少量可重复离线检查覆盖状态切换、距离边界、玩家引用为空、游戏暂停和输入关闭。检查脚本为`.workbuddy/validation/enemy-ai-a1/CheckEnemyState.ps1`，使用PowerShell 7运行，不代替Unity场景、动画或物理验证。

Unity场景绑定、运行验证与学习确认由用户完成，目前等待反馈。未提交或推送本批代码。

下一批候选是A2：追击状态下实际朝玩家移动，丢失玩家后停止普通移动。开始前再讨论移动方式和停止距离；本批没有提前实现这些功能。
