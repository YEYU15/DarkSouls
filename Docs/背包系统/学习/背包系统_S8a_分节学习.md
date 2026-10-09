# S8a：装备负重、比例和档位显示

本批复用已有装备计重，增加重量上限、比例、四个档位及背包文本。上限按用户确认先设为30，可在Inspector调整。本批不改变跑步或翻滚；实际动作效果留S8b。用户已取消S7c道具动作缓冲，动作期间不能使用的请求继续直接丢弃。

## 1. 新增方法和属性的调用关系

本批只新增一个普通方法`InventoryPanelUI.RefreshEquipLoad`，由已有`RefreshEquipment`调用。管理器新增的两个查询属性按下面的关系读取：

```text
已有InventoryPanelUI.RefreshEquipment
  → 新增RefreshEquipLoad
    → 新增InventoryManager.LoadLevel的get
      → 新增EquipLoadRatio的get
        → 已有EquipWeight：查询七个装备位置的总重量
    → 把总重量、equipLoadMax、百分比和中文档位写入equipLoadText
```

`LoadLevel`和`EquipLoadRatio`看起来像变量，实际是属性：读取时执行`get`里的代码。它们不另存一份重量，也不需要装备变化后手动重算缓存。

已有装备通知的接入位置是：

```text
装备变化后执行已有OnEquipmentChanged
  → 已有HandleEquipmentChanged
    → 已有RefreshEquipment
      → 新增RefreshEquipLoad
```

面板打开或换绑背包时，原流程也会调用`RefreshEquipment`，因此重新打开可以直接看到最新负重。登记`+= HandleEquipmentChanged`不会立即执行刷新；装备提交后执行事件才会调用它。本批没有新增事件监听或每帧刷新。

## 2. 从RefreshEquipLoad读到负重比例

先读[InventoryPanelUI.cs](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs)的`RefreshEquipLoad`，再读[InventoryManager.cs](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)的`equipLoadMax`、`EquipLoadRatio`和`LoadLevel`。

`equipLoadMax`是Inspector可以修改的上限，初始30，`Min(0.01f)`限制Inspector不能填写0或负数。上限用于计算比例，不会阻止玩家装备超重物品。

`EquipLoadRatio = EquipWeight / equipLoadMax`。比例0.5就是50%，界面乘100后显示百分比。已有`EquipWeight`把实际装备记录相加；背包里有多少件物品都不会增加这个总数。

双手持只隐藏左手模型，左手装备记录仍在，因此仍计重。同一种装备分别装在左右手时，是两件实际装备，两边都需要计重；不要按物品定义去重。

## 3. 从比例读到LoadLevel

继续读`LoadLevel`的get，再查看[EquipLoadLevel.cs](../../../Assets/Scripts/Inventory/Data/Equipment/EquipLoadLevel.cs)。这个枚举只给四种计算结果命名，没有另外保存状态。

| 比例范围 | 枚举值 | 显示 |
| --- | --- | --- |
| 小于30% | Light | 轻负重 |
| 达到30%，小于70% | Medium | 中负重 |
| 达到70%，不超过100% | Heavy | 重负重 |
| 超过100% | Overloaded | 超重 |

判断从小到大执行：先判断`< 0.3`，再判断`< 0.7`，最后判断`<= 1`。所以30%属于中档，70%和100%属于重档；空身重量为0，属于轻档。

界面百分比保留一位小数，档位使用没有四舍五入的实际比例判断。非常接近分界时，显示值可能四舍五入到30.0%，实际仍略低于30%；不要拿显示后的数字重新决定档位。

## 4. 从LoadLevel读回界面文本

回到`RefreshEquipLoad`：`switch`只把枚举转换为中文，然后把总重量、上限、百分比和档位一起写进`equipLoadText`。例如总重10、上限30时显示：

```text
装备负重：10 / 30（33.3%，中负重）
```

SampleScene已在InventoryPanel下增加`EquipLoadText`并绑定字段，使用已有中文字体，不接收鼠标射线。原装备操作反馈放在它下面，两段文本分开显示。无需手动创建组件或重新绑定。

没有配置负重文本的旧面板会跳过这项显示；这个判断不影响装备或库存。装备变化仍走原装备事件，库存变化仍只刷新库存列表。

## 5. 在Unity中查看

1. 退出Play，等待Unity导入代码和场景，再进入SampleScene并按Tab打开背包。当前测试剑和测试盾的Weight均为5，初始总重应为10，上限30，显示33.3%和中负重。
2. 卸下一件重量5的装备，显示应立即变为5 / 30、16.7%、轻负重；装备回去后恢复10 / 30。只把装备放在背包里不会计重。
3. 关闭背包，按R切到双手持，再打开背包。左手虽然隐藏，总重仍应为10。增加原素瓶或其他库存数量也不会改变装备负重。
4. 在Play中选中玩家模型上的InventoryManager，把Equip Load Max依次改为40、20、10、9，每次重新打开背包查看：总重10时依次为25%轻档、50%中档、100%重档、约111.1%超重。修改后把上限恢复30；退出Play不会保存运行时修改。

本批只是显示：超重时仍能跑步和翻滚，轻中重档也尚未改变动画，这些属于S8b。不要将界面档位变化作为动作效果已完成的证据。

验证：独立Unity引用编译通过，场景引用与新增中文文本字形已静态核对。没有新增或运行功能测试，没有进入Unity Play；实际布局、穿脱刷新和运行结果等待用户反馈。
