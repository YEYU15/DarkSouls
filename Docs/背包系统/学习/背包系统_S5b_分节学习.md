# S5b：场景拾取物加入背包

这批只改三个生产脚本：EventCasterManager配置物品/数量，InteractionManager选择最近有效拾取物，ActorManager添加库存并清理成功对象。没有修改输入代理或库存算法，也没有自动修改场景或创建预制体。

可以先按第4节配置一个测试拾取物，体验功能后，再按第1～3节看代码。开发、离线检查、Unity运行及学习进度统一见[阶段任务§40](../开发/背包系统_阶段开发任务.md#40-s5b场景拾取与成功清理)；当前职责见[背包架构§6.13](../背包系统_脚本架构文档.md#613-s5b场景拾取)。

## 1. 拾取物自己保存什么

看[EventCasterManager新增字段](../../../Assets/Scripts/Manager/EventCasterManager.cs:16)：

- EventName填Pickup：表示这是拾取事件，不是开箱或处决。
- pickupItem：要加入背包的ItemData资产，例如UpgradeStone_Test。
- pickupCount：这次加入几个，例如3；默认1，运行时必须大于0。
- Active：这件场景拾取物是否允许交互，初始为true。

pickupItem只是共享物品定义；玩家持有数量仍在InventoryStorage里。pickupCount表示这一个场景物体提供的数量，不是玩家现有总量。原offset只用于开箱/拉杆，拾取不用配置；独立拾取物也不用手填ActorManager或InteractiveObjectController。

## 2. 范围内多个对象时选谁

看[FindHighestPriorityEvent](../../../Assets/Scripts/Manager/InteractionManager.cs:17)，重点看Pickup分支和最后两个continue判断。

交互优先级仍用数字：处决0、开箱1、拉杆2、拾取3，数字越小越优先。前三类同类仍保留进入列表的顺序；拾取同类比较角色根物体到事件物体的距离平方，更近才替换，相同距离不替换。

例如列表中有“材料A，距离5”和“材料B，距离2”，方法选择B；同时有有效宝箱时，无论材料多近都先选择宝箱。宝箱已经选中但朝向不符，不会改去拾取材料。

选择方法只返回事件，不修改列表或库存。空引用、组件/物体停用、Active=false、物品缺失、编号空白、堆叠上限非正数或数量非正数的拾取事件会被跳过。与现有库存同编号定义冲突的情况，仍由AddItem拒绝，不在这里复制库存校验算法。

## 3. 拾取成功后怎么防止再拿一次

看[ActorManager.DoAction的Pickup分支](../../../Assets/Scripts/Manager/ActorManager.cs:120)。

玩家短按松开E/△ → 原输入代理转发InteractRequest → ActorController分发OnAction → DoAction选择一个目标 → Pickup分支调用InventoryManager.AddItem → InventoryStorage修改唯一库存。

拾取沿用背包打开/开关本帧、攻击及其过渡、Timeline播放的拒绝规则；拾取分支另外检查玩家背包、角色、输入代理可用，以及死亡、外部暂停、Animator Lock。它不播放Timeline、不检查拾取朝向、不移动玩家。

这里有两段处理：

1. 添加前暂时将Active=false。因为AddItem会马上通知库存监听者，这能防止监听者又来领取同一个场景物体。added初始为0；添加返回0或抛异常时，finally恢复Active=true，物体和列表保持不变。
2. 添加成功后保持Active=false，主动从本次重叠列表移除事件，再SetActive(false)隐藏事件物体及子物体，不依赖OnTriggerExit一定发生。AddItem当前成功返回全部加入的数量，失败返回0。

pickupObject和pickupEvents只记住本次物体及列表，避免库存通知改变引用后无法清理。它们是方法内的局部变量，不是新的背包状态。库存事件已经由原Storage发送，不在拾取分支重复通知。

## 4. 你在Unity里配置一个测试拾取物

先退出Play模式，等Unity编译并确认Console没有新的编译错误。本节只配置测试拾取物，不改玩家脚本或已有背包引用。

1. 在Hierarchy空白处Create Empty，命名PickupBeacon_Test。把它放在场景根层级，不作为PlayerHandle、玩家模型、敌人或Canvas的子物体；保持Scale为1。
2. 在该根物体上Add Component → Sphere Collider，勾选Is Trigger；Center先设为0，Radius先设为0.7。只保留这一个拾取触发器，不添加Weapon标签，不需要给拾取物加Rigidbody，玩家已有Rigidbody。
3. 仍在这个根物体上添加EventCasterManager。Event Name填Pickup（注意大小写），Active保持勾选，Pickup Item拖入Project中的Assets/Data/Inventory/UpgradeStone_Test.asset，Pickup Count填3。
4. 在该根物体下创建3D Object → Sphere，命名Visual。Visual的Local Position设为0，Local Scale设为0.3。移除Visual自带的Sphere Collider，它只负责显示；需要检测的Collider在父物体PickupBeacon_Test上。
5. 把PickupBeacon_Test放在玩家附近地面上方约0.5米，保证小球可见、拾取触发范围能碰到玩家Sensor。把这个根物体的Layer设为Caster，不是修改Tag；不用修改玩家Sensor或全局碰撞矩阵。本项目Sensor与Caster允许碰撞，Sensor与Default不允许碰撞，原先建议Default的说明已更正。
6. 将整个PickupBeacon_Test根物体从Hierarchy拖入Assets/Prefabs，保存成PickupBeacon_Test.prefab。场景实例保留，保存场景。不能只把Visual拖成预制体，否则会缺少事件和触发器。

最终关系应为：

```text
PickupBeacon_Test（根物体，Scale=1，Layer=Caster）
├─ Sphere Collider（Is Trigger）
├─ EventCasterManager（Pickup、UpgradeStone_Test、3）
└─ Visual（小球，只显示，不带Collider）
```

Collider与事件组件必须在同一个物体上，因为InteractionManager.OnTriggerEnter用碰撞体所在物体的GetComponents寻找事件。成功时隐藏的也是事件所在物体，所以小球必须放在它下面。

已创建过场景实例和预制体时，两处都检查根物体Layer=Caster并保存，避免只修改当前实例、以后拖入新实例又无法触发检测。2026-10-06用户修改层后已反馈基础拾取正常；完整回归仍按下节逐项确认。

## 5. 先验证这些，再学习代码

1. 进入Play，先打开背包记住材料原数量，随后关闭背包，走近小球。仅靠近不能自动拾取；在范围外短按E/△也不能拾取。
2. 在范围内短按并松开E或手柄△，小球应消失。再打开背包，材料数量应增加3；已有同种物品会堆叠，没有则新建格子。拾取时面板隐藏，下次打开才读取最新库存，不需要调用RefreshInventory。
3. 回到原位置再交互，不能重复得到已经拾取的那3个材料。结束Play再进入，小球和测试前库存应恢复，这是运行时状态没有存档，不是重复拾取漏洞。
4. 在编辑模式复制两个拾取实例，使它们都进入Sensor范围、距离不同；每次新的短按松开只拾取最近一个。长按E/△超过0.3秒再松开，不能顺便拾取；进入随身包模式也不表示真实道具使用已实现。
5. 保留一个拾取物，在打开背包、攻击或攻击过渡期间交互，拾取物不应消失；关闭背包/攻击结束后，用新的短按交互再拾取。条件允许时再回归处决、开箱和拉杆，确认优先级与原成功流程不变。

同一次Play中拾取后重新启用物体，但Active仍为false时，它仍不能拾取。不要把“隐藏物体”和“事件允许执行”混为一谈，也不要手动将Active恢复为true来测试同一次拾取防重复。

独立Unity程序集引用编译、67项S5b专项离线检查及已有回归通过。离线检查显式调用Trigger回调和实际输入脚本，不代表Unity原生碰撞、销毁对象、场景配置、实体键盘/手柄或Player Build已经验证。这批不做发光特效、拾取提示弹窗、敌人掉落、随机掉落、宝箱奖励或S6装备。
