# SAVE-4c：玩家丢弃物的记录与恢复

## 先看本批新增调用关系

### 丢弃与拾回

```text
InventoryManager.CreateDroppedPickup【原方法中新增调用】
→ 原流程生成Pickup、填写物品和数量，物体归属玩家所在场景
→ DropSave.RecordDropped(pickup)
  → 生成dropId，记录场景、物品、数量、位置和旋转
→ 返回原库存流程，扣除丢弃数量

ActorManager.DoAction的Pickup分支【原方法中新增分支】
→ 原有AddItem成功后检查evt.dropId
  → 编号为空：原ScenePickupSave.RecordCollected记录预放置拾取物
  → 编号非空：DropSave.RecordCollected移除这一份动态掉落记录
→ 原流程关闭交互、移出重叠列表、隐藏拾取物
```

### 采集与恢复入口

```text
SaveGameManager.CaptureCurrentData【SaveNow、休息与死亡共用】
→ inventory.DropSave.Capture(data)
  → 用全部未拾回记录替换data.droppedItems

SaveGameManager.LoadGame【加载场景并完成初始化、背包恢复后】
→ inventory.DropSave.TryRestore(inventory, data, catalog, out message)
  → ItemCatalog.Find：先找齐全部掉落记录的物品定义
  → 全部找到后替换内存记录
  → 按玩家当前场景筛选记录
  → 复制现有Pickup预制体，恢复位置、旋转、数量和原dropId
```

DroppedItemSave是普通类，每个InventoryManager通过DropSave属性持有一份。本批新增的RecordDropped、RecordCollected、Capture、TryRestore都是普通方法，没有新增Unity生命周期回调、事件登记或自动文件写入。

## 1. CreateDroppedPickup → RecordDropped：记录这一次丢弃

调用关系：原CreateDroppedPickup完成配置 → DroppedItemSave.RecordDropped。

先看[InventoryManager.CreateDroppedPickup](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)最后新增的调用，再看[DroppedItemSave.RecordDropped](../../../Assets/Scripts/Save/DroppedItemSave.cs)。原来的只检测Ground层、人物前方生成和库存扣量规则保留。

生成的物体通过MoveGameObjectToScene归属玩家所在场景。RecordDropped从实际生成的拾取物读取物品、数量、世界坐标与旋转，并为这一次丢弃生成编号：

```csharp
pickup.dropId = Guid.NewGuid().ToString("N");
```

Guid.NewGuid生成一个唯一标识，ToString("N")把它变成不带连字符的32位字符串。编号不使用物品名称，所以同种物品丢两次也能区分。

例如先丢2瓶、再丢3瓶原素瓶，会留下两份记录，各有自己的dropId、数量和位置。记录不与库存格下标绑定，之后整理库存不会改变地面物品的身份。

[EventCasterManager.dropId](../../../Assets/Scripts/Manager/EventCasterManager.cs)只是运行中的物体字段，使用NonSerialized，不需要在Inspector填写；保存文件里的编号位于DroppedItemSaveData.dropId。预放置Pickup仍使用pickupSaveId，动态掉落保持pickupSaveId为空。

当前共用Pickup预制体没有刚体或移动脚本，地面物品生成后不会移动，因此记录生成时的位置即可。以后增加物理散落时，才需要在采集阶段更新实际位置。

RecordDropped执行时，库存尚未扣量；原TryDrop等待CreateDroppedPickup返回后才扣除。本次方法中不保存文件，现有自动保存通过库存事件登记请求，在整个TryDrop返回后一起采集库存和地面记录。

## 2. 拾回成功 → RecordCollected：移除对应记录

调用关系：原DoAction的AddItem成功 → 按dropId选择记录方法 → DroppedItemSave.RecordCollected。

看[ActorManager.DoAction](../../../Assets/Scripts/Manager/ActorManager.cs)的Pickup分支。AddItem返回0时仍立即结束，地面物体和记录都保留；成功时按编号决定处理哪种拾取物：

```csharp
if (string.IsNullOrEmpty(evt.dropId)) inventoryManager.PickupSave.RecordCollected(evt);
else inventoryManager.DropSave.RecordCollected(evt);
```

两种记录的目的不同：

| 拾取物 | 成功拾取后记录什么 |
| --- | --- |
| 预放置场景物品 | 加入“已经拾取”的编号集合，重新加载后隐藏原物体 |
| 玩家动态丢弃物 | 从“尚未拾回”的掉落列表移除，重新加载后不再生成 |

接着看[DroppedItemSave.RecordCollected](../../../Assets/Scripts/Save/DroppedItemSave.cs)：

```csharp
_drops.RemoveAll(record => record.dropId == pickup.dropId);
```

RemoveAll遍历列表，删除条件为true的记录。这里按dropId删除，其他同种物品的掉落记录保留；它不调用AddItem，因为原拾取流程已经把物品加进背包。当前AddItem成功会加入全部数量，没有部分拾取的规则。

移除记录后，原流程继续关闭事件、移出交互列表并隐藏拾取物。库存变化通知早于这些动作，所以不能在库存通知中间保存文件。

## 3. Capture：保存全部尚未拾回的物品

调用关系：SaveGameManager.CaptureCurrentData → DroppedItemSave.Capture。

看[DroppedItemSave.Capture](../../../Assets/Scripts/Save/DroppedItemSave.cs)。方法先清空SaveData.droppedItems，再AddRange复制全部记录，不扫描当前场景，也不删除其他场景的历史掉落。

运行列表和SaveData列表分别保存自己的成员排列；每份普通记录在创建后只读取，不在采集和恢复过程中修改字段。拾回删除运行列表中的成员，不会同时删除上次SaveData列表中的成员；下次Capture才会替换它。

CaptureCurrentData使用同一份SaveData采集库存和地面状态：

```csharp
InventorySave.Capture(inventory, data);
inventory.PickupSave.Capture(data);
inventory.ChestSave.Capture(data);
inventory.DropSave.Capture(data);
```

这里展示现有CaptureCurrentData中的库存与掉落采集片段，正式自动保存已经接入。Capture不发送事件、不修改库存、不读写文件。

## 4. TryRestore → Find → 生成Pickup

调用关系：SaveGameManager.LoadGame → DroppedItemSave.TryRestore → 复用ItemCatalog.Find与现有Pickup预制体。

看[DroppedItemSave.TryRestore](../../../Assets/Scripts/Save/DroppedItemSave.cs)。调用方先加载目标场景、完成玩家初始化与背包恢复，然后在这个刚加载的场景调用一次；本方法不清理或替换已经存在的动态掉落物，不能在同一场景反复调用来刷新界面。

第一段循环通过catalog查找全部记录的物品定义，暂存在items数组中。物品编号查不到时返回false和原因，尚未替换运行记录或生成地面物体；不静默跳过后覆盖旧存档。

全部找到后，用存档中的完整列表替换_drops。第二段循环只生成与inventory.gameObject.scene.path相同的记录，其他场景的记录仍保留，等以后进入对应场景再应用。

生成时复用inventory.dropPickupPrefab：

1. Instantiate使用记录中的世界位置和旋转，不重新发射找地面的射线。
2. MoveGameObjectToScene让物体属于玩家当前场景。
3. 写回ItemData、数量和存档原dropId，启用交互。

这里不调用RecordDropped，否则会生成新编号并把同一份掉落再登记一次；也不调用AddItem，地面物品仍要由玩家亲自拾取。

TryRestore成功返回true和空message。找不到定义的失败会保留原记录；预制体或生成流程的程序异常沿现有项目约定处理，不承诺整套场景的自动回滚。恢复方法也不会读写文件。

## 配置与验证范围

本批继续使用现有PickUp_Test预制体和InventoryManager.dropPickupPrefab引用，不新增组件，不手动填写dropId，不修改场景、预制体或物品资产。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

丢弃登记、拾回移除、Capture与TryRestore均已接入；当前可以按退出继续、休息和死亡流程核对地面物品位置、数量及拾回后不重复生成。专项运行结果见阶段任务。
