# SAVE-6b：死亡复活与休息刷新敌人

本批新增三个方法：[Respawn](../../../Assets/Scripts/Save/SaveGameManager.cs:304)、[ReloadCurrentGame](../../../Assets/Scripts/Save/SaveGameManager.cs:338)、[CaptureCurrentData](../../../Assets/Scripts/Save/SaveGameManager.cs:447)，均在SaveGameManager中。已有`RestAtCheckpoint`改为休息后重载场景，已有`LoadGame`复用原恢复流程。

## 1. 新增方法的调用关系

```text
原ActorManager.Die完成玩家死亡处理
→ Respawn【新增普通方法；敌人死亡不调用】
  → CaptureCurrentData【新增；采集当前进度】
  → 把player记录改成复活位置、朝向和满血
  → StartCoroutine(ReloadCurrentGame(true))【新增协程；等待3秒】

原RestAtCheckpoint记录检查点并恢复满血
→ CaptureCurrentData【采集休息时的位置和进度】
→ StartCoroutine(ReloadCurrentGame(false))【不等待死亡动画】

ReloadCurrentGame
→ 保留_reloadData，禁止普通自动采集
→ yield return 原LoadGame(_reloadData)
  → 重载场景，按原顺序恢复玩家与物品
  → 原EnterGame → 原RequestSave

原SaveNow → CaptureCurrentData【把原有五类采集搬到这里共用】
```

`Respawn`和`CaptureCurrentData`是普通方法，调用后同步执行。`StartCoroutine`启动`ReloadCurrentGame`协程；死亡时的等待和场景加载可以跨帧继续。本批没有新增事件或监听，`ActorManager.Die`只增加玩家复活调用。

## 2. Respawn决定在哪里复活

调用关系：原`ActorManager.Die` → `Respawn` → `CaptureCurrentData`、`ReloadCurrentGame(true)`。

`ActorManager.Die`仍先触发死亡动画、关闭输入和镜头、标记`IsDead`，最后只对Player调用`Respawn`。敌人死亡不会让玩家复活。

`Respawn`先采集真实背包和场景进度，再决定复活位置：

```csharp
CheckpointSaveData point = string.IsNullOrEmpty(CurrentData.checkpoint.scenePath)
    ? _sceneSpawnPoint : CurrentData.checkpoint;
```

- 已经休息过：使用最近检查点的场景、位置和朝向。
- 没有休息过：使用当前场景配置的原始玩家出生位置和模型朝向。

`_sceneSpawnPoint`由原`OnSceneLoaded`在恢复退出位置之前记录，因此不会把“上次退出的位置”误当成“初始出生点”。它只在内存中使用，不增加存档字段，也不冒充已经休息过的检查点。

接着，`Respawn`修改`CurrentData.player`的场景、位置、旋转和HP。**这时修改的是复活数据，旧场景里的玩家仍然零血，继续播放死亡动画。** 死亡不会扣物品、解除装备或改变快捷绑定。

## 3. CaptureCurrentData为什么单独提出来

调用关系：`Respawn`、原`RestAtCheckpoint`、原`SaveNow` → `CaptureCurrentData`。

这个方法只执行原来`SaveNow`里的五类采集：

```text
PlayerSave.Capture
InventorySave.Capture
PickupSave.Capture
ChestSave.Capture
DropSave.Capture
```

它不写文件，也不清空真实库存。提取后，休息、死亡和普通保存共用同一段采集代码；死亡后保留的是当前进度，包含还没来得及自动保存的物品操作。

拉杆编号和检查点已经直接写在`CurrentData`中，采集不会覆盖它们。死亡时先采集玩家零血状态，再由`Respawn`把player记录改成满血复活状态，后续保存不会写出零血记录。

## 4. ReloadCurrentGame怎么刷新敌人

调用关系：`Respawn`或原`RestAtCheckpoint` → `ReloadCurrentGame` → 原`LoadGame(data)`。

1. `_reloadData`保留刚准备好的完整记录，`_hasEnteredGame=false`阻止普通保存继续采集旧场景。
2. 死亡时用`WaitForSecondsRealtime(3f)`等待3秒；休息时直接执行后面的加载。
3. 暂停世界、显示原加载界面，再调用已有`LoadGame(_reloadData)`。
4. 原`LoadGame`重新加载场景并恢复库存、装备、玩家、拾取物、宝箱、拉杆和动态丢弃物。
5. 恢复成功后，原`EnterGame`清除`_reloadData`并恢复输入，原`RequestSave`请求自动保存。

`LoadGame`新增可选参数`SaveData data = null`：没有参数时按原规则读文件；休息和死亡传入内存数据时直接恢复它，不读回较早的存档。恢复失败时按钮仍用`_reloadData`重试，并重新加载场景，不在半恢复的场景追加物品。

敌人随场景重新创建，在配置的出生位置满血出现；死亡标记、动画、追击目标和导航状态也从新对象开始。本批没有修改敌人AI代码，也没有新增敌人重生管理器。

场景重载后，已拾取物保持消失，已开奖宝箱与拉杆保持完成，地面丢弃物按记录生成。没有给敌人刷新重新发放这些物品。

## 5. 休息、死亡、继续游戏的位置区别

| 操作 | 玩家恢复位置 | 生命 | 敌人 |
| --- | --- | --- | --- |
| 检查点休息 | 休息时实际站立位置 | 满血 | 出生位置满血重生 |
| 死亡复活 | 最近检查点的RespawnPoint；没有检查点则初始出生点 | 满血 | 出生位置满血重生 |
| 正常退出后继续 | 退出前保存的位置 | 保存的生命值 | 出生位置满血重生 |

死亡后的player记录改为复活位置，复活完成再保存；之后正常行走与退出继续更新player。checkpoint仍保存最近休息位置，不被普通位置保存覆盖。

如果玩家在死亡等待、休息加载或恢复重试期间退出，原`OnApplicationQuit`直接保存`_reloadData`，不采集旧尸体或部分恢复的新玩家。正式写入仍用原`SaveFile.TrySave`的临时文件与备份。恢复完成后的自动保存失败时，沿用已有错误提示与后续重试规则。

本批不补充原素瓶，不新增休息动画或专用死亡界面。重载期间显示的是已有加载界面。

## 6. Unity中的操作

场景沿用S6a配置的`Checkpoint_Test`和`RespawnPoint`，不需要再挂组件。

1. 进入Play，击杀敌人或把敌人引离出生位置；回到`Checkpoint_Test`旁短按E／△休息。玩家应满血、仍在休息时的位置，敌人应在原出生位置满血出现。
2. 休息后离开检查点，让敌人击杀玩家。可以先在Inspector把玩家HP调成1，再挨一次攻击；**直接把HP改成0不会自动调用Die**。
3. 死亡约3秒后应加载场景，玩家在`RespawnPoint`满血出现，镜头、移动、背包和攻击应能继续使用。
4. 核对物品数量、装备和绑定；已拾取物、已开奖宝箱、已拉动拉杆及地面丢弃物应保留原进度。
5. 在死亡等待期间停止Play，再进入并继续，应该恢复到满血复活位置。已有存档的操作会保存实际进度，请按自己的调试安排执行。
6. 若有尚未休息过检查点的存档，再核对死亡回初始出生点；已有检查点的存档无需为了这项检查删除进度。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

## 2026-10-13补充：重编译不能把空引用变成空存档

`_reloadData`只有休息和死亡重载期间才有值，正常游戏中必须为null，退出流程根据这一点选择是否直接保存它。Unity重编译时也会序列化私有字段；普通类内联序列化不保留null，可能恢复出一份默认SaveData，让退出流程误写空记录。

该字段已添加`[SerializeReference, HideInInspector]`：SerializeReference保留null或原有进度对象，HideInInspector不把运行中的整份数据展示在组件配置中。这个属性控制Unity重编译时的字段保存方式，不改变SaveFile的JSON格式。文件入口仍拒绝玩家场景路径为空的记录。

规则依据：[Unity热重载私有字段说明](https://docs.unity3d.com/cn/2021.3/Manual/script-Serialization.html)、[Unity引用与内联序列化规则](https://docs.unity.com/en-us/engine/6000.3/manual/programming-environment/code-reload-serialization/script-serialization/rules)。本次只做静态核对与独立编译，尚未运行热重载复现。
