# SAVE-6a：检查点休息

本文聚焦RestAtCheckpoint和检查点配置，调用说明已同步SAVE-6b之后的当前实现。重载与死亡恢复的新增方法详见[SAVE-6b学习](存档系统_SAVE-6b_分节学习.md)，实际验证范围统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。

## 1. RestAtCheckpoint由谁调用

```text
原InteractionManager.FindHighestPriorityEvent识别Checkpoint事件
→ 原ActorManager.DoAction的Checkpoint分支
  → RestAtCheckpoint(evt.checkpointSpawnPoint)【S6a新增普通方法】
    → 把固定复活场景、位置、朝向写入CurrentData.checkpoint
    → 把玩家HP设为MaxHP
    → CaptureCurrentData【S6b接入；采集休息位置和物品进度】
    → StartCoroutine(ReloadCurrentGame(false))【S6b接入；重载刷新敌人】
      → 原LoadGame恢复本次进度 → EnterGame → RequestSave
```

交互沿用已有OnAction事件，ActorManager普通调用RestAtCheckpoint。StartCoroutine启动协程；本批没有新增事件。当前休息会重载场景，原S6a只登记保存请求的实现已被S6b更新。

## 2. spawnPoint参数指向什么

源码：[EventCasterManager](../../../Assets/Scripts/Manager/EventCasterManager.cs)、[ActorManager](../../../Assets/Scripts/Manager/ActorManager.cs)、[RestAtCheckpoint](../../../Assets/Scripts/Save/SaveGameManager.cs)。

EventCasterManager的checkpointSpawnPoint绑定专用RespawnPoint空物体。ActorManager把这个Transform传给RestAtCheckpoint：

```csharp
SaveGameManager.Instance.RestAtCheckpoint(evt.checkpointSpawnPoint);
```

| 写入字段 | 来源 | 用途 |
| --- | --- | --- |
| checkpoint.scenePath | spawnPoint.gameObject.scene.path | 死亡时加载复活点所在场景 |
| checkpoint.position | spawnPoint.position | 死亡复活后玩家根物体的世界位置 |
| checkpoint.rotation | spawnPoint.rotation | 死亡复活后玩家模型面向的方向 |

移动、旋转RespawnPoint可以调整固定复活位置和朝向，重新休息后记录才更新。它与玩家当时实际站立位置是两份不同的数据。

## 3. RestAtCheckpoint怎么回血和重载

调用关系：ActorManager.DoAction → RestAtCheckpoint → CaptureCurrentData、ReloadCurrentGame(false)。

```csharp
if (!CanSave) return;
CurrentData.checkpoint.scenePath = spawnPoint.gameObject.scene.path;
CurrentData.checkpoint.position = spawnPoint.position;
CurrentData.checkpoint.rotation = spawnPoint.rotation;
_player.stateManager.HP = _player.stateManager.MaxHP;
CaptureCurrentData();
StartCoroutine(ReloadCurrentGame(false));
```

CanSave要求已经进入游戏、初始装备登记成功、玩家HP大于0，菜单、恢复或零血状态不执行普通休息。恢复满血不消耗或补充原素瓶。

CaptureCurrentData采集玩家实际站立位置及全部物品进度。ReloadCurrentGame(false)不等待死亡动画，直接重载当前场景；原LoadGame恢复休息位置与物品记录，新场景中的敌人在出生位置满血重生。恢复成功后请求原自动保存，不等30秒位置间隔。

检查点保持Active，可以重复休息。没有专用休息动画或休息菜单，重载显示已有加载界面；重载与失败处理只需沿S6b文档阅读。

## 4. 检查点、休息和继续游戏的位置

```text
玩家在A检查点附近休息 → checkpoint记录A的RespawnPoint
休息刷新完成          → player恢复休息时实际站立位置
玩家走到B退出         → player更新为B，checkpoint仍是A
正常继续游戏          → 恢复B及保存的生命值
死亡复活              → Respawn读取A，改为满血复活记录并恢复
```

SaveNow通过CaptureCurrentData更新player，保留checkpoint。普通自动保存不会改变固定复活点；死亡后player改为复活状态，之后继续正常更新退出位置。

## 5. 交互选择与场景配置

源码：[InteractionManager](../../../Assets/Scripts/Manager/InteractionManager.cs)。目标优先级依次为处决、开箱、拉杆、检查点、拾取；同类拾取比较距离，其余同类事件沿列表顺序选择。

[SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity)当前配置：

```text
Checkpoint_Test（世界位置-20.92, 0, 10.82）
├─ EventCasterManager：EventName=Checkpoint，Active=true
├─ BoxCollider：IsTrigger=true，Caster层，范围3×2×3
├─ CheckpointMarker：临时方柱，无实体碰撞体
└─ RespawnPoint：已绑定checkpointSpawnPoint
```

RespawnPoint世界位置为（-19.42, 0, 10.82），朝向世界正Z。移动整个检查点时，触发器、标记和RespawnPoint一起移动；标记不阻挡人物。

## 6. 阅读与运行核对

先看RestAtCheckpoint的参数与三个checkpoint赋值，再看回血和S6b增加的两个调用。靠近标记，短按E并松开或短按手柄△，核对满血、敌人重生、物品保留和重复休息。死亡时的目标选择阅读S6b的Respawn。

已确认的用户运行结果、本会话实际Play检查及尚未单独核对的项目，只在阶段任务维护，本文不重复登记进度。
