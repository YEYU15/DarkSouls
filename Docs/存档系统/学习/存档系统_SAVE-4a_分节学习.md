# SAVE-4a：记录场景拾取物

## 先看本批新增方法的调用关系

```text
ActorManager.DoAction【已有，只增加一个调用】
→ AddItem成功
→ inventoryManager.PickupSave.RecordCollected(evt)
  → evt.PickupSaveKey【新增属性】：取得场景路径与固定编号组成的字符串
  → HashSet.Add：记录这个拾取物已经被拾取
→ 原有流程：关闭交互、移出重叠列表、隐藏拾取物

SaveGameManager.CaptureCurrentData【SaveNow、休息与死亡共用】
→ inventory.PickupSave.Capture(data)
  → 把记录复制到data.collectedPickupIds

SaveGameManager.LoadGame【加载场景并完成初始化、背包恢复后】
→ inventory.PickupSave.Restore(data)
  → 读取data.collectedPickupIds
  → 查找已加载场景中的EventCasterManager
  → 对每个Pickup读取PickupSaveKey
  → 编号已记录：关闭交互并隐藏物体
```

ScenePickupSave是普通类，由InventoryManager的PickupSave属性持有，不挂在物体上。三个新增方法都是普通方法，没有Unity生命周期回调，也没有新增事件订阅。RecordCollected已经接到正式拾取流程，Capture和Restore的正式调用方在SAVE-5接入。

## 1. RecordCollected → PickupSaveKey：记录拾取了哪一个位置

先看[ActorManager.DoAction](../../../Assets/Scripts/Manager/ActorManager.cs)中Pickup分支新增的调用，再看[ScenePickupSave.RecordCollected](../../../Assets/Scripts/Save/ScenePickupSave.cs)。原来的AddItem返回0时仍直接结束，不记录、不隐藏；添加成功后才记录编号。

RecordCollected读取[EventCasterManager.PickupSaveKey](../../../Assets/Scripts/Manager/EventCasterManager.cs)。它把scene.path和pickupSaveId用冒号连接，例如当前测试物体得到：

```text
Assets/UnityDefaults/Scenes/SampleScene.unity:upgrade-stone-01
```

这两个编号用途不同：

| 编号 | 说明 |
| --- | --- |
| ItemData.itemId | 这是哪一种物品，例如强化石；多个拾取物可以放同一种物品 |
| pickupSaveId | 这是场景里的哪一个拾取位置；同场景每个位置使用不同编号 |

物体移动或改名后，固定编号保持不变。发布后不随意修改场景路径和这些编号，否则旧存档就无法对应原来的位置。

编号不为空时，RecordCollected把完整字符串加入_collectedIds。HashSet本身不会重复加入同一个字符串，不需要先Contains再Add。

编号为空时，PickupSaveKey返回空字符串，RecordCollected不记录。当前共用Pickup预制体也被玩家丢弃流程复制，所以预制体保持空编号，场景实例才填写固定编号；动态丢弃物留在SAVE-4c单独处理。

记录后DoAction继续执行原来的隐藏流程，没有再次增加物品，也没有在库存事件里写文件。

## 2. Capture：把运行中的记录复制到存档

接着读[ScenePickupSave.Capture](../../../Assets/Scripts/Save/ScenePickupSave.cs)。CaptureCurrentData在完整操作结束后调用它，与库存采集写入同一份SaveData：

```csharp
InventorySave.Capture(inventory, data);
inventory.PickupSave.Capture(data);
```

上面只展示库存与拾取进度采集片段；现有CaptureCurrentData还会采集玩家、宝箱和动态丢弃物。

Capture先清空data.collectedPickupIds，再复制整个HashSet。清空的是本次存档里的旧列表，运行中的记录没有被清空；重复采集不会不断累加相同编号。

这个集合包含先前恢复的其他场景编号。采集时不扫描当前可见物体，所以换场景不会把以前拾取的记录删掉。

## 3. Restore → PickupSaveKey：隐藏已拾取的物体

最后读[ScenePickupSave.Restore](../../../Assets/Scripts/Save/ScenePickupSave.cs)。LoadGame先加载目标场景、完成玩家初始化与背包恢复，再调用这个方法。

Restore先用存档的collectedPickupIds替换运行中的集合，再使用Unity的FindObjectsByType找到已加载场景中的EventCasterManager，包括停用物体。这里扫描一次即可，不增加对象登记、注销或每帧检查。

对每个事件，Restore只处理EventName为Pickup、完整编号存在于集合里的对象。它把Active设为false，阻止交互，再把gameObject隐藏。其他事件、没有记录的拾取物保持原样；不会把原本停用的物体主动显示，也不在这里执行AddItem。

恢复库存已经把拾到的物品还给玩家；恢复场景只让地上的原拾取物消失。两处职责配合，避免读档后再领一遍。

## 当前场景配置

已给[SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity)现有PickUp_Test实例填写pickupSaveId：upgrade-stone-01。[PickUp_Test预制体](../../../Assets/Data/Inventory/PickUp_Test.prefab)本体的编号为空。

以后新增或复制预放置Pickup时，在Hierarchy选中场景实例，找到EventCasterManager的“场景拾取物存档”，给Pickup Save Id填写同场景未使用过的编号。不要把这个编号应用回共用预制体。本批不用新增组件。

## 本批对旧存档检查的审查

目前没有需要继续删除的同类业务复查。InventorySave保留编号找不到时停止恢复；SaveFile保留版本、主要字段、JSON与文件失败处理；武器恢复保留两只手准备失败时清理新模型、保留旧模型。

这些处理都对应实际恢复失败，不重新检查数量、锁定顺序、装备资格或快捷绑定类型。此次只修正了两处SaveFile注释，以及PLAN过时的检查说明，未增加新的内容检查。

## 验证范围与下一步

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

拾取记录已接入自动保存与LoadGame，退出继续、休息及死亡重载会按记录隐藏已拾取物。实际运行范围见阶段任务；宝箱状态学习见[SAVE-4b](存档系统_SAVE-4b_分节学习.md)。
