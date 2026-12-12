# S6c：切换右手武器的单手或双手持

> 2026-10-10版本说明：本篇保留该批次交付时的讲解。玩家的ProcessInventoryInput、UpdateCombatActions、UpdateLockOn及背包开合、使用守卫现在位于PlayerController；ActorController保留共用运动、动画回调和公共virtual入口。原玩法规则不变，旧源码行号可能已移动，当前阅读位置见[控制器拆分第一批](../../敌人AI系统/第一批/学习/角色控制器_拆分第一批_分节学习.md)。

背包关闭、角色处于正常地面状态时，按R或按住△后新按R1，切换右手武器的单手或双手持。右手为空或拿盾牌时不切换。左手原装备始终保留在装备记录中，双手持时只隐藏、停用，恢复单手时重新显示。

## 本批新增方法的调用关系

本批新增两个同名入口：InventoryManager.ToggleTwoHand负责转交，InventoryEquipment.ToggleTwoHand负责检查并切换。已有方法的新增调用位置如下，不展开旧输入采集和库存流程：

```text
已有ActorController.ProcessInventoryInput(out twoHandRequested)
  → 先处理背包开合
  → 快照包含ToggleTwoHand时：本帧twoHandRequested=true
      → 新增InventoryManager.ToggleTwoHand()
          → 新增InventoryEquipment.ToggleTwoHand()
              → 已有CanOpenInventory()：复用正常地面及角色状态限制
              → 查询右手是否为武器
              → 修改后的WeaponManager.ChangeDualHands(!IsTwoHanded)
                  → 隐藏或恢复左手挂点
                  → 已有ActorManager.ChangeDualHands：切换动画控制器
                  → 关闭伤害、防御及弹反，更新左手是否可用盾牌动作
```

这些箭头都是普通方法调用，不是事件登记。本批没有新增事件。切换持握不改变库存数量或装备定义，因此不发送库存、装备或武器数据变化事件。

## 第1节：角色控制器从同一批快照接入切换请求

调用关系：`ProcessInventoryInput → InventoryManager.ToggleTwoHand → InventoryEquipment.ToggleTwoHand`。

源码：[ActorController.ProcessInventoryInput](../../../Assets/Scripts/Controller/ActorController.cs:136)、[InventoryManager.ToggleTwoHand](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs:191)。

ProcessInventoryInput仍然每帧只领取一次快照。它先检查CloseInventory和OpenInventory，之后才检查ToggleTwoHand；不会为切换持握再领取第二次快照。

方法新增out参数twoHandRequested，表示本帧是否处理了切换请求。它是本帧局部变量，不保存当前持握状态，也不缓存失败请求。请求成功或失败时都会设为true，防止同帧又执行轻攻击、弹反或交互。

已有Update把这个值传给UpdateCombatActions的同名参数twoHandRequested，并在交互判断中使用它。本帧处理了持握切换请求时，角色控制器跳过轻攻击和扳机动作；跳跃、翻滚、移动和转向仍沿原流程执行。切换时如果本帧有跳跃或翻滚，角色状态检查会拒绝切换，但原跳跃或翻滚请求仍可执行。

## 第2节：装备辅助类检查当前是否允许切换

调用关系：`InventoryEquipment.ToggleTwoHand → 已有CanOpenInventory / GetEquipped → WeaponManager.ChangeDualHands`。

源码：[InventoryEquipment.ToggleTwoHand](../../../Assets/Scripts/Inventory/Manager/InventoryEquipment.cs:114)。

ToggleTwoHand先要求初始化成功、背包关闭，而且本帧没有刚打开或关闭背包。它复用CanOpenInventory已有的正常地面、死亡、暂停、输入锁、动作锁和Timeline判断，不再写一份相同检查。

接着查询WeaponR位置，要求装备存在且handEquipmentType为Weapon。右手空着或拿盾牌时返回false；本批没有增加右手盾双手持，也没有新增每件武器的持握配置。

通过检查后，方法读取WeaponManager.IsTwoHanded并传入相反值。返回false的请求直接结束，不保存到动作结束或关闭背包以后执行。

## 第3节：武器管理器隐藏左手并切换动画

调用关系：`InventoryEquipment.ToggleTwoHand → 修改后的WeaponManager.ChangeDualHands → 已有ActorManager.ChangeDualHands`。

源码：[WeaponManager.ChangeDualHands](../../../Assets/Scripts/Manager/WeaponManager.cs:304)。

WeaponManager新增IsTwoHanded属性，记录当前是否使用双手持。ChangeDualHands先关闭两只手的伤害碰撞体，再更新这个属性、设置WeaponHandleLeft的启用状态，最后调用原ActorManager.ChangeDualHands切换OneHand或TwoHands动画覆盖控制器。

左手挂点隐藏后，左手WeaponData和InventoryEquipment中的左手装备记录都保留。方法不调用TryUnequip、AddItem或RemoveItem，也不销毁左手模型，因此库存数量和EquipWeight不变。打开背包时，左手装备格仍能显示原装备。

双手持时，leftIsShield设为false，让现有防御、弹反入口和左前臂盾牌姿态修正停止使用。恢复单手时，根据保留的左手装备重新设置leftIsShield。方法同时清除旧Defense、防御动画层及弹反状态。

已有CanAttackWithHand新增判断，双手持时拒绝左手武器轻击；已有WeaponEnable也不在双手持时开启左手伤害碰撞体。右手攻击继续使用原攻击入口及双手持动画覆盖。

## 第4节：换装成功后恢复单手，换装失败保留原状态

接入位置：已有`TryReplaceWeapon → UpdateHandState → ChangeDualHands(false)`。

源码：[WeaponManager.UpdateHandState](../../../Assets/Scripts/Manager/WeaponManager.cs:232)。

左右手换装或卸下成功后，UpdateHandState调用ChangeDualHands(false)，恢复单手动画并显示左手挂点。卸下右手武器后，也不会留下仍在双手持的状态。防具或护符变更不调用这个方法，不改变持握。

新模型准备失败时，TryReplaceWeapon提前返回，不执行UpdateHandState，因此原模型、左手隐藏状态及IsTwoHanded都保留。

左手换装时，装备字典会在UpdateHandState返回后才写入新定义。因此UpdateHandState在恢复单手后，直接用本次传入的item设置leftIsShield，避免把旧左手装备类型当成新类型。

## 场景配置与Unity确认步骤

SampleScene中的玩家ActorManager已经绑定Actor1Hand和Actor2Hands，它们共用Actor.controller。继续使用现有键盘R和手柄△+R1，不需要新增组件、修改场景或创建动画资产。

1. 等人物初始化并落地，关闭背包后按R：右手切换双手持动画，左手盾隐藏；再按R，左手盾恢复。
2. 双手持时使用右手轻攻击，确认双手攻击动画和右手伤害正常；左手攻击、盾牌防御和弹反不执行。
3. 打开背包，确认左手仍显示原装备，库存没有多出一面盾；按R不切换，关闭背包后不补执行暂停期间的请求。
4. 双手持时打开背包，卸下右手武器：恢复单手，左手原装备重新显示；右手为空后按R不切换。
5. 双手持时更换或卸下左手装备：成功后恢复单手；左手换成盾牌可以继续防御，换成武器不使用盾牌动作。防具变更不退出双手持。
6. 攻击、跳跃、翻滚或Timeline期间按切换键，不能切换，动作结束后也不能补切换。切换请求与轻攻击或交互同时出现时，不同时执行攻击或交互。
7. 手柄按住△再新按R1切换，按住R1不连续切换；R1先按仍按原规则攻击，随后按△不补切换。

独立Unity引用项目编译通过。本批没有新增或运行功能测试，没有进入Play；实际动画、左右手姿态、碰撞及实体手柄效果等待用户确认。进度和验证记录见[阶段任务§47](../开发/背包系统_阶段开发任务.md)。
