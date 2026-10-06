> 2026-10-05精简更新：库存只发送OnInventoryChanged，不保存取得顺序号；输入代理不再复制快捷操作和双手持的一次性请求。输入源采集、快照、交互及持续PouchMode保留。旧批次的验证数字与代码位置属于历史证据，当前记录见阶段任务§35。

# S2b-3与S2c：手柄组合、暂停背包开合、一次性输入快照

> S4a之后的差异：本文保留S2阶段的代理开合bool契约。当前实际开合只读快照，CopyInventoryOpenRequests已删除，代理三个开合字段每帧清false，输入源仍采集。开关背包还会清普通输入并取消旧E/Triangle组合；当前导读见[S4a分节学习](背包系统_S4a_分节学习.md)。

> 最新命名：twoHand已改为ToggleTwoHandRequest，action已改为InteractRequest。文中的代码/字段按新名阅读，输入行为不变。ActorController的交互读取也同步新名，OnAction事件不改；旧场景字段通过FormerlySerializedAs兼容，详见阶段任务§24。

2026-10-03。用户授权一次实现S2b-3和完整S2c，醒后分节学习；背包内不切换双手持，游戏暂停只传递背包打开/关闭请求。本批没有真实背包面板、装备切换、回血/扣量或动作等待执行，不调用Unity MCP、不自动push。

## 1. 第一节：只看手柄背包开合与组合

先读[PSInput.cs](../../../Assets/Scripts/Input/PSInput.cs)的InventoryToggleKey、twoHandChordUsed和ReadInventoryRequests。

- 用户已确认PS手柄Options用于背包开合，InventoryToggleKey默认KeyCode.JoystickButton9，沿用项目现有PS原生编号映射；实机识别仍需验证，不能宣称所有驱动/转接模式通用。代码没有修改InputManager.asset；字段保留Inspector配置，None现在表示显式禁用该按键。
- 手柄源读Triangle后，再读R1的新按下。玩家按住Triangle再新按R1（同帧也算），ToggleTwoHandRequest为true一帧，RB=false，不发轻击；玩家先按R1仍正常轻击，随后Triangle不撤回攻击，也不补双手持。
- twoHandChordUsed记住本轮Triangle已用于双手持，直到Triangle松开前，不再进随身包或补交互。玩家按住Triangle、松开R1再按R1可以再发一次请求；一直按住R1不会重复。
- Square仍独立请求主栏使用，最终双手持/使用优先级由S6/S7消费方处理，目前代码不会执行两种效果。键盘R保留，装备系统只能在背包关闭后消费。

OnDisable会取消手柄源的旧背包开合/双手持/随身包请求；源重新启用后旧Triangle仍需先松开，防幽灵操作。

## 2. 第二节：暂停期间为什么只有背包开合通过

读[InputManager.cs](../../../Assets/Scripts/Input/InputManager.cs)的LateUpdate、ClearOutput和InventoryInputBuffer.Capture（两个旧方法已删除）。

输入代理每帧先清上一帧值，然后合并两个有效输入源的请求。游戏暂停或代理inputEnabled=false时，输入代理清移动/攻击/交互、方向切换、道具使用、随身包模式及双手持，只复制背包开合与当前源视角。

CopyInventoryOpenRequests分别保留两个来源：InventoryOpenRequested是Tab/手柄配置Options的背包开合；InventoryCloseRequested是Esc只关闭；InventoryToggleRequest是两者聚合。两个设备同帧按开合只形成一次意图，Esc与Tab/Options同帧时两个来源均保留，消费方不能把Esc当打开背包。

两个原始源在ReadInventoryRequests开头写InventoryRequestsCapturedWhilePaused，记住采集时timeScale是否为0。玩家同帧关闭背包恢复时间后，输入代理仍不能把这些暂停期间采集的旧攻击/使用/双手持复制到下一帧；玩家下一帧正常新按键才恢复新请求。

代理inputEnabled=false是字段关闭，不是源组件enabled=false：前者不会触发源OnDisable，原始源继续采集背包开合。这份代码还没有背包IsOpen，完整背包/死亡/CG消费守卫留S4/S6/S7。

## 3. 第三节：快照不是动作缓冲

读新脚本[InventoryInputSnapshot.cs](../../../Assets/Scripts/Input/InventoryInputSnapshot.cs)，再读代理ReadInventoryRequests、FilterInventorySnapshot、CaptureInventorySnapshot、TryConsumeInventorySnapshot和DiscardInventorySnapshot。

InventoryInputRequest是Flags枚举，每种请求占不同的二进制位；`|`可以同时记录多种请求，同一种请求由两设备产生时仍只保留一份。`&`用于筛选/查询某种请求。快照共有15种意图（开合/只关闭分开，加11快捷、双手持、有效交互），不是给PI新增15个按键，也不包括持续PouchMode。

用户已把原ToggleInventory枚举改为`OpenInventory = 1 << 0`，并把来源属性InventoryToggleRequested改为InventoryOpenRequested；`CloseInventory = 1 << 1`不变。InventoryOpenRequested记录Tab/Options开合，InventoryCloseRequested记录Esc只关闭，InventoryToggleRequest是两者的聚合信号。Open名字不表示只打开或背包已打开；按键行为保持不变。

InventoryInputSnapshot是普通不可变对象：Frame是代理采集帧号；Requests是合并/过滤后的请求；HasRequest查询指定意图。Frame不是库存编号，快照不保存物品和主栏当前下标。

| 场景 | 代理兼容bool | 快照记录 |
| --- | --- | --- |
| 游戏未暂停、输入正常 | 当前源动作；背包开合合并两个输入源 | 两个输入源开合、快捷、双手持、有效短按交互 |
| 游戏未暂停、代理输入锁定 | 只背包开合，保留当前源视角 | 开合及11快捷意图；不记录双手持/InteractRequest，S7按实际角色状态决定缓冲或丢弃 |
| 游戏暂停 | 只背包开合，保留当前源视角 | 仅背包开合，不记录使用/双手持 |

输入代理在帧N的LateUpdate生成快照，未来角色控制器在帧N+1的Update统一领取；TryConsumeInventorySnapshot通过out返回对象，同时返回是否成功。输入代理一次交出整批，第二次领取失败；有效期仅采集帧或下一帧，超期拒绝，下一次LateUpdate替换旧批，DiscardInventorySnapshot主动清待领取引用。

输入代理领取时再次过滤：角色控制器若在采集后打开背包，旧使用/双手持不能穿过暂停。未来角色控制器在背包开关、死亡、CG开始仍需主动Discard；这些调用方尚未写，不能把API存在当成死亡CG全部验证。

UseQuickbarCurrent只表示使用当前主栏格，S7才根据选中状态解析成QuickUseRequest；随身包1–6对应槽下标0–5。S7若允许攻击/翻滚后再使用，玩法消费方需另建动作缓冲。输入快照不会一直等待，也不会自己回血/扣物品。

## 4. 玩家验证与临时日志

Unity自动导入源码后，玩家先检查PSInput的Inspector：InventoryToggleKey应为JoystickButton9。Unity不会用新源码默认值覆盖已有组件保存的None；若字段仍是None，玩家需手动改为JoystickButton9。然后进入Play、点击Game取得焦点，按Options验证；若实机无请求，先确认驱动/转接模式的按钮编号，再校准该字段。

玩家可以在代理LateUpdate末尾临时打印ToggleTwoHandRequest/背包来源，普通方向/F旧日志已保留。暂停分支会提前return，背包开合日志应放在CopyInventoryOpenRequests后或方法末尾，否则正常分支末尾的日志看不到暂停开合。

快照日志练习可临时添加到代理LateUpdate末尾，暂停分支return前也调用同一日志入口：

```csharp
if (TryConsumeInventorySnapshot(out InventoryInputSnapshot snapshot))
{
    Debug.Log($"背包输入快照：帧{snapshot.Frame}，请求{snapshot.Requests}");
}
```

这段练习会领取并清掉快照，因此未来接入正式消费方前必须删除，不能让日志入口抢走玩法请求，也不能通过PI bool把同一快照再执行一次。当前没有正式消费方，练习只观察信号，不产生物品效果。

| 玩家操作 | 应观察到的结果 |
| --- | --- |
| 玩家短按配置好的Options，再按住 | 背包开合请求一次；按住不重复，松开重按再次请求 |
| 玩家按住Triangle再新按R1，或同帧按下 | 双手持请求一次，没有轻击/交互；按住不重复，成功后本轮Triangle不进随身包 |
| 玩家先按R1，随后保持R1再按Triangle | 玩家先正常轻击，随后不补双手持、不撤回攻击；组合尝试结束不补交互 |
| 玩家进入随身包模式后新按R1 | 双手持请求，随身包模式退出；本轮Triangle后续方向不发随身包请求 |
| 玩家临时将代理inputEnabled=false、timeScale=0，再按Tab/Esc/Options/R/F/方向/组合 | 背包开合可通过；代理/快照无双手持/道具/交互请求，视角数值保留但相机保持静止；用户已取消S3，不做暂停转镜头 |
| 玩家只关闭代理inputEnabled、不暂停时间，再按F | 代理使用bool为false；快照可记录UseQuickbarCurrent意图，不调用Use；未来死亡CG守卫必须丢弃，不能直接吃药 |
| 玩家两设备同时发同种请求，或在切换输入源冷却中发另一设备请求 | 快照合并/去重；普通兼容bool仍遵循当前源，不能要求所有攻击/视角都合并 |
| 玩家同帧尝试读取快照两次 | 第一次成功，第二次false；过期或Discard后也false |

玩家验证结束后退出Play、恢复timeScale=1/组件启用/代理输入开关，删除临时快照/来源日志，保留自己需要的学习注释；不要保存运行时测试改动。这些测试不是完整背包UI/死亡CG/持械效果验收。

## 5. 本批范围与学习停点

S2b-3/S2c原批修改四个输入脚本，新增InventoryInputSnapshot.cs及meta；最新请求改名另同步ActorController的交互字段读取并保留旧序列化名称，不重构其行为。未修改InventoryManager、ButtonClass/TimerClass、场景/资产/Input设置。回归源码与报告在.workbuddy/validation/s2bc/，当前新名独立编译及4523660项离线断言通过（210000固定种子帧）；新增反射检查只验证旧名兼容标记存在，不模拟Unity反序列化，不是原生手柄/Play/Player Build证据。

先只学习第一节的组合，再学习第二节的暂停分支，最后学习第三节的枚举/out/快照生命周期。整个S2仍等待玩家物理配置、实测和学习反馈；用户已取消S3相机迁移，后续讨论S4a背包开合方案，不在本轮自动实施。
