# SAVE-3a：采集背包存档数据

## 先看本批新增方法的调用关系

源码：[InventorySave.cs](../../../Assets/Scripts/Save/InventorySave.cs)。本批只有一个新增方法：InventorySave.Capture。

```text
后续保存协调脚本【尚未接入】
→ InventorySave.Capture(inventory, data)【本批新增】
  → inventory.GetSlotSnapshot(index)【已有查询】：逐格取得库存副本
  → inventory.GetEquipped(slot)【已有查询】：取得各位置的装备定义
  → inventory.GetQuickbarSlot(index)【已有查询】：取得主栏绑定
  → inventory.GetPouchSlot(index)【已有查询】：取得随身包绑定
  → 把查询结果中的编号、数量等复制到data的对应记录
```

Capture是普通静态方法，不是Unity生命周期回调，也没有登记或执行事件。当前启动游戏、拾取物品或退出Play都不会自动调用它。它也不会调用SaveFile.TrySave；后续保存协调脚本采集完整状态后，再调用文件保存。

## 1. Capture：调用方传入哪个背包、哪份数据

从[Capture入口](../../../Assets/Scripts/Save/InventorySave.cs)开始阅读。inventory代表当前玩家的InventoryManager，data代表这次准备保存的SaveData。后续调用方先正常创建SaveData，在玩家装备初始化完成、一次物品操作结束后调用Capture。

Capture只更新data.inventorySlots、data.equipmentSlots、data.quickbar和data.pouch。它保留同一份data中的玩家、检查点、拾取物、宝箱和地面掉落记录，方便后续批次继续采集。

例如以后保存流程中的调用片段是：

```csharp
SaveData data = new SaveData();
InventorySave.Capture(inventory, data);
// 后续还要采集玩家和场景进度；本批尚未接入完整保存流程。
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

本批独立编译与静态检查结果见[阶段任务](../开发/存档系统_阶段开发任务.md#save-3a交付记录)。没有新增或运行功能测试，没有进入Unity Play，没有读写实际存档文件。

不用挂组件或配置按钮。当前完成了可以被调用的背包采集方法，尚不能退出后恢复游戏；下一小批SAVE-3b再实现数据恢复与手部模型同步。
