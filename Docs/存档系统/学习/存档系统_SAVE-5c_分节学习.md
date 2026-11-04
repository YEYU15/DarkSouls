# SAVE-5c：自动保存

本批在[SaveGameManager.cs](../../../Assets/Scripts/Save/SaveGameManager.cs)中增加自动保存，复用前面各批的Capture和SaveFile.TrySave。场景引用已经接好，不需要重新挂组件。这里只展开本批新增方法的调用关系。

## 1. 先看新增方法由谁调用

### 库存操作后保存

```text
OnSceneLoaded登记监听（+=，此时没有保存）
  OnInventoryChanged += RequestSave
  OnQuickbarChanged += HandleBindingChanged

玩家完成一次物品操作，原背包代码发送事件（Invoke）
  库存变化 → RequestSave
  主栏或随身包绑定变化 → HandleBindingChanged → RequestSave
    → 只把_saveRequested设为true

Unity每帧回调LateUpdate
  → 发现保存请求，并且CanSave为true、没有保存协程正在等待
  → StartCoroutine(SaveAfterFrame())
    → 显示“正在保存……”
    → yield return null：下一帧从下一行继续，不重新执行方法
    → 再确认CanSave → SaveNow
      → CaptureCurrentData → PlayerSave.Capture
      → InventorySave.Capture
      → PickupSave.Capture
      → ChestSave.Capture
      → DropSave.Capture
      → SaveFile.TrySave
```

普通方法之间用代码调用；LateUpdate是Unity自动调用的方法；SaveAfterFrame是由StartCoroutine启动的协程。两个事件是已有背包事件，本批没有新增事件。

### 定期与退出保存

```text
Unity回调LateUpdate
  → 世界没有暂停，而且位置保存间隔到期
  → SaveAfterFrame → SaveNow（与操作后保存共用）

Unity正常退出应用或停止Play时回调OnApplicationQuit
  → CanSave为true → SaveNow（直接同步保存，不等待下一帧）

OnSceneLoaded更换玩家前，或真正的SaveGameManager销毁时
  → UnsubscribeInventory → 用-=取消旧背包的两个监听
```

首次没有任何存档时，原Start进入新游戏后还会调用一次RequestSave，生成初始存档。正常继续游戏进入后不立即重写文件，等下一次操作、保存间隔或退出。

## 2. 为什么事件里只登记请求

以拾取为例，原有顺序是：

```text
AddItem把物品放入库存
→ AddItem内部发送库存变化事件
→ RequestSave只登记请求
→ AddItem返回
→ ActorManager登记拾取编号或移除动态掉落记录
→ 隐藏地面物体，本次拾取返回
→ 后续保存协程统一采集库存和地面记录
```

如果在库存事件中直接写文件，库存可能已经增加，地面记录却还没有移除。现在事件只标记请求，后面统一采集，保存的是完整操作的结果。宝箱发奖也有相同的先后顺序。

当前拾取等操作都是同步执行的，LateUpdate启动保存协程时，这些操作已经完成。事件中只登记请求、等LateUpdate再处理，已经避免了保存一半结果；协程中的yield return null主要是给画面显示“正在保存……”的机会。

同一帧多次事件只把同一个布尔值设为true，不为每个事件写一次文件。等待期间完成的操作也一起进入这次采集。SaveNow从采集到文件写入都同步执行，中途没有yield。

## 3. 每个新方法做什么

| 方法 | 本批职责 |
| --- | --- |
| [RequestSave](../../../Assets/Scripts/Save/SaveGameManager.cs:281) | 允许保存时登记请求，不采集、不写文件 |
| [HandleBindingChanged](../../../Assets/Scripts/Save/SaveGameManager.cs:378) | 接收带栏位和下标的绑定事件，转交RequestSave；保存仍包含全部数据 |
| [LateUpdate](../../../Assets/Scripts/Save/SaveGameManager.cs:384) | 清除已经到时的成功提示；检查保存请求或30秒间隔，启动保存协程 |
| [SaveAfterFrame](../../../Assets/Scripts/Save/SaveGameManager.cs:408) | 显示提示、等待一帧，再调用SaveNow；成功后提示保留0.75秒，失败显示原因 |
| [SaveNow](../../../Assets/Scripts/Save/SaveGameManager.cs:435) | 清除已有请求，通过CaptureCurrentData调用五类Capture，重设保存时间，然后调用TrySave |
| [OnApplicationQuit](../../../Assets/Scripts/Save/SaveGameManager.cs:457) | 正常退出时SaveNow采集保存；休息或死亡重载期间直接写完整_reloadData |
| [UnsubscribeInventory](../../../Assets/Scripts/Save/SaveGameManager.cs:474) | 更换或销毁协调组件时取消旧背包监听，避免继续引用旧玩家 |

不需要额外监听OnEquipmentChanged：现有换装与卸下会转移库存，已经发送OnInventoryChanged。只切换当前道具或持握方式没有保存需求，这两项本来就不写进存档。

## 4. 时间、暂停与允许保存的条件

SaveGameManager的Inspector里，Position Save Interval默认是30秒，可以调整。这里使用Time.unscaledTime，表示不受时间缩放影响的运行时间。

- 世界运行时，保存间隔到期会更新位置、朝向、生命和物品记录。每次保存尝试都会重新计算下一次时间。
- 背包暂停期间，没有操作就不定期写文件；换装、丢弃、移动、锁定或改变绑定仍会请求保存。yield return null和提示计时在暂停时也会继续。
- 打开、关闭背包本身没有触发保存，存档里也不记录窗口是否打开。
- CanSave需要已经进入游戏、初始装备登记成功，而且玩家HP大于0。初始化、继续菜单、死亡等待、恢复失败与备份确认期间不做普通自动采集，恢复通知不会覆盖原档；重载期间退出则写入事先准备好的完整_reloadData。

SAVE-6b已接死亡恢复：Respawn先采集物品进度，再把player改为满血复活状态，ReloadCurrentGame负责等待和恢复。普通保存不采集零血玩家，重载期间退出使用这份完整复活记录。

## 5. 提示与失败

场景中的ContinueGameCanvas保持启用，下面分成ContinueMenu和SaveStatus。进入游戏只隐藏ContinueMenu，右上角SaveStatus仍然可以显示文字；保存文字不接收鼠标射线，不挡住背包操作。

SaveAfterFrame先显示“正在保存……”，等待一帧让画面有机会绘制，然后同步写文件。成功后文字再保留0.75秒；失败显示具体原因并写Console，不显示成功。失败不会每帧重试，下一次物品操作或保存间隔会再次尝试。

文件替换与备份仍由原SaveFile负责。OnApplicationQuit不等待下一帧；正常游戏中直接采集保存，休息或死亡重载期间直接写已采集的_reloadData；退出写入失败会记Console，但程序已经退出时不能保证错误文字还能绘制出来。强制结束进程或崩溃可能没有退出回调，只能恢复最后一次成功写入的数据。

## 6. 本批阅读顺序与后续运行核对

先读RequestSave与HandleBindingChanged，再读LateUpdate → SaveAfterFrame → SaveNow，最后看OnApplicationQuit和UnsubscribeInventory。前几批的Capture与文件替换算法无需重新展开。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

1. 首次进入后看到保存提示，移动到别处，正常停止Play，再进入并点击继续，观察位置和生命恢复。
2. 在背包中换装、绑定、锁定或移动库存，停止后继续，核对库存顺序、装备模型与绑定。
3. 拾取预放置物品、打开宝箱、丢弃并拾回后分别继续，核对库存与地面记录，不重复增加物品。
4. 核对背包暂停期间的操作保存，以及继续菜单或恢复失败期间不会写入；备份恢复提示需要确认后才进入。

这份操作清单用于理解验证范围，哪些项目已通过、由用户还是本会话验证，统一见[阶段任务的当前进度](../开发/存档系统_阶段开发任务.md#当前进度)。检查点和死亡恢复已由SAVE-6b接入。

## 7. 备份恢复与保存失败的手动核对方法

先停止Play，把存档目录中的save.json与save.json.bak复制到另一个文件夹保留原进度；每项测试结束并停止Play后再还原这两份文件。

- 备份恢复：用记事本把正式save.json改成一段普通文字，保持.bak原样；进入Play点继续，应提示使用备份，确认后恢复较早进度。不要通过改成未知版本来模拟损坏，因为未知版本的规则是停止读取，不尝试旧备份。
- 保存失败：创建准确命名的save.json.tmp文件并在属性中勾选只读；进入Play、继续、打开背包并移动物品，应显示保存失败、Console记录错误、正式档与备份不变。取消临时文件只读，再移动一次，应恢复保存。结束后清理测试创建的临时文件，并还原原进度。

最近一次实际Play检查的记录和截图见阶段任务。该方法不要求更改正式玩法代码。
