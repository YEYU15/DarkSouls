# S7a界面调整：四向显示、长按随身包与道具轮换

> 本文记录原批次的实现、场景和验证。当前按键、布局及调用关系见[UI 架构](../UI系统_脚本架构文档.md)。当前验证状态见[UI 阶段任务](../开发/UI系统_阶段开发任务.md)。

> 2026-10-10版本说明：本篇保留该批次交付时的讲解。玩家的ProcessInventoryInput、UpdateCombatActions、UpdateLockOn及背包开合、使用守卫现在位于PlayerController；ActorController保留共用运动、动画回调和公共virtual入口。原玩法规则不变，旧源码行号可能已移动，当前阅读位置见[控制器拆分第一批](../../敌人AI系统/第一批/学习/角色控制器_拆分第一批_分节学习.md)。

本批按原键位方案修正HUD。主栏仍保存五个消耗品绑定，随身包仍保存六个绑定；平时只显示四向装备和当前道具，长按E/△显示随身包前四格，打开背包才展开全部绑定供编辑。实际使用、左右手多武器轮换和法术系统尚未接入。

## 1. 新增方法的调用关系

### 普通↓轮换当前道具

```text
已有ActorController.ProcessInventoryInput读到CycleQuickbar请求
  → InventoryManager.CycleQuickbar
    → 更新CurrentQuickbarIndex
    → 执行OnCurrentQuickbarChanged的监听方法
      → QuickbarHUD.RefreshCurrentItem
        → 已有QuickbarSlotUI.RenderBinding显示当前物品和数量
```

### 长按与背包开合改变显示区域

```text
已有输入代理复制PouchMode，背包管理器更新IsOpen
Unity调用QuickbarHUD.LateUpdate
  → QuickbarHUD.RefreshVisibility
    → 显示绑定编辑区域、普通四向区域或随身包四向区域
```

### 换装后显示左右手

```text
已有OnEquipmentChanged执行监听方法
  → QuickbarHUD.RefreshHands
    → 已有GetEquipped读取左右手装备，再交给InventorySlotUI.Render
```

已有HUD.OnEnable现在登记选择事件和装备事件，并直接刷新一次初始显示；OnDisable取消这些登记。`+=`只登记方法，只有事件Invoke时才会调用登记的方法。

## 2. 从CycleQuickbar读到RefreshCurrentItem

先读[InventoryManager.cs](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)的CycleQuickbar，再读[QuickbarHUD.cs](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs)的RefreshCurrentItem。

CurrentQuickbarIndex是主栏内的下标，不是库存下标。CycleQuickbar从下一个位置开始，最多查看其他四格；未绑定时继续查看下一格，找到绑定后保存下标并通知HUD。走过最后一格后回到第一格；没有其他绑定时不改变选择，也不发送选择变化事件。

这里仅判断有没有绑定，不按库存数量跳过，所以数量为0的原素瓶仍能选中。只有一格有绑定时，轮换后仍选中这一格。方法不调用Use，也不扣除物品。

RefreshCurrentItem根据CurrentQuickbarIndex查询物品，再查询库存总量，更新普通四向区域下方的名称、数量和“道具1/5”等编号。编号方便分辨当前显示的是哪个绑定位置；五个绑定位置不会同时出现在普通游戏画面中。

已有方法的接入位置：

- ActorController.ProcessInventoryInput在背包开合、双手持判断之后处理↓，沿用同一份快照。背包打开、输入禁用或死亡时不轮换。
- BindConsumableSlot保存主栏绑定后，如果当前选择没有绑定，就调用CycleQuickbar。因此首次绑定到第三格时，HUD会自动显示第三格；解除当前绑定后，也会选择其他已有绑定。
- QuickbarHUD.RefreshSlot刷新当前主栏绑定时调用RefreshCurrentItem；刷新随身包前四格时，也更新长按区域的对应视图。库存变化仍通过已有RefreshAll进入这条显示流程。

## 3. 从LateUpdate读到RefreshVisibility

阅读[QuickbarHUD.cs](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs)的LateUpdate和RefreshVisibility。

HUD只读取两个已经存在的状态：inventory.IsOpen表示背包是否打开，input.PouchMode表示输入代理是否已经确认长按。HUD不再读取E或三角键，不再计算0.3秒，也不领取第二份快照。

| 条件 | 显示区域 | 内容 |
| --- | --- | --- |
| 背包打开 | bindingEditor | 主栏五格、随身包六格，允许拖入绑定和右键解绑 |
| 背包关闭，PouchMode为false | gameplayDisplay | 上方法术占位、左手、右手、下方当前道具 |
| 背包关闭，PouchMode为true | pouchDisplay | 随身包上1、下2、左3、右4 |

DefaultExecutionOrder(100)让HUD的LateUpdate晚于现有InputManager的LateUpdate，因此HUD能读到本帧已经复制的长按状态。这里只切换三个物体的显示，物品和数量继续由事件刷新。

## 4. 从装备事件读到RefreshHands

阅读[QuickbarHUD.cs](../../../Assets/Scripts/Inventory/UI/QuickbarHUD.cs)的RefreshHands。

已有装备事件传入位置、旧装备和新装备；这个方法接收相同参数，然后重新读取左右手的真实装备记录并刷新显示。HUD启用时也直接调用一次，初始装备登记完成后，原装备事件会再次通知HUD。

左右手视图只显示已有装备，不承担换装、卸下或多件武器轮换。法术位置目前显示“空”，没有新增法术定义或切换逻辑。

## 5. 场景配置和查看方式

- [QuickbarHUD.prefab](../../../Assets/Prefabs/QuickbarHUD.prefab)根物体保持启用，三个子区域由RefreshVisibility选择显示。
- BindingEditor保存原十一格编辑视图；GameplayDisplay保存普通四格；PouchDisplay保存前四个随身包位置，按上、下、左、右排列。
- 普通区域和长按区域的图片关闭RaycastTarget，鼠标编辑只在背包内的绑定区域进行。
- SampleScene为HUD关联当前玩家InputManager，原InventoryManager引用保留。法术空位的未配置图片已关闭，避免显示白色方块。

退出Play，等待Unity导入完成并重新加载SampleScene，再进入Play查看：

1. 平时只显示十字四格，左右手名称与当前装备一致，法术位置为空。
2. 打开背包，用已有调试器添加原素瓶，把它分别绑定到主栏第1格和第3格，再绑定到随身包上1、下2。
3. 关闭背包，按↓，下方道具编号应在1/5与3/5之间轮换，跳过空格；数量不减少。
4. 长按E或△超过0.3秒，应显示随身包前四格；松开恢复普通四格。普通状态不显示完整的六格随身包。
5. 用已有调试器扣除原素瓶后，绑定及当前选择保留并显示0；重新获得后数量自动更新。换装后关闭背包，左右手HUD应同步改变。

本批独立Unity引用编译通过，保存配置及新增标签字形已静态核对。没有新增或运行功能测试，没有进入Unity Play；实际布局、长按和手柄操作待用户确认。F/□和随身包方向键的实际使用仍在后续S7b接入。
