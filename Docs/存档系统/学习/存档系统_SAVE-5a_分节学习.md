# SAVE-5a：玩家状态采集与恢复

## 先看本批新增方法的调用关系

```text
SaveGameManager.CaptureCurrentData【普通保存、休息与死亡共用】
→ PlayerSave.Capture(player, data)
  → 从玩家读取场景路径、根物体位置、模型旋转、HP
  → 写入data.player

SaveGameManager.LoadGame【继续、休息与死亡恢复共用】
→ 先加载data.player.scenePath对应场景
→ 等玩家初始化完成，包括StateManager.Start和初始装备准备
→ 原InventorySave.TryRestore成功后
→ PlayerSave.Restore(player, data)
  → 设置玩家刚体位置，清除刚体速度
  → 设置PlayerModel世界旋转和StateManager.HP
```

本批只新增[PlayerSave.cs](../../../Assets/Scripts/Save/PlayerSave.cs)中的两个普通静态方法。Capture与Restore分别由保存和继续游戏入口调用，两个方法互不调用。它们不是Unity回调，没有新增事件登记，也不会自动保存文件。

## 1. 保存协调入口 → Capture：读取当前玩家状态

调用关系：SaveGameManager.CaptureCurrentData → PlayerSave.Capture。

阅读[PlayerSave.Capture](../../../Assets/Scripts/Save/PlayerSave.cs)。player是玩家根物体上的ActorManager，data是调用方准备的SaveData；方法只更新data.player，保留已有的库存、装备与场景进度记录。

| 存档字段 | 从哪里读取 | 含义 |
| --- | --- | --- |
| scenePath | player.gameObject.scene.path | 玩家所在场景的资源路径，LoadGame据此加载场景 |
| position | player.transform.position | 整个角色根物体的世界位置 |
| rotation | player.actorController.PlayerModel.transform.rotation | 人物模型实际面向的世界方向 |
| hp | player.stateManager.HP | 当前生命值 |

位置和朝向来自不同物体：角色的移动由根物体上的Rigidbody执行，PlayerModel会独立转向，所以不能用根物体的旋转代替模型朝向。

Capture只是读取并复制这四项数据，不移动玩家、不修改生命值，也不调用SaveFile。最大生命值仍由StateManager.MaxHP配置，不复制到存档。速度、动画进度、当前主栏下标和持握方式也不保存。

## 2. 继续游戏入口 → Restore：把记录写回新场景的玩家

调用关系：LoadGame完成场景加载和初始化 → 原背包恢复成功 → PlayerSave.Restore。

阅读[PlayerSave.Restore](../../../Assets/Scripts/Save/PlayerSave.cs)。方法接收已经读取的同一份SaveData，不在方法内部加载场景或读取文件。scenePath由LoadGame使用。

### 为什么必须等初始化完成

[StateManager.Start](../../../Assets/Scripts/Manager/StateManager.cs)是Unity生命周期回调，会执行`HP = MaxHP`。如果Restore先恢复HP，Start随后执行，保存的生命值就会被满血覆盖。

因此LoadGame在加载完成后再等一帧，让当前同步Start执行完再调用Restore。这里由调用方安排执行顺序，不在Restore重复判断初始化状态。

### 方法中的执行顺序

1. 取得玩家根物体上的Rigidbody，把body.position设为记录中的世界位置。现有ActorController.FixedUpdate使用这个刚体移动角色，因此恢复也直接设置刚体位置。
2. 把刚体的linearVelocity和angularVelocity设为零。场景加载到恢复之间可能已经发生下落，继续游戏时不延续这段速度。
3. 把PlayerModel.transform.rotation设为记录中的世界旋转，恢复人物朝向。
4. 把StateManager.HP设为记录中的hp，MaxHP保持角色配置。

本方法面向刚加载并初始化完成的玩家，不用于在战斗过程中反复倒回位置；它不恢复攻击、死亡动画或输入请求。死亡转到检查点由SAVE-6b的Respawn与ReloadCurrentGame负责，PlayerSave.Restore复用相同的字段写回过程。

## 配置与验证范围

PlayerSave是静态普通类，不挂组件，不需要修改场景或Inspector。现有玩家根物体已经有ActorManager与Rigidbody，ActorManager已经关联角色控制器和StateManager。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

正式继续、自动保存和检查点恢复已经接入；启动与恢复顺序见[SAVE-5b](存档系统_SAVE-5b_分节学习.md)，死亡与休息见[SAVE-6b](存档系统_SAVE-6b_分节学习.md)。
