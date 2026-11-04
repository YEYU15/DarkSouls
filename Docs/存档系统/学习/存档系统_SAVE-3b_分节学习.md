# SAVE-3b：恢复背包数据与装备模型

## 先看本批新增方法的调用关系

```text
SaveGameManager.LoadGame【加载场景并完成初始化、背包恢复后】
→ InventorySave.TryRestore(inventory, data, catalog, out message)
  → ItemCatalog.Find【已有】：把编号找到的物品定义用于库存和装备记录
  → TryResolveBindings：分别转换主栏和随身包
  → InventoryManager.TryRestoreContents：把恢复绑定、库存的方法传给装备辅助类
    → InventoryEquipment.TryRestore
      → InventoryStorage.TryExchangeEquipment【已有】：限制其他库存与装备修改
        → 执行第一个匿名方法
          → WeaponManager.TryRestoreWeapons：准备两只手模型，成功后替换
          → 覆盖七个装备记录
          → 执行管理器传入的restoreContents匿名方法
            → 复制绑定，选择主栏第一个非空位置
            → InventoryStorage.RestoreSlots：替换库存并执行库存变化监听方法
            → 执行当前主栏选择变化监听方法
        → 执行第二个匿名方法
          → NotifyEquipment【已有】：执行武器与装备变化监听方法
```

本批的方法都是普通调用，不是Unity自动执行的回调。TryExchangeEquipment接收到匿名方法时还没有执行它；只有代码走到commitEquipment()和notifyEquipment?.Invoke()时，才分别执行上图中的两个匿名方法。

事件的Invoke执行此前登记的监听方法。恢复流程不重新登记事件；HUD和背包面板沿用原来的订阅。现有LoadGame在场景加载、初始化完成后调用TryRestore，继续游戏、休息与死亡重载共用这条恢复流程。

## 1. TryRestore → Find：先转换文件记录

从[InventorySave.TryRestore](../../../Assets/Scripts/Save/InventorySave.cs)开始读。调用方传入从文件成功读取或休息、死亡时完整采集的SaveData、玩家InventoryManager和ItemCatalog；玩家装备需要先完成原有初始化。

TryRestore先创建临时库存列表，逐格用itemId查找物品。找到后就创建新的InventorySlot，按存档原样复制数量和locked；不调用AddItem，不合并、不重排。数量和锁定顺序由正常库存操作保证，读档不重新检查。

然后创建临时装备字典。Capture已经保存七个位置，读档逐条查找非空编号，再转换为EquipmentData；空编号转换为null，表示读档后该位置为空。装备类型和位置由玩家换装流程保证，读档不重新检查位置数量、枚举、重复位置、重量或兼容资格。ValidEquipment仍是装备辅助类的private方法，只用于初始化和玩家换装。

这个阶段只建立临时数据。编号找不到物品时，方法返回false，message说明编号，玩家库存与装备还没有改变。保留这一判断，是因为修改或删除物品定义后，旧存档确实可能找不到物品，不能直接跳过后覆盖原档。

本入口按项目正常生成的存档恢复，不为手动改写的格子、数量或装备位置逐项返回友好错误。SaveFile仍处理文件读取、JSON解析、版本与主要字段错误；调用方负责在初始装备准备完成后调用，不在本方法重复检查初始化状态。

## 2. TryRestore → TryResolveBindings：转换两栏绑定

接着看[TryResolveBindings](../../../Assets/Scripts/Save/InventorySave.cs)。TryRestore先传入主栏编号数组，再传入随身包编号数组，两个调用共用同一个转换方法。

空编号保留为null；非空编号在ItemCatalog中找不到物品时返回false。绑定时已经限制了消耗品类型，读档不重复检查类型。这里不检查库存数量，因为原素瓶数量用完后，绑定仍需要保留。

成功时out items返回ItemData数组。此时库存列表、装备字典、主栏数组和随身包数组都已准备好，TryRestore才调用管理器提交恢复。

## 3. TryRestoreContents → InventoryEquipment.TryRestore：传入实际恢复动作

继续读[InventoryManager.TryRestoreContents](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)，再读[InventoryEquipment.TryRestore](../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs)。

管理器把四组临时数据传入恢复流程，其中库存和绑定的修改代码写在一个匿名方法里，作为restoreContents交给装备辅助类。传入时不立即修改绑定或库存，装备辅助类要等模型准备成功后才调用它。

装备辅助类先记住旧装备和左右手WeaponData，供稍后的变化通知使用；再复用现有TryExchangeEquipment。传入-1和null表示本次不从库存取出一件装备，也不把旧装备放回库存。这个方法已有的修改限制覆盖恢复和通知过程，不增加另一份标记。

这里不调用玩家的TryEquip或TryUnequip。存档已经分别记录库存和身上装备，直接覆盖这些记录即可；把初始装备再放回库存会多出物品。

## 4. InventoryEquipment.TryRestore → TryRestoreWeapons：两只手先准备好

然后读[WeaponManager.TryRestoreWeapons](../../../Assets/Scripts/Manager/WeaponManager.cs)。左手有装备就用现有WeaponFactory创建左手模型并暂时隐藏，右手同样处理；空手不需要创建模型。

如果左手创建成功、右手创建失败，finally清理左手的新模型。旧模型还没有卸下，玩家仍保持原装备，库存和绑定也还没有修改。

两只手都准备好后，方法才卸下旧模型，通过已有AttachModel把新模型放到挂点，沿用右手盾的对称姿态，再调用已有UpdateHandState恢复单手持握。手部引用和工厂沿用已完成的初始装备准备，不在这里重复检查。

这一方法只替换手部模型，不修改库存或装备字典，也不执行装备事件。防具和护符沿用当前实现，只恢复装备记录，不增加新的外观系统。

## 5. 模型成功 → restoreContents → RestoreSlots：覆盖数据，再刷新界面

回到[InventoryEquipment.TryRestore](../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs)：模型方法返回true后，辅助类覆盖七个装备记录，再执行管理器传入的restoreContents。

此时才进入[InventoryManager.TryRestoreContents里的匿名方法](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)：Array.Copy复制两栏绑定，Array.FindIndex找到主栏第一个非空位置。没有绑定时结果为-1，Math.Max把当前下标设为0，该格仍为空；数量为0的绑定同样可以成为当前道具。

然后调用[InventoryStorage.RestoreSlots](../../../Assets/Scripts/Inventory/Manager/InventoryStorage.cs)，清除原库存列表、AddRange加入从存档转换出的格子，最后执行一次OnInventoryChanged。

这时模型、七个装备记录、绑定、当前选择和库存都已改好。HUD原来的RefreshAll监听库存事件，会重新显示两栏绑定和数量；管理器随后执行OnCurrentQuickbarChanged，装备辅助类最后逐个执行原有武器与装备通知，更新装备区域及负重显示。

恢复没有逐格调用BindQuickbar或BindPouch，也没有逐格发送OnQuickbarChanged；绑定显示由这次库存变化通知刷新。这里只通知界面，不写存档文件。

## 阅读顺序与当前限制

按TryRestore → TryResolveBindings → TryRestoreContents → InventoryEquipment.TryRestore → TryRestoreWeapons阅读，然后回到管理器匿名方法和RestoreSlots。重点分清“把方法传进去”和“实际调用这个方法”。

这些入口只恢复背包，不恢复人物位置、生命或地面掉落。SaveGameManager负责读取、恢复时机及普通自动保存许可；本文方法只负责背包恢复，不需要另外挂组件或配置按钮。

物品编号找不到或模型准备失败会保留原背包；提交后的程序异常、监听方法异常不自动回滚，沿用现有换装约定。这里没有把运行时异常全部转成成功或继续写档。

## 本批验证范围

独立Unity引用编译通过；静态核对编号转换、缺失物品返回、两只手准备和失败清理、数据替换与事件执行顺序，以及文档调用关系。按用户要求删除了读档对正常库存和绑定规则的重复检查。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。
