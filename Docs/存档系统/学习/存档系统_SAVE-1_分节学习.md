# SAVE-1：存档数据与物品编号查询

## 先看本批新增方法的调用关系

本批只有一个新增普通方法：`ItemCatalog.Find`。SaveData.cs里的类只有字段，没有保存或恢复方法，也没有Unity生命周期回调。

```text
InventorySave.TryRestore与DroppedItemSave.TryRestore【已有恢复入口】
→ ItemCatalog.Find(itemId)【本批新增】
  → 遍历items，返回编号一致的现有ItemData；未找到返回null
```

Find已由库存、装备、快捷绑定及地面丢弃物恢复方法调用。它没有事件注册；启动、加载和保存时机由SaveGameManager安排，本文只展开编号查询。

## 1. ItemCatalog.Find：把编号换回物品定义

源码：[ItemCatalog.cs](../../../Assets/Scripts/Save/ItemCatalog.cs)。

存档里会记录`long_sword_test`这样的字符串，而不是长剑资产的Unity运行时引用。Find接收这个字符串，逐个比较items里的item.itemId；找到后直接返回那份资产。

比如`catalog.Find("long_sword_test")`返回已有LongSword_Test定义。图标、名称、重量、兼容部位及Sword模型资源名都继续从这个定义读取，不复制到存档里。

没有找到时返回null，现有恢复方法负责提示缺少定义并停止必要的恢复。Find自己不清库存、不创建模型、不写文件。

items只配置有效物品，编号非空且唯一。当前只有五件，直接遍历数组即可，不另外建立字典。

## 2. SaveData：文件需要记录哪些数据

源码：[SaveData.cs](../../../Assets/Scripts/Save/SaveData.cs)。这部分没有新增方法调用，按数据所属关系阅读即可。

- `inventorySlots`按真实库存顺序逐格记录编号、数量、锁定状态。两格相同物品仍是两条记录，不先求总量。
- `equipmentSlots`用slot说明哪个部位，itemId说明装什么；身上的装备不重复放进inventorySlots。
- `quickbar`、`pouch`只记录物品编号；主栏五格、随身包六格对应现有配置。数量来自库存，零数量的绑定也能保留。
- 按用户要求不记录主栏当前选中哪格，也不记录单手或双手持握。现有恢复流程默认选主栏第一个已绑定位置，无绑定时显示空格；装备默认单手持握。
- `player`记录正常继续游戏的位置与生命；`checkpoint`记录死亡复活位置。它们用途不同，分别保存。
- `collectedPickupIds`、`openedChestIds`与`activatedLeverIds`分别记录已拾取物、已开奖宝箱和已拉动拉杆；`droppedItems`记录仍在地上的丢弃物。
- `version`记录文件格式版本，目前为1。

`[Serializable]`让Unity序列化工具能够处理这些普通类；写上这个标记不会自动创建文件。现有SaveFile.TrySave负责调用JsonUtility和文件写入方法。

## 3. 地面丢弃物为什么有dropId和itemId

同一种强化石连续丢两次，itemId相同，但场景里是两份独立掉落物。因此itemId表示物品种类，dropId表示某一次丢弃。

拾回一份时只能删除对应dropId记录，不能把全部同种掉落物都移除。scenePath、position和rotation用于重新进入后在原场景原位置生成；登记、拾回移除与恢复生成由SAVE-4c的DroppedItemSave实现，并已接入SaveGameManager。

## 资产配置与查看

资产：[ItemCatalog.asset](../../../Assets/Data/Inventory/ItemCatalog.asset)。

Unity导入后，在Project选中这个资产，Inspector里的Items应有五项：EstusFlask_Test、LongSword_Test、Shield_Test、GateKey_Test、UpgradeStone_Test。新增可保存物品时，也把新资产加入这个数组；同一编号不能对应两份不同定义。

ItemCatalog是ScriptableObject资产，不是需要挂在GameManager上的组件。SaveData是普通类，也不挂在Hierarchy物体上。

## 本批验证范围

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

文件读写、背包采集与恢复、自动保存和继续游戏均已接入。本文只讲数据结构与ItemCatalog.Find；完整协调流程见SAVE-5b、SAVE-5c与SAVE-6b学习文档。
