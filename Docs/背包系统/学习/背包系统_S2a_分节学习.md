> 2026-10-05精简更新：库存只发送OnInventoryChanged，不保存取得顺序号；输入代理不再复制快捷操作和双手持的一次性请求。输入源采集、快照、交互及持续PouchMode保留。旧批次的验证数字与代码位置属于历史证据，当前记录见阶段任务§35。

# S2a分节学习：键盘请求如何到达输入代理

> 本页字段/示例同步最新命名：twoHand→ToggleTwoHandRequest、action→InteractRequest；其他S2a旧字段/操作仍是历史内容，不能直接当当前实现。

> 历史学习页：2026-10-03用户批准开始改代码后，S2b-1已替换主栏直用字段和数字1–5/F1–F6采集，新增普通方向切换/F和□当前格使用请求。下面保留S2a当时的示例，旧字段/日志不再可直接复制到当前代码；请改读[S2b-1分节学习](背包系统_S2b-1_分节学习.md)。长按E/△随身包及交互仲裁仍未实现，新规则见[PRD](../开发/背包系统_PRD.md)。

本批只修改三个现有输入脚本，尚未真正开背包、回血扣数量或切双手持。独立编译与离线输入验证通过；Unity编辑器内编译/Play实测、你的学习确认仍待完成。

先学第1节就够了，不需要一次读完InputManager。原来的E交互、鼠标攻击、Space跑/双击跳/短按滚和Q锁定没有迁移。

## 第1节：字段是信号，不是功能

阅读[UserInputInterface.cs](../../../Assets/Scripts/Input/UserInputInterface.cs)的“背包输入请求”分组，再看[KeyboardInput.cs](../../../Assets/Scripts/Input/KeyboardInput.cs)中的ReadInventoryRequests。

| 默认键 | 输出 | 本批含义 |
| --- | --- | --- |
| Tab | InventoryToggleRequest + InventoryOpenRequested | 请求开合；尚无开合消费方 |
| Esc | InventoryToggleRequest + InventoryCloseRequested | 请求只关闭；未来弹窗取消优先，不能用于开启 |
| 键盘上排1–5 | quickbarUse1–5 | 请求使用主栏对应格，不是背包格下标 |
| F1–F6 | pouchUse1–6 | 请求使用随身包对应格 |
| R | ToggleTwoHandRequest | 请求切单/双手持；仅背包内执行的限制由S6判断 |

一共13个公开bool字段。两个Inventory…Requested是只读来源属性，外部只能读，输入实现通过protected set写入；不是新增可配置按键字段，不是库存、物品或UI引用，也不是一次性消费API。

命名同步（2026-10-02）：用户将开合类聚合信号命名为InventoryToggleRequest。它在Tab或Esc刚按下时都为true，仍需结合InventoryToggleRequested（Tab来源）与InventoryCloseRequested（Esc来源）区分操作；名称调整不改变Esc只关闭的语义，两个来源属性未重命名。

最新命名（2026-10-03）：来源属性InventoryToggleRequested已改为InventoryOpenRequested；本教程的来源属性表和代码示例同步新名，其余S2a旧键位/字段仍仅为历史参考。InventoryOpenRequested在当前代码中记录Tab/Options开合，不是只打开；InventoryToggleRequest和InventoryCloseRequested保持原名。

例如：

```csharp
quickbarUse1 = Input.GetKeyDown(KeyCode.Alpha1);
```

这一行把“这一帧是否刚按下1”写入字段。它没有找到物品、没有调用Use、没有扣数量。KeyCode.Alpha1指上排数字1，本批没有把小键盘数字映射进来。

对比旧的InteractRequest：Input.GetKey(KeyC)在E按住期间持续为true；GetKeyDown只在刚按下那一帧为true。长按1不会连续产生使用请求，松开也不产生使用请求，再按一次才产生第二次。

小推演：按下1、继续按住三帧、松开、再按下，对应quickbarUse1依次为true、false/false/false、false、true。

## 第2节：为什么Tab和Esc要分开记

两者都使InventoryToggleRequest为true，但含义不同。键盘每帧分别重写：

```csharp
InventoryOpenRequested = Input.GetKeyDown(KeyCode.Tab);
InventoryCloseRequested = Input.GetKeyDown(KeyCode.Escape);
InventoryToggleRequest = InventoryOpenRequested || InventoryCloseRequested;
```

“||”表示任意一个为true就产生开合类请求。同时按下两键时，两个属性都为true，来源没有丢失。后续S4/S10消费方根据来源决定开合、只关闭或优先取消弹窗；本批还没有做这些操作，也未实现同一份请求的消费仲裁。

两个属性不是持续状态，每帧都重新计算。Esc按住期间InventoryCloseRequested会回到false，不会一直要求关闭。

## 第3节：InputManager只负责转发

阅读[InputManager.cs](../../../Assets/Scripts/Input/InputManager.cs)：LateUpdate → ClearInventoryRequests → DetectSource → CopyActiveInput。先看这四个方法，原有运动/锁定计算可以暂时跳过。

以按下1为例：

1. KeyboardInput.Update末尾调用ReadInventoryRequests，把源的quickbarUse1写成true。
2. InputManager.LateUpdate先清上一帧的13个请求和来源属性，避免true残留。
3. DetectSource通过CheckKeyboardActive/CheckGamepadActive和HasInventoryRequest判断来源；新请求也算设备活跃。
4. CopyActiveInput选择当前源，复制13个请求和两个来源属性到代理。
5. 未来行为消费方在下一帧Update读代理；当前ActorController还没有消费新增请求。

没有任何一步直接调用InventoryManager。保留现有“源Update → 代理LateUpdate → 下一帧行为Update”的采样顺序。

源组件为空、禁用或所在GameObject失活时，代理不会读取其旧字段；当前源失效还会清动作和视角，避免继续使用陈旧输出。不自动修改组件引用，不增加全局单例。

### 当前边界：不是整个S2已完成

- S2a只转发正常态当前源。代理inputEnabled=false时，新请求被清为false，相机仍复制当前有效源；源的inputEnabled只影响旧移动目标，不阻止采集这些Down。
- S2c才实现禁用分支的本帧InventoryToggleRequest/ToggleTwoHandRequest豁免合并，以及两个输入源快捷快照/原始InteractRequest沿。届时豁免意味着复制新边沿，不能理解成把旧true一直留下。
- 切换冷却仍用Time.time，两个输入源同时活跃仍保留当前源；冷却期间另一个设备的一帧请求目前可能不被转发。这是尚未完成的S2c快照保障，不宣称跨设备或暂停关闭已通过。
- PSInput未改；Start、Square、Triangle+R1组合都留S2b。R在采集层不判断是否打开背包，但当前没有任何执行方，所以不会在背包外实际切换。

## 一个Unity小练习（待你操作）

无需创建资产或修改正式场景。先等Unity编译完成，Console应无新增编译错误；检查当前玩家的InputManager仍引用已有KeyboardInput/PSInput，记录原值，不要另挂重复输入组件。

这些true仅持续一帧，Inspector可能看不到；不能因没看到闪动就判断失败。若你愿意看Console，可暂时在KeyboardInput.Update的ReadInventoryRequests调用之后添加以下诊断，验证后把这段完整删除：

```csharp
if (InventoryToggleRequest || quickbarUse1 || ToggleTwoHandRequest)
    Debug.Log($"S2a 源：Tab={InventoryOpenRequested}, Esc={InventoryCloseRequested}, 1={quickbarUse1}, R={ToggleTwoHandRequest}");
```

1. 进入Play，聚焦Game窗口，按住1两秒：预期只打印一次1=true；松开不打印，再按一次再打印一次。
2. 单独按Tab和Esc：预期两次来源分别为Tab=true和Esc=true。不会出现背包画面，这是正确的当前结果。
3. 按R：只打印请求，武器不会实际切持握方式。按E和鼠标测试原交互/攻击，Space复合键与Q锁定保持原行为。
4. 若想验证代理，也可在InputManager.LateUpdate的CopyActiveInput调用后暂时加同一段日志，把“S2a 源”改成“S2a 代理”。默认键盘源、inputEnabled=true时，源和代理应各打印一次；这是两个诊断点，不是执行两次使用。
5. 停止Play，移除全部临时日志，恢复任何改过的开关/引用；不保存Play中的场景变化。不以诊断日志替代实际打开背包/Use验收。

离线辅助位于.workbuddy/validation/s2a，不导入Assets。真实源码搭配最小Unity替代类型跑了两轮，每轮309,780次断言（含10,000帧随机组合），不等于Unity原生输入、平滑移动或生命周期验证。完整状态见[阶段任务§16](../开发/背包系统_阶段开发任务.md#16-s2a键盘请求与正常转发记录)。

你回来可以说“开始S2a第1节”，我们先只看字段和GetKeyDown。学完本批再讨论S2b，不自动实现下一批。
