# SAVE-4b：宝箱打开状态

## 先看本批新增调用关系

### 开箱奖励成功后记录

```text
DirectorManager.PlayTimeline的交互物体重载【原方法中新增赋值】
→ 把当前宝箱的EventCasterManager写入奖励片段的template.rewardChest

Unity创建片段时调用StabPlayableClip.CreatePlayable【原回调中新增复制】
→ clone.rewardChest = template.rewardChest

Unity执行StabPlayableBehaviour.OnBehaviourPause【沿用原奖励回调】
→ 原有AddItem发奖，返回实际加入数量
→ 加入数量大于0：inventory.ChestSave.RecordOpened(rewardChest)【新增调用】
  → EventCasterManager.ChestSaveKey【新增属性】
  → 把包含场景路径的宝箱编号加入集合
```

### 采集与恢复入口

```text
SaveGameManager.CaptureCurrentData【SaveNow、休息与死亡共用】
→ inventory.ChestSave.Capture(data)
  → 把全部已打开编号复制到data.openedChestIds

SaveGameManager.LoadGame【加载场景并完成初始化、背包恢复后】
→ inventory.ChestSave.Restore(data)
  → 从data.openedChestIds恢复集合
  → 扫描已加载场景的OpenBox事件，按ChestSaveKey匹配
  → 对已记录宝箱设置Active = false
  → InteractiveObjectController.RestoreOpenedChest()
    → Animator直接显示Base Layer.Open，不播放Timeline、不发奖
```

SceneChestSave是普通类，每个InventoryManager通过ChestSave属性持有一份。RecordOpened、Capture、Restore和RestoreOpenedChest都是普通方法，需要调用方明确调用；CreatePlayable、OnBehaviourPause是Unity的Playable回调。本批没有新增Start、Update、事件订阅或文件保存回调。

## 1. 先把这次打开的宝箱交给奖励回调

调用关系：DirectorManager中的赋值 → CreatePlayable中的复制 → 奖励回调读取rewardChest。

先看[DirectorManager.PlayTimeline](../../../Assets/Scripts/Manager/DirectorManager.cs)的`InteractiveObjectController victim`重载，在`Player Script`中找到`if (stabPlayableClip.isRewardClip)`。

victim就是玩家这次打开的宝箱控制器。新增的一行从它的子物体取得EventCasterManager，写入该奖励片段的行为模板：

```csharp
stabPlayableBehaviour.rewardChest = victim.GetComponentInChildren<EventCasterManager>();
```

DirectorManager原本就会实例化OpenBox Timeline，所以赋值作用于本次播放的副本，不会把场景宝箱写回原Timeline资产。当前宝箱的Caster子物体只有一个OpenBox事件。

再看[StabPlayableBehaviour.rewardChest](../../../Assets/Scripts/Timeline/StabPlayable/StabPlayableBehaviour.cs)和[StabPlayableClip.CreatePlayable](../../../Assets/Scripts/Timeline/StabPlayable/StabPlayableClip.cs)。rewardChest使用`[NonSerialized]`，不保存到模板资产，因此CreatePlayable显式把模板中的引用交给本次播放的行为：

```csharp
clone.rewardChest = template.rewardChest;
```

这一步只传递“奖励属于哪个宝箱”，没有发奖或写入存档。

## 2. 奖励加入库存 → RecordOpened → ChestSaveKey

调用关系：OnBehaviourPause中的AddItem成功 → SceneChestSave.RecordOpened → EventCasterManager.ChestSaveKey。

看[StabPlayableBehaviour.OnBehaviourPause](../../../Assets/Scripts/Timeline/StabPlayable/StabPlayableBehaviour.cs)的原奖励分支。本批把AddItem返回值保存为added，只有数量大于0才记录宝箱：

```csharp
int added = actorManager.inventoryManager.AddItem(rewardItem, rewardCount);
_rewarded = true;
if (added > 0) actorManager.inventoryManager.ChestSave.RecordOpened(rewardChest);
```

原有`_rewarded`仍负责避免同一次播放重复发奖。当前AddItem成功返回完整数量，失败返回0；失败时不记录已打开编号，避免恢复时把没有拿到奖励的宝箱也判成已领取。

接着看[SceneChestSave.RecordOpened](../../../Assets/Scripts/Save/SceneChestSave.cs)。方法读取[EventCasterManager.ChestSaveKey](../../../Assets/Scripts/Manager/EventCasterManager.cs)，编号非空就加入HashSet。同一个宝箱不会重复记录，其他场景的历史编号也保留在同一集合中。

```text
Assets/UnityDefaults/Scenes/SampleScene.unity:treasure-box-01
```

chestSaveId辨认某一个宝箱，itemId辨认奖励的物品种类。两个宝箱可以给相同原素瓶，但必须使用不同chestSaveId。编号为空的宝箱不参与存档。

AddItem发送库存通知时，RecordOpened尚未执行。现有自动保存在本次奖励与宝箱记录全部完成后采集，不能在AddItem的库存通知里立即保存。

本批沿用现有OnBehaviourPause发奖规则，没有增加自然结束判定或改写Timeline的暂停、停止行为。此前奖励回调的运行验证范围仍按背包阶段记录处理。

## 3. Capture：复制宝箱编号

调用关系：SaveGameManager.CaptureCurrentData → SceneChestSave.Capture。

看[SceneChestSave.Capture](../../../Assets/Scripts/Save/SceneChestSave.cs)。方法先清空data.openedChestIds，再复制整个集合；清空的是本次SaveData中的旧列表，不清空运行中的宝箱记录。

CaptureCurrentData在同一次操作完成后，把库存奖励与宝箱状态采集到同一个SaveData：

```csharp
InventorySave.Capture(inventory, data);
inventory.PickupSave.Capture(data);
inventory.ChestSave.Capture(data);
```

这里展示现有CaptureCurrentData中的部分调用，完整方法还包含玩家及其他场景进度。Capture不修改真实库存、不扫描场景、不发送事件、不写文件。

## 4. Restore → RestoreOpenedChest：恢复外观与交互状态

调用关系：SaveGameManager.LoadGame → SceneChestSave.Restore → InteractiveObjectController.RestoreOpenedChest。

看[SceneChestSave.Restore](../../../Assets/Scripts/Save/SceneChestSave.cs)。调用方先加载场景、完成玩家初始化与背包恢复；Restore再导入全部宝箱编号，扫描当前已加载场景的EventCasterManager，包含停用物体。

只处理EventName为OpenBox且编号已记录的宝箱：

- 设置事件Active为false，原交互管理器会跳过这个事件，玩家不能再次开箱。
- 调用宝箱父物体的RestoreOpenedChest，直接显示打开外观。
- 未记录的宝箱保持场景初始状态，不主动关闭已经打开的物体，也不重新发放任何物品。

最后看[InteractiveObjectController.RestoreOpenedChest](../../../Assets/Scripts/Controller/InteractiveObjectController.cs)：

```csharp
animator.SetBool("Lock", false);
animator.Play("Base Layer.Open", 0, 1f);
animator.Update(0f);
```

现有[TreasureBox.controller](../../../Assets/Art/Animator/TreasureBox.controller)的Open状态已经引用boxOpened动画。Play把Animator放到该状态末尾，Update(0f)立刻计算外观。这里没有调用DirectorManager，也没有运行奖励片段，因此不会重复触发AddItem。

玩家之前获得的奖励由InventorySave恢复；SceneChestSave只恢复宝箱外观与能否交互。Restore不会自行加载场景，后续进入其他场景仍需由协调入口应用记录。

## 场景配置

已给[SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity)的`TreasureBoxHandle/Caster`填写chestSaveId：`treasure-box-01`。现有Animator和控制器引用保持原配置，不需要新增组件。

以后新增或复制宝箱时，在该宝箱的OpenBox事件组件中填写同场景唯一的Chest Save Id。不要把两个场景实例配置成同一个编号；发布后保持编号和场景路径稳定。普通Pickup、拉杆、处决事件不用填写。

## 验证范围与下一步

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

奖励入库记录、Capture与Restore均已接入玩法及SaveGameManager。已开奖宝箱恢复外观并关闭交互，奖励物品由InventorySave恢复；实际运行范围统一见阶段任务。

相关学习：[SAVE-4c：玩家动态丢弃物的记录与恢复](存档系统_SAVE-4c_分节学习.md)。
