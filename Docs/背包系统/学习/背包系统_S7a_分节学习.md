# S7a：绑定主快捷栏和随身包

这一批先做绑定与数量显示。主快捷栏五格、随身包六格都只允许消耗品，这是2026-10-08用户确认的规则。2026-10-09已调整游戏内显示并接入↓轮换；本页学习绑定流程，新增显示方法和轮换关系见[HUD调整分节学习](../../UI系统重构/学习/背包系统_S7a_HUD调整_分节学习.md)。实际使用和动作缓冲仍留S7b、S7c。

## 1. 先看新增方法怎样调用

### 拖入一个消耗品

```text
Unity调用QuickbarSlotUI.OnDrop
  → QuickbarHUD.BindSlot(栏类型, 快捷格下标, 物品定义)
    → InventoryManager.BindQuickbar 或 BindPouch
      → BindConsumableSlot：检查背包已打开、类型和存量，保存物品引用
      → 绑定实际改变后执行OnQuickbarChanged中登记的监听
        → QuickbarHUD.RefreshSlot
          → GetQuickbarSlot 或 GetPouchSlot：查询绑定
          → 已有GetItemCount：查询库存总量
          → QuickbarSlotUI.RenderBinding：显示图标、名称和数量
```

### 右键解除绑定

```text
Unity调用QuickbarSlotUI.OnPointerClick
  → QuickbarHUD.BindSlot(栏类型, 快捷格下标, null)
  → 和上面相同的绑定流程，清空这个绑定后刷新显示
```

### 库存数量改变

```text
已有OnInventoryChanged执行监听
  → QuickbarHUD.RefreshAll
    → RefreshSlot（依次刷新两栏）
      → RenderBinding
```

这里没有调用BindConsumableSlot，所以数量变化不会被当作绑定变化，也不会触发OnQuickbarChanged。

## 2. 从放下物品读到保存绑定

阅读[QuickbarSlotUI.cs](../../../Assets/Scripts/Inventory/UI/QuickbarSlotUI.cs)中的OnDrop，再到[QuickbarHUD.cs](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs)中的BindSlot，最后读[InventoryManager.cs](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)中的BindQuickbar、BindPouch、BindConsumableSlot。

OnDrop拿到玩家拖动的库存格组件InventoryItemDragUI，只读取它保存的Item。快捷位置自己的barType和slotIndex决定绑定到哪一格，不使用库存格的SourceIndex。

例如，库存第十格的原素瓶拖到主快捷栏第二格：传给BindQuickbar的是下标`1`，不是库存下标`9`。保存的是原素瓶定义的引用，不会移动物品、扣除数量或复制一瓶。

两个公开绑定入口都调用BindConsumableSlot。背包关闭、下标越界、物品不是ConsumableData或没有库存时拒绝；传null表示解除绑定。物品已经绑定在该位置时直接返回成功，不重复发送通知。

## 3. 从通知读到画面刷新

新增关系：`RefreshAll → RefreshSlot → RenderBinding`；绑定变化则直接进入RefreshSlot。

QuickbarHUD.OnEnable是Unity启用组件时调用的生命周期方法。它用`+=`登记两个监听，再调用一次RefreshAll显示最新内容；登记监听不会立即执行它。OnDisable用`-=`取消监听。

RefreshSlot先查询绑定，再用已有GetItemCount查询该物品的库存总量。几个位置绑定同一种原素瓶时，它们显示同一个库存总量，各格没有自己的数量。

RenderBinding先调用已有InventorySlotUI.Render(item, 1)显示绑定的图标和名称，再填写真实总量。传入的`1`只用于复用原格子的显示方法，不代表玩家拥有一瓶。这样库存为0时不会触发原格子的清空逻辑：绑定仍在，名称和已配置的图标仍在，角标显示`0`。再次获得原素瓶后，库存事件会自动刷新数量。

每个快捷格的countText必须关联实际的TMP文字组件。QuickbarHUD预制体将顶部的CountText关联到该字段；RenderBinding对已绑定物品始终显示真实数量，包括1，空格则由原Render清空文字。

## 4. 旧拖拽方法的接入变化

原InventoryEquipmentDragUI扩展后改名为InventoryItemDragUI，Item从EquipmentData改为ItemData；原有三个拖拽回调继续创建、移动和清理预览。对应面板方法改名为BeginItemDrag、UpdateItemDrag、CancelItemDrag。

已有InventoryPanelUI.RefreshInventory生成格子时，给装备和消耗品添加InventoryItemDragUI。装备位置继续调用OnItemDroppedToEquip，面板拒绝消耗品；快捷位置调用本批新增的绑定流程，管理器拒绝装备。材料、关键道具及其他物品不添加这个拖拽组件，仍可使用滚动列表。

已装备物品拖回库存的流程仍使用同一个预览；本批没有再加一套拖拽状态或来源核对。

## 5. 场景配置

- 新增[QuickbarHUD.prefab](../../../Assets/Prefabs/QuickbarHUD.prefab)，格子的显示组件和中文字体复用原装备格配置。
- SampleScene的Canvas下配置QuickbarHUD实例，绑定当前玩家的InventoryManager与InputManager。主栏五格和随身包六格位于BindingEditor，只在打开背包时显示。
- 背包面板下边界上移，给屏幕底部的绑定编辑区域留出空间；关闭背包后显示普通十字四格，长按E/△时改为随身包前四格。
- 现有Inventory调试器的Test Item改为EstusFlask_Test，Add Count和Remove Count都设为3，方便检查数量归零与重新获得。不新增启动物品或自动绑定。
- EstusFlask_Test目前没有配置图标，因此用名称和数字检查；配置图标后同样显示。HUD不在每帧轮询库存。

这批修改了场景文件。退出Play后，让Unity重新加载SampleScene，再观察新界面。

## 6. Unity检查步骤

1. 进入Play，确认平时显示普通十字四格；打开背包后展开主栏五格和随身包六格供编辑。
2. 用已有调试器添加三瓶原素瓶，然后把库存中的原素瓶拖到主栏任意格和随身包任意格。两处都应显示三瓶，库存仍是三瓶。
3. 右键其中一个快捷格：只解除该格绑定，另一个绑定和库存数量保持原样。
4. 重新绑定，用调试器扣除三瓶：库存格消失，两栏仍显示原素瓶名称和数字0。再添加三瓶，两处自动恢复为3，不需要重绑。
5. 尝试把库存装备拖到快捷格：应拒绝并显示提示。把原素瓶拖到装备位置也应拒绝；原有换装及两种卸下仍可操作。
6. 关闭背包，确认下方只显示当前主栏道具；长按E/△时显示随身包前四格，松开恢复。按F或随身包方向组合此时不会使用道具，使用功能在S7b接入。

本批只做了独立Unity引用编译和保存配置静态核对，没有新增或运行功能测试，没有进入Play。实际布局、拖拽射线与交互结果等待用户确认。
