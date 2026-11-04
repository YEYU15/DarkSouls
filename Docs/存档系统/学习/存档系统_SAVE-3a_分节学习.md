# SAVE-3a：采集背包存档数据

## 先看本批新增方法的调用关系

源码：[InventorySave.cs](../../../Assets/Scripts/Save/InventorySave.cs)。本批只有一个新增方法：InventorySave.Capture。

```text
SaveGameManager.CaptureCurrentData【SaveNow、休息与死亡共用】
→ InventorySave.Capture(inventory, data)【本批新增】
  → inventory.GetSlotSnapshot(index)【已有查询】：逐格取得库存副本
  → inventory.GetEquipped(slot)【已有查询】：取得各位置的装备定义
  → inventory.GetQuickbarSlot(index)【已有查询】：取得主栏绑定
  → inventory.GetPouchSlot(index)【已有查询】：取得随身包绑定
  → 把查询结果中的编号、数量等复制到data的对应记录
```

Capture是普通静态方法，不是Unity生命周期回调，也没有登记或执行事件。现有自动保存、休息和死亡流程通过CaptureCurrentData调用它。Capture本身不调用SaveFile.TrySave，文件写入仍由SaveGameManager安排。

## 1. Capture：调用方传入哪个背包、哪份数据

从[Capture入口](../../../Assets/Scripts/Save/InventorySave.cs)开始阅读。inventory代表当前玩家的InventoryManager，data代表这次准备保存的SaveData。SaveGameManager先创建或读取SaveData，在玩家装备初始化完成、一次物品操作结束后调用Capture。

Capture只更新data.inventorySlots、data.equipmentSlots、data.quickbar和data.pouch。它保留同一份data中的玩家、检查点、拾取物、宝箱和地面掉落记录，供同一次CaptureCurrentData继续采集其他数据。

以下仅展示背包采集片段，完整五类采集在CaptureCurrentData中执行：

```csharp
SaveData data = new SaveData();
InventorySave.Capture(inventory, data);
// 完整保存还会采集玩家与场景进度，不能把只有背包的片段直接写入文件。
```

## 2. Capture → GetSlotSnapshot：库存逐格复制

继续看[Capture的库存循环](../../../Assets/Scripts/Save/InventorySave.cs)，经过已有GetSlotSnapshot查询，不需要重新研究库存增删方法。

Capture先清空data.inventorySlots中的旧采集结果，然后按真实库存下标从0开始查询。每查到一个格子，就创建一份InventorySlotSaveData，复制itemId、count和locked。

这里复制的是格子的排列顺序。两个格子即使放同一种原素瓶，也分别记录，不合并；锁定物品原来排在哪里，记录中仍排在哪里。清空的是存档列表，真实库存没有被清空。

snapshot.item仍是现有ItemData资产，但存档记录只取它的itemId字符串。因此以后玩家继续增减物品或整理库存，不会修改这次已复制的数量和顺序。再次调用Capture时才重新采集。

## 3. Capture → GetEquipped：七个装备位置分别记录

再看[Capture的装备循环](../../../Assets/Scripts/Save/InventorySave.cs)。Enum.GetValues取得EquipSlotType声明的七个位置，Capture逐个调用已有GetEquipped。

有装备时复制物品编号，空位置写string.Empty。每条记录还保存slot，所以恢复时能知道它属于左手、右手、头部或其他位置。

装备记录与库存记录分开采集。已经穿戴的装备原本就不在真实库存中，Capture不会再把它添加到inventorySlots；也不查询或保存人物手里的模型。

## 4. Capture → 两栏查询：只记录绑定

最后看[Capture的两个绑定循环](../../../Assets/Scripts/Save/InventorySave.cs)。主栏五个位置调用GetQuickbarSlot，随身包六个位置调用GetPouchSlot，查询结果依次写进对应数组。

- 位置没有绑定物品：写空字符串，保留这个空位置。
- 位置有绑定物品：写itemId，即使库存数量已经为0也保留绑定。
- 同一种原素瓶绑定在多个位置：每个位置都写该编号；数量只在inventorySlots中记录，不重复计算。

Capture不调用GetItemCount，也不记录CurrentQuickbarIndex或双手持状态。恢复默认选择和持握方式在SAVE-3b处理。

## 阅读顺序与本批验证范围

只需要读InventorySave.Capture，依次看库存循环、装备循环、主栏循环和随身包循环。已有查询方法只负责返回当前数据，本批没有改变它们。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

InventorySave不挂组件；采集已由SaveGameManager调用，退出继续、休息与死亡恢复沿用SAVE-3b的背包恢复方法。对应学习见[SAVE-3b](存档系统_SAVE-3b_分节学习.md)。
