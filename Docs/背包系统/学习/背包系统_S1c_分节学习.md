> 2026-10-05精简更新：库存只发送OnInventoryChanged，不保存取得顺序号；输入代理不再复制快捷操作和双手持的一次性请求。输入源采集、快照、交互及持续PouchMode保留。旧批次的验证数字与代码位置属于历史证据，当前记录见阶段任务§35。

# S1c分节学习：先学会把物品放进背包

日期：2026-10-02。本篇记录S1c添加/查询的学习范围，交付当时S1d尚未开始；后续用户批准S1d-1并已实现扣除，当前进度以阶段任务§13及[S1d-1学习](背包系统_S1d-1_学习.md)为准。代码验证通过不等于你已经学完。S1b-4的QuickUseRequest若还想再过一遍，可以在第一节前补课，不要求拿它理解AddItem。

S1c交付范围是添加、查询和打印；扣除由后续S1d-1新增，锁定/移动由S1d-2新增，不在本篇展开。当前仍没有正式背包/整理界面，不能装备、吃药或拾取场景物品。下面是每节的阅读范围和练习安排，不要求一次看完。代码行号只是历史阅读线索，以当前方法名定位。

数据脚本已按职责分类：ItemData/ItemCategory及通用物品子类在`Assets/Scripts/Inventory/Data/Items/`；EquipmentData与两个装备枚举在`Data/Equipment/`；InventorySlot在`Data/Slots/`；快捷请求与栏类型在`Data/QuickUse/`（后三者同样以Assets/Scripts/Inventory为根）。只是换目录，类名和代码行号未变，S1c两份核心脚本位置不变。

## 先准备一个可恢复的小实验

这组步骤供你醒来后手动操作；AI本轮没有替你进行Play模式按钮操作，也没有往正式场景挂新组件。

1. 等Unity编译完成，确认Console没有红色编译错误。点击Play后，再在Hierarchy创建空物体，命名`S1cLearning`；一定先Play再创建，避免保存进正式场景。
2. 在这个临时物体上分别Add Component：`InventoryManager`、`InventoryDebugger`。本次只是数据练习，不加ActorManager、不改玩家层级；正式PlayerModel绑定留S4。
3. 把临时物体上的InventoryManager组件拖到Debugger的`Inventory`字段；把`Assets/Data/Inventory/UpgradeStone_Test.asset`拖到`Test Item`，它当前Max Stack应为10。不要把SO拖到Hierarchy创建角色。
4. 勾选`Show Panel`，`Add Count`填5。Game窗口应出现S1c调试按钮；若现有窗口布局遮挡，可选中Debugger，从组件右上角菜单执行`Inventory > S1c > Add Test Item / Print Contents / Run Data Checks`。
5. 点添加，再打印：应看到材料5个、1格。把Add Count改1，再添加/打印：应看到6个、仍1格。

恢复：停止Play，运行时创建的`S1cLearning`物体及其背包数据随之消失；不要保存这些临时改动。下次重新Play并创建即可从空包开始。测试期间不编辑SO参数，资产修改不会因停止Play自动恢复。如果创建时忘记先Play，不保存场景，手动移除自己刚建的练习物体，再按上述顺序操作。

如果操作结果不同，先把Console消息和Inspector截图给我，不继续堆改动。调试按钮不暂停世界，练习时不要同时操作角色战斗。

## 第1节：List是什么，谁拥有背包

阅读：`Assets/Scripts/Inventory/Manager/InventoryStorage.cs`，类声明与字段。先不展开AddItem。

目标：分清“一份物品定义”“一个背包格”“整个背包”。ItemData是资产定义；InventorySlot记录该格数量；`List<InventorySlot> _slots`把这些格组织成有顺序的集合。

- `private`让列表只由管理器直接修改；外部通过方法操作，不直接写存量。
- `readonly`表示不能把字段换成另一份List，仍允许对这份List添加格子、修改格内容，不是把整个背包冻住。
- `SlotCount`是当前格数，不是物品总数，也不是30格容量。格下标从0开始。
- `_isMutating`记录库存是否正在修改或通知，通知期间再次修改会被拒绝。

小练习：材料6个在同一格时，SlotCount和材料总量分别是多少？钥匙上限1、添加3个时呢？先预测，再换Debugger的Test Item做实验。预期：材料1格/6个；新空包里的钥匙3格/3个。停止Play恢复，不改资产。

## 第2节：查询、返回值与副本

阅读：同文件`GetSlotSnapshot`、`GetItemCount`。

目标：知道查询什么，以及为什么不直接把私有列表返回出去。

GetSlotSnapshot(0)回答“第1个背包格是什么”；返回新建的InventorySlot副本。副本里的count/locked可改，但不影响真实库存；其中item仍引用原来的SO，没有复制物品定义。注意：共享SO的配置仍需保护，不在运行中随意改itemId或maxStack。

GetItemCount(item)回答“这个编号的物品在所有格里一共多少个”，按有效itemId汇总。格内数量是int，多格总量用long避免溢出。null或空编号查询返回0；查询不存在的格下标则抛明确的越界异常，不能当成空格。

小练习（阅读推演）：取副本后把`copy.count`改999，真实材料6个会不会变成999？预期不会。若有2格，各10个和5个，SlotCount应为2，总量应为15。无需为练习添加公开改格API，不修改代码即可恢复。

## 第3节：先把旧格补满

阅读：同文件`AddItem`的旧格补量部分，结合`CanAccept`。

目标：跟踪参数、局部变量、for循环和本次实际加入量。

`AddItem(item, count)`的count是本次想加多少。已有5个，再加1，返回值是1，不是6；总量用GetItemCount查。`remaining`是本次还没安排到任何格里的数量。

每轮先看格子是不是同itemId、有没有剩余空间。`Math.Min(remaining, slot.RemainingSpace)`选“剩余数量”和“格子空位”中较小的值，保证不超格上限。库存直接执行slot.count += amount，全部增补和新格插入完成后才发送事件；遍历旧列表时不前插新格。

CanAccept校验编号和上限；同编号定义的具体类型/上限冲突时拒绝合并。输入无效则返回0，不发成功通知。这里不判断角色能不能拾取、不调用Use；那些守卫属于后续调用方。

小练习：新空包先加材料8个，然后加4个。预期：旧格接收2个，本次还剩2个需要开新格；AddItem返回4，总量12。先手算remaining，再操作调试按钮并打印。停止Play恢复。

## 第4节：不够放就开新格

阅读：AddItem的`while (remaining > 0)`、新格插入和通知，至finally结束。

目标：理解拆格、列表顺序，以及List插入如何决定当前排列。

空包加25个、上限10：先准备10、10、5三格；每准备一格，remaining减去该格数量。最后Reverse后将新格按最新取得在前放进非锁定区，因此当前打印下标0/1/2的数量是5/10/10，总量仍25。显示顺序不是数量排序。

`insertIndex`找到锁定前缀结束处，InsertRange把这批新格插在那里。当前已有锁定和移动的数据API，正式拖拽界面尚未接入。给旧格补数量不算重新取得，不把它移到前面。

旧格已经在前面的循环中补量；这里只把新格插入列表。原StackChange及修改计划已删除，不再为了记录数量变化创建另一组对象。

小练习：新空包加25个材料，再加5个。预期第一次3格，总量25；第二次只补满原来5个的格，仍3格，总量30。再加1个才变4格，新格在前。停止Play恢复，不把测试夹具的反射代码抄进玩法。

## 第5节：事件什么时候发，为什么只发一次

阅读InventoryStorage.OnInventoryChanged与NotifyChanges。

库存完整提交后只发送一次整体通知，监听者重新查询最新格子。旧材料8个再加4个，得到新格2/旧格10，总量12，只通知一次。

Action表示无参数回调；+=订阅，-=取消订阅。NotifyChanges通过OnInventoryChanged?.Invoke()执行已登记的监听方法，不逐个捕获异常。_isMutating保护修改和通知期间，再次修改会被拒绝，不排队。

空包添加25个虽然拆成3格，也只通知一次。单格通知和通知下标计算已删除，不需要学习。

## 第6节：调试器和可重复检查

阅读：`Assets/Scripts/Inventory/InventoryDebugger.cs`，先看字段、AddTestItem、PrintContents、RunDataChecks，再看RunS1cChecks。

目标：知道哪些按钮会改你指定的背包，哪些只是检查临时数据。

- 添加按钮只在Play模式调用指定inventory.AddItem；打印只查询。
- Run Data Checks不操作Inspector里指定的真实背包或物品；它单独建临时组件和临时SO，输出每项期望/实际。
- 日常检查当前81项，预期通过81、失败0。它验证的是S1c数据，不证明正式背包UI、拾取、装备或吃药已经完成。

测试辅助代码在后半段，暂时不会写也不影响掌握AddItem：Fixture拥有临时资源，using退出时调用Dispose清理；CheckReport把期望与实际比较。Seed的反射只给边界测试制造尚未开放整理API的数据状态，不是正式入库入口，也不应由UI调用。

小练习：先往你的练习背包添加6个材料，记录打印结果；连续运行两次隔离检查后，再打印你的练习背包。预期两次均81/81，真实练习库存仍6个、1格。停止Play恢复全部练习对象。

## 学完后再做什么

逐节确认理解与手动结果后，再记录S1c学习完成。后续S1d-1已按批准实现扣除/归零删格，S1d-2已按另外确认实现锁定/移动；见[S1d-1学习](背包系统_S1d-1_学习.md)及[S1d-2分节学习](背包系统_S1d-2_分节学习.md)。归零清绑定已按用户要求取消；未来S7保留用完道具的绑定、显示0，重新获得后恢复可用，不自动推进开发。遇到某行看不懂，直接报方法名或行号，一次只拆那个小例子。
