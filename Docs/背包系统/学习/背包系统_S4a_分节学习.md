# S4a：空背包面板开合，分节学习

> 2026-10-10版本说明：本篇保留该批次交付时的讲解。玩家的ProcessInventoryInput、UpdateCombatActions、UpdateLockOn及背包开合、使用守卫现在位于PlayerController；ActorController保留共用运动、动画回调和公共virtual入口。原玩法规则不变，旧源码行号可能已移动，当前阅读位置见[控制器拆分第一批](../../敌人AI系统/第一批/学习/角色控制器_拆分第一批_分节学习.md)。

> S4a代码已实现，独立编译/离线回归通过；2026-10-03补Unity Play核心检查（第9节）。2026-10-04用户已完成正式配置，保存场景中的面板/模型/两个输入源引用已核对正确，用户反馈基本无问题；完整实体设备/场景验收及逐节学习未全部确认。下一批先讨论，不自动实施。
> S3已取消：打开背包时世界和镜头一起暂停，不需要转镜头。S4a不显示物品列表，不换装备、不使用道具、不拆输入辅助类。

## 1. 先在Unity中配置一个空面板

所有配置在退出Play之后进行，避免退出Play时丢失修改。

2026-10-03自动验证前正式配置尚未完成，测试仅在Play中临时补齐并撤销。2026-10-04已核对用户保存的SampleScene：ybot有InventoryManager，Canvas下InventoryPanel为UGUI且初始隐藏，Panel UI引用正确，InputManager的两个输入源引用正确。以下步骤保留为配置指南，已有配置不要重复创建；第10节记录最新检查范围。

1. 等Unity重新编译；先确认Console没有新的编译错误。
2. 在Hierarchy中选择玩家根物体PlayerHandle，查看ActorController的PlayerModel引用；点击该引用定位真正的视觉模型。本项目当前ActorManager.Bind把背包组件放在这个模型上，所以按现有约定配置；这是项目约定，不是Unity要求背包必须挂视觉模型。
3. 在该模型上Add Component → InventoryManager。如果已有该组件，不再添加第二个。ActorManager会在运行时把它与玩家连接；不必手填actorManager。
4. 在场景已有的Canvas上右键 → UI (Canvas) → Panel，命名InventoryPanel。确认有RectTransform、CanvasRenderer和Image，不选UI Toolkit的Panel配置对象。先用默认的纯色背景，占屏幕大部分区域即可，不添加物品格子或其他功能。
5. 在InventoryPanel上Add Component → InventoryPanelUI。
6. 把InventoryPanel拖进模型上InventoryManager的Panel UI字段。
7. 把InventoryPanel物体顶部的激活勾选关闭，让它初始隐藏。只关闭这个Panel，不关闭整个Canvas，也不要关闭PlayerModel。
8. 检查PlayerHandle上的InputManager：Keyboard Input和PS Input引用正确，组件启用；两个输入源也保持启用、inputEnabled为true。不要用停用输入源来暂停角色，否则无法采集关闭请求。
9. 如需调试按钮，把现有InventoryDebugger的Inventory引用改成这个PlayerModel上的背包。以前独立的数据练习背包可以继续保留，但未绑定玩家的练习背包不能打开正式面板，不需要删除它。
10. 手柄PSInput的Inventory Toggle Key检查为JoystickButton9（Options），实机驱动不匹配时再校准，None仍可禁用该键。本批未更改Input设置。
11. 检查角色模型Animator更新模式为Normal或其它受timeScale影响的模式，不用Unscaled Time；现有PlayableDirector使用Game Time，不用Unscaled Game Time。项目现有Prefab/Scene静态配置符合这一点，但仍需Play确认。
12. 保存场景，再进入Play。

背包打开时鼠标会显示并解除锁定，关闭时恢复打开前的鼠标状态。PanelUI没有Awake自动隐藏逻辑，避免首次激活时自己又关掉自己。

## 2. 先验证最基本的开合

| 操作 | 预期 |
| --- | --- |
| 角色正常站在地面，按一次Tab | 空Panel显示，Time.timeScale变成0，世界与镜头暂停 |
| 按住Tab不放 | 不反复开关 |
| 再按一次Tab | Panel隐藏，时间及输入恢复 |
| Panel已打开时按Esc | 只关闭；Panel已关闭时按Esc不会打开 |
| Tab与Esc同帧按下 | Esc只关闭优先，不打开背包 |
| 键盘打开后，用手柄Options关闭 | 可以关闭，不要求先成功切换输入源 |
| Panel打开时移动鼠标/右摇杆 | 镜头保持静止；关闭后恢复正常，不补转暂停期间的旧输入 |
| Panel打开时按攻击/F/R/方向/长按E或Triangle组合 | 不攻击、不交互、不使用物品、不切双手持；关闭后不补执行 |

S4a的空面板不显示任何背包物品。Debugger仍能测试数据添加，但要等S4b才把数据渲染成列表。

## 3. 再验证状态边界

- 跳跃、翻滚、后跳、下落、攻击/受击等输入锁定状态，按Tab不能打开；正在处决、开箱、拉杆或播放Timeline也不能打开。
- 本帧同时请求跳跃/翻滚和打开背包，打开背包被拒绝；普通攻击/交互与成功打开背包同帧，打开背包优先，不执行普通动作。
- 已经打开背包时，只关闭路径不被普通动作锁阻挡；即使角色被调试设为死亡也能恢复世界，但不恢复死亡角色的普通输入。
- 原先锁定有效敌人时打开背包，锁定不被主动取消；关闭后仍锁定并恢复正常跟随。实际相机和目标行为需要你在场景验证。
- 打开背包后停用InventoryManager组件，应关闭并恢复时间。测试完重新启用该组件，不要把停用组件当正常关闭方式。
- 临时把外部Time.timeScale设为0而背包仍关闭，Tab不能擅自打开；测试后恢复原值。
- 在正常地面通过Debugger的“切换背包开合”按钮应成功；跳跃/下落等禁止状态下按钮也不能绕过守卫。

缺少Panel UI或玩家正式绑定时，Open返回false且不冻结时间；可以用调试按钮报告检查配置。不要在Play里反复创建背包组件来绕过绑定问题。

如果实测有异常，记录“按了哪些键、角色处于什么状态、面板是否打开、Console报什么”，不要先把所有输入开关改来改去。

## 4. 第一节：先看ActorController的入口

文件：[ActorController.cs](../../../Assets/Scripts/Controller/ActorController.cs)。

先只读Update里新增的第一句，以及以下方法：

| 方法 | 作用 |
| --- | --- |
| ProcessInventoryInput | 每帧领取一次整批快照，先处理Esc只关闭，再处理Tab/Options开合 |
| TryToggleInventory | 玩家输入和Debugger共用开合入口 |
| TryCloseInventory | 只关闭，已关闭时不会打开 |
| CanOpenInventory | 判断当前角色是否允许打开背包 |
| ResetGameplayForInventory | 清旧位移缓存和输入，不让恢复时接着执行旧动作 |

“统一领取”只是把这一批请求取出来，不等于所有请求都会执行。S4a只执行背包开合，双手持/使用物品留后期。

ProcessInventoryInput返回true，表示“这一帧不要继续执行角色普通操作”：背包已打开，或者本帧刚开关过。返回false，角色继续原有逻辑。

CanOpenInventory直接读取Animator当前Ground和过渡目标，还检查IsGround、输入/移动锁、死亡、Timeline与Lock，不使用尚未同步的StateManager.IsFall。守卫与“关闭背包”是两回事：不能打开，不代表不能关闭。

### 一个具体操作

你按Tab：键盘源生成请求 → InputManager在LateUpdate保存快照 → 下一帧ActorController领取 → CanOpenInventory判断通过 → InventoryManager.Open。

这仍保留项目现有的一帧输入链延迟，不是ActorController直接调用Input.GetKeyDown。

## 5. 第二节：看InventoryManager的开关

文件：[InventoryManager.cs](../../../Assets/Scripts/Inventory/Manager/InventoryManager.cs)。

本次只读文件顶部新增的开合部分，下面S1数据代码没有重写。

- IsOpen是实际打开状态；它不是输入请求。
- LastVisibilityChangeFrame保存本次开合的帧号，让角色知道本帧不能继续普通动作。
- Open先检查配置及角色守卫，然后保存原时间/输入/鼠标状态，暂停世界、清旧输入、显示Panel，再发打开事件。
- Close先隐藏Panel，再清旧输入并恢复原状态，最后发关闭事件。即使Panel引用丢失，也要恢复时间。
- ToggleOpen根据IsOpen调用Open或Close，阻止同一帧重复切换。
- OnDisable负责兜底恢复时间，防组件停用后世界一直暂停。
- 开合流程直接按IsOpen判断是否需要执行；原_isChangingVisibility及对应try/finally已删除，当前没有在开合通知期间再次开关或禁用组件的监听方法。库存的_isMutating仍负责库存修改期间的限制。

Open/Close的bool表示“是否真的发生改变”，不是新的IsOpen值。关闭成功也返回true。

先读主流程即可；开合完成后通过OnInventoryOpened?.Invoke()或OnInventoryClosed?.Invoke()通知监听方法，不需要再次逐行学习Debugger的数据检查。原NotifyVisibilityChanged已在2026-10-08精简时删除。

## 6. 第三节：输入清理和薄面板

文件：[InputManager.cs](../../../Assets/Scripts/Input/InputManager.cs)。

主要看ResetGameplayInputForInventory：清快照、普通动作与旧视角；记录gameplayResetFrame，使关闭同帧的LateUpdate不能又复制回旧动作；通知两个输入源取消旧交互组合。

KeyboardInput/PSInput新增SuppressInteractionUntilRelease：玩家关闭背包后，旧E/Triangle松开不能补交互，新一轮按键才恢复正常。输入源组件一直启用，仍能采集Tab/Options/Esc。

这次删掉了CopyInventoryOpenRequests和当前源开合复制。共享UserInputInterface字段没有删除，因为输入源仍用它们采集；InputManager继承的三个开合字段现在每帧清为false，实际消费者不要再看它们。

现有InteractRequest→OnAction尚未迁移，因此继续保留。移动和视角也是持续输入，不放进一次性快照。

最后看[InventoryPanelUI.cs](../../../Assets/Scripts/Inventory/UI/InventoryPanelUI.cs)：只有SetVisible(bool)，通过gameObject.SetActive显示/隐藏。UI本身不管理时间，也不读取Tab。

[InventoryDebugger.cs](../../../Assets/Scripts/Inventory/InventoryDebugger.cs)只需看ToggleInventory：调用角色入口并打印结果，没有另一套开合逻辑。

## 7. 小练习与恢复

先不改代码，完成一次操作并回答：

1. 按Tab后，哪一个脚本决定“能不能打开”？
2. 哪一个脚本设置timeScale并保存原值？
3. 关闭成功返回true时，IsOpen是什么值？
4. 为什么InputManager里的InventoryToggleRequest现在一直是false，Tab仍能打开？

然后练习“按住E，打开背包，关闭背包，再松开E”：不应补交互；新短按E仍能正常交互。手柄同理。

测试结束：退出Play，确认临时停用的组件已恢复、外部时间缩放恢复为原值，Panel初始隐藏，保存必要的场景配置。若测试中断后编辑器时间仍异常，先在退出Play后重新进入检查，记录异常再反馈，不修改项目时间配置来掩盖问题。

## 8. 本批验证的真实范围

- 实际Unity引用独立编译通过；随后Unity正确收录InventoryPanelUI，编辑器Console没有错误/警告，实际Play测试也已执行；没有进行Player Build。
- S4a离线80096项断言/20000轮开合、输入4523660项/210000帧通过；S1数据91/89/100项检查通过。
- 离线采用Unity及未修改的其它角色系统替身，不模拟原生物理、Animator、UGUI或硬件。后补的Unity Play测试不使用这些替身，范围见第9节；正式场景配置后来已核对，完整PA/ED/INT验收、手柄Options实机及学习仍未全部确认。
- S4a代码批次未改相机、场景/Prefab、Input设置和ButtonClass/TimerClass；正式场景后来由用户手动配置并保存。ActorController已有UnityEditor导入没有在本批顺手修复，Player Build风险仍需另行处理。
- S4a之前的3a881d0已push；新S4a改动尚未提交/push。后续输入辅助类拆分也没做，不自动进入S4b。

## 9. 第1～3节的Unity自动验证记录

日期：2026-10-03。通过Unity MCP在当前SampleScene中进入Play，临时绑定两个输入源，在已有Canvas下创建空Panel，并绑定到运行时由ActorManager生成的玩家InventoryManager。没有修改生产脚本，没有保存场景，也没有覆盖场景进入测试前已有的未保存修改。

| 检查范围 | 结果与限制 |
| --- | --- |
| 第1节编译、Bind、时间模式 | PanelUI已进入Unity编译清单，Console无错误/警告；玩家背包双向绑定成功，Animator为Fixed，Director为GameTime，Options配置为JoystickButton9 |
| 第1节正式场景配置 | 2026-10-03测试当时尚未完成，临时配置随退出Play撤销；2026-10-04用户已完成并保存，最新静态检查见第10节 |
| 第2节开合与请求合并 | 通过注入输入源请求，调用实际LateUpdate及角色消费路径验证：键盘请求打开、手柄请求关闭、Esc关闭/不打开、Tab与Esc同批时Esc优先、没有新请求时持续保持打开 |
| 第2节原生暂停与恢复 | 打开后timeScale=0，普通输入关闭、源组件仍启用、鼠标显示并解锁；实际Update帧推进期间，世界时间、fixedTime、Animator时间和相机姿态不变；关闭后世界时间、Animator和锁定相机跟随恢复 |
| 第2节暂停期普通动作 | 注入攻击、交互、道具、双手持、方向和随身包请求后，代理输出清零；关闭同帧LateUpdate也不会重新复制旧攻击、交互、双手持或视角 |
| 第3节动作状态守卫 | 实际Animator进入Jump、Roll、BackJump、Fall、Attack1HandARight、OnHit、Lock时，均不能打开；本批不模拟玩家实际操作进入每种动作的完整过程 |
| 第3节其它边界 | 跳跃/翻滚同批请求、输入锁、移动锁、没有地面信号、外部暂停、缺面板、未绑定均拒绝打开；实际PlayableDirector播放期间也拒绝打开 |
| 第3节恢复与优先级 | 打开背包同帧不发送OnAction、不进入攻击；组件停用恢复世界；死亡后通过实际ActorController.Update处理关闭，恢复世界但不重新启用死亡输入；原时间缩放0.5能正确恢复 |
| 第3节锁定与Debugger | 正常锁定到有效敌人后开合不取消锁定，关闭后相机能继续跟随；实际Debugger.ToggleInventory方法正常打开，不能绕过无地面信号的守卫；未实际点击OnGUI按钮 |
| 旧交互组合 | 通过临时推进现有ButtonClass并调用真实输入源读取方法，确认旧E/Triangle松开不补交互，新短按恢复交互请求；不是实体按键测试 |

自动检查记录有64条通过。初版另有1条死亡关闭测试错误地在同一帧先打开又请求关闭，被正常的同帧保护拒绝；改为真实后续帧后通过，不需要修改生产代码。

仍需手测：真实Tab/Esc按下及按住不重复、Options实机编号、鼠标/右摇杆输入、E/Triangle组合和方向键，以及完整开箱/拉杆/处决流程；面板视觉布局也未通过截图检查。输入请求注入不能代替硬件验证，不把第1～3节全部标为完成。

结束时已退出Play，时间缩放恢复1，runInBackground恢复原值false，临时Panel/Debugger已撤销。当日测试结束时，正式场景仍保留测试前的未保存状态；这是历史记录，后来用户完成并保存配置，见第10节。

## 10. 正式配置核对与本轮停止点

日期：2026-10-04。对照已保存的SampleScene，PlayerHandle的PlayerModel指向ybot，ybot上的InventoryManager.panelUI指向Canvas下InventoryPanelUI；面板是UGUI、全屏拉伸、初始隐藏。两个输入源组件已启用，InputManager引用均正确；actorManager留空由运行时Bind设置即可。

用户反馈基本无问题。本次确认的是保存配置，不是通过MCP重新运行最新场景，也不等于全部硬件/AC逐项通过；当时MCP返回502。本节记录时两个管理器拆分仅研究；随后R1和R2均已获批准实施，最新状态见阶段任务§30–31、[R1学习页](背包系统_R1_分节学习.md)和[R2职责拆分说明](背包系统_R2_职责拆分说明.md)。Unity中的补充运行验证由用户执行，结果仍等待用户反馈；不自动进入S4b。
