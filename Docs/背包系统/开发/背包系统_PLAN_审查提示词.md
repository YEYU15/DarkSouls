# 背包系统 PLAN 审查提示词（给外部审查 AI 用）

> 用法：把本文件「提示词正文」整段复制给审查 AI，并按「附件清单」上传文件。
> 注意：**若审查 AI 拿不到代码文件，第 A 类检查（引用审计）无法执行**，请务必上传。
> 版本：v3（2026-10-01第2批用户确认同步）。使用当前PRD和PLAN；历史审查报告/变更记录中的Cross交互、体力、坐骑与死亡掉落要求不作为最新验收基准。架构文档已完成R4事实修正。
> 2026-10-02历史实现事实（当前以S2b-1记录为准）：S2a的13请求/Tab-Esc来源属性、键盘Down与正常转发/源检测已实现；编辑器实测/学习待完成。S2a禁用代理时清旧请求是分批中间态，S2c豁免合并/快照/action沿与S2b手柄新映射仍未实现；按当前代码评审，不把全期规划写成既有能力。
> 最新2026-10-03：S2b-2已批准并接短按松开action、默认0.3秒真实时间长按PouchMode及↑1/↓2/←3/→4请求；13单帧请求+1持续状态。审查以阶段任务§19及4个输入脚本/ButtonClass/TimerClass为准；独立/Unity编译、离线回归、原生局部计时检查通过，物理输入Play/学习待确认。Start/△+R1、S2c及真实Use未实现，不因局部验证标整阶段通过。

---

## 附件清单（上传给审查 AI 的文件）

**必传**：

1. `Docs/背包系统/开发/背包系统_PLAN.md`（审查对象）
2. `Docs/背包系统/开发/背包系统_PRD.md`（需求基准）
3. `Docs/项目/项目脚本架构文档.md`（现有架构事实基准，2026-10-01已完成R4修订）
4. `Docs/背包系统/背包系统_脚本架构文档.md`（当前背包实现事实，S1a/S1b/S1c/S1d-1/2；S1d-2的关键道具格锁定/同分区插入移动规则已确认；归零清绑定已按用户要求取消，不能当作S1缺失任务。S7规划为归零保留绑定/图标、显示0、拒绝使用及重新获得恢复，不能视为已实现；新增批次编辑器内补验待完成）
5. 以下现有脚本（PLAN 中带【文件:行号】引用的全部文件，缺一个就有一条引用无法核实）：

```
Assets/Scripts/Input/UserInputInterface.cs
Assets/Scripts/Input/InputManager.cs
Assets/Scripts/Input/KeyboardInput.cs
Assets/Scripts/Input/PSInput.cs
Assets/Scripts/Controller/ActorController.cs
Assets/Scripts/Controller/CameraController.cs
Assets/Scripts/Controller/InteractiveObjectController.cs
Assets/Scripts/Manager/ActorManager.cs
Assets/Scripts/Manager/ActorManagerInterface.cs
Assets/Scripts/Manager/WeaponManager.cs
Assets/Scripts/Manager/StateManager.cs
Assets/Scripts/Manager/EventCasterManager.cs
Assets/Scripts/Manager/InteractionManager.cs
Assets/Scripts/Manager/DirectorManager.cs
Assets/Scripts/Manager/GameManager.cs
Assets/Scripts/ControllClass/ButtonClass.cs
Assets/Scripts/ControllClass/TimerClass.cs
Assets/Scripts/WeaponData.cs
Assets/Scripts/WeaponFactory.cs
Assets/StabPlayable/StabPlayableBehaviour.cs
Assets/StabPlayable/StabPlayableClip.cs
```

**历史附件已移除**：需求发散与初版PRD审查报告已于2026-10-02按用户确认删除，不再要求上传。需求看当前PRD，架构事实看当前两份架构文档及实际代码。

**学习节奏附件**：本次PLAN §4.1引用`Docs/背包系统/开发/背包系统_阶段开发任务.md`，请一并上传以核对25个小批次的功能/依赖/验证与学习停点；`Docs/背包系统/开发/背包系统_实现提示词.md`可作执行约定附件。两者不能覆盖PRD需求，不要求为学习而新增范围外功能。

---

## 提示词正文（从下一行开始整段复制）

你是本项目的独立实现审查 agent。只做审查，不修改任何文件，不写代码。

# 审查对象
`Docs/背包系统/开发/背包系统_PLAN.md`（背包系统的实现规划文档）

# 基准（唯一标准，不得引入"我认为更好的做法"）
1. `Docs/背包系统/开发/背包系统_PRD.md` —— 需求基准（2026-10-01第2批用户确认：△交互、□道具、△+R1右手双手持、左右手武器/盾牌、不做体力/坐骑/敌人掉落）
2. `Docs/项目/项目脚本架构文档.md` —— 现有架构事实基准（2026-10-01已完成R4修订）
3. `Docs/背包系统/背包系统_脚本架构文档.md` —— 当前背包实际实现，区别S1c已存在数据API与后续未实施规划
4. 上传的现有脚本 —— **最终仲裁**（PLAN 的每条【文件:行号】都要打开核对）

**现状事实裁决顺序**：代码 > 架构文档 > PLAN。需求由最新用户确认及同步PRD决定；代码未实现新增需求不表示需求错误，不用旧版“已拍板”撤回本轮确认。
即：若 PLAN 与架构文档不一致，先查代码定谁对；若确证架构文档写错，**该问题仍要写进报告**（它是本项目持续维护型文档，需回改），并注明"应回改架构文档"，而不是简单跳过。

# 已拍板硬约束（视为不可动摇，不得被 PLAN 降级、改写为变量或退回待确认）
- 开背包完全暂停：`Time.timeScale = 0` + `PI.inputEnabled = false`
- 背包无限；负重只算实际装备（左右手各接受武器或盾牌、防具4件、护符），不单设盾槽、每件计重一次，双手持时临时停用左手装备仍计重；30/70/100含端点；超重禁跑/禁滚/慢走。本期不做体力系统，WT-03只验重翻滚。
- 主5格+随身6格不变；普通方向←/→/↑/↓切左手/右手/法术/主栏，↓只选择，F/□用当前格。S2b-2已接默认0.3秒真实时间长按PouchMode、↑1/↓2/←3/→4请求、短按松开且无组合交互；5/6无方向键，真实Use/HUD未接。旧1-5/F1-F6移除，不做滚轮组合/改键；旧Tick API仍scaled，新增重载不能破坏旧行为。
- 交互/拾取共用E / Triangle(Y)，处决>开箱>拉杆>拾取，不新增拾取字段。Triangle+R1（Y+RB）切换右手武器单/双手持握，组合帧不额外交互/轻击，长按只触发一次；跨帧先后按下规则仍待确认。
- 不做坐骑、敌人死亡掉落；保留场景光点拾取与宝箱完成直接入包。IN-02b/PO-01/PA-07为N/A，58个AC编号保留、55个当前适用，独立复核计数。
- Cross短按滚/长按跑保留；Circle跳跃迁移后续。示例Xbox布局不是授权新增地图/完整战技或交换面部按钮；右手盾动作、左手武器防御/攻击键不能凭装备能力自动推出。
- 暂停期新鲜开合/双手持请求豁免，战斗切换/使用不执行；旧11快捷字段的清理/快照分类须按新契约修订，不沿用硬编码字段数，也不保留上一帧true。
- 视角改造必含：`CameraController` 视角段 FixedUpdate→Update + `unscaledDeltaTime`
- 装备交互统一拖拽；Equip/Swap 永不因背包满拒绝；死亡不清理背包与已装备
- 禁区：只写 plan 不写实现代码；不引入 PRD 之外的功能；UI 只定义逻辑层接口，不管美术资源

# 四类检查（缺一不可）

## A. 引用真实性（最高优先级，逐条做）
对 PLAN 中的**每一条**【文件:行号】引用：
- 打开对应文件，核对该行号是否指向 PLAN 所述内容；
- 核对 PLAN 描述的"现状"是否与代码一致（字段名、方法签名、行为描述）；
- 核对 PLAN 的"改后"是否落在正确的行、是否漏掉连带改动（如同一方法内的其他分支）。

**输出一张独立的"引用审计表"**：引用 → 属实/不符/未核实 → 不符点。行号超范围、文件不存在、内容对不上的，一律标"未核实"或"不属实"，**不得默认通过**。这是本次审查最重要的产出。

## A2. 与架构文档的一致性
以`Docs/项目/项目脚本架构文档.md`（R4版）为现有架构事实基准，核对PLAN架构陈述：
- PLAN §0「现状事实核查」的每一条，是否与架构文档一致；
- PLAN 对现有组件职责/层级/挂载点的描述（如相机挂载点、输入开关分层、Timeline 绑定链路）是否与架构文档一致；
- 架构文档明确标注的**边界与未接通项**，PLAN 是否误当成"已支持"（重点见下方抽查 8/9/10）。

不一致项一律列出，并给出裁决（代码为准）与"PLAN 改"或"架构文档回改"的建议。

## B. 与 PRD 及硬约束的一致性
- 逐条核对 PLAN 是否覆盖 PRD §4（交互方式）、§5（验收标准）、§6（集成点）的全部要求；
- 重点查：**硬约束是否被静默降级或改写**——例如把已拍板的数值改成"待确认"、把已定键位改回待定、把"必须实现"写成"挂点/占位"；
- 逐项核对PLAN §7：方向模式、↓选主栏、F/□、默认0.3秒长按、短按松开及↑1/↓2/←3/→4已批准并接输入，不退回待定。A12持械动作/多件手部装备、A13△+R1跨帧及多方向最终使用仲裁未决。原始E/△Down不能绕过短长按仲裁抢先拾取，S2c跨源快照仍未实现。
- 复核最新范围是否一致写回：WT-03保留实际重翻滚、删除体力要求；PO-01/PA-07保留编号标N/A。不得把用户明确移出本期的系统仍列为缺陷，也不得以日志/占位“通过”原验收；场景拾取与普通随身包使用仍须验证。

## C. 可执行性
- **阶段可编译性**：每个阶段结束时是否真的能编译并能运行？找出"先引用、后创建"的顺序错误（例如某阶段新增了调用，但被调类在后续阶段才建）；
- **依赖图自洽性**：S1..S10 的依赖标注是否与实际引用关系一致，是否遗漏依赖；PLAN 声称"S1/S2/S3 互不依赖可并行"是否成立；
- **AC 覆盖完整性**：独立数一遍 PRD §5 各表的编号总数，与 PLAN 声称的数字对照；列出**遗漏、多余、以及"合并同实现项后无法逐条追溯"**的条目；
- **数据流真实性**：PLAN §3 四条数据流中的每一步"调用方 → 被调方"，方法名/字段名是否在代码中真实存在；
- 是否引入了 PRD 之外的功能；是否写了实现代码（禁区违规）。

# 重点抽查（每条都要给出明确结论）
1. PLAN §0 的 5 条"代码事实"（F1`DoAction` 只取 `overlapEvents[0]`、F2 无体力系统、F3 手柄 action 绑 Triangle、F4 `WeaponData` 无 weight、F5 输入链 1 帧延迟）是否属实；
2. 开背包守卫「`PI.inputEnabled == true || IsOpen`」能否真正覆盖 AC-ED-01..04？**举出反例场景**（存在某状态既允许开背包、又应被拒绝，或反之）；
3. `DoAction` 优先级重构后，`StabFront`/`OpenBox`/`LeverUp` 三个分支的行为是否逐字保留（AC-INT-02/03 回归）？"取首个 Active 事件"的扫描逻辑是否与现有 `evt.Active` 闸门语义一致；
4. `CameraController` 视角段由 `FixedUpdate` 迁到 `Update`：
   - 是否遗漏原 `FixedUpdate` 中的其他职责（主相机位移与 `LookAt`、锁定转向）？
   - **挂载点校验**：该组件实际挂在 `CameraHandle/CameraPosition` 上（代码经两级 `transform.parent` 取到 CameraHandle / PlayerHandle），PLAN 的迁移描述是否与这一层级假设冲突（例如把 `camera.transform.position = transform.position` 的含义理解错）？
   - 迁移后有无行为丢失或帧率相关副作用；
5. `InputManager` 新增 `CopyPauseExemptInput` 与现有 `ClearOutput`/`CopyCameraInput` 的调用顺序是否冲突？暂停期 `InventoryToggleRequest` 的边沿是否真的能到达 `ActorController`（注意源脚本 `inputEnabled` 与代理层 `inputEnabled` 是两个字段）。另核对：架构文档指出 **`InputManager` 继承的 `CameraInputEnabled` 没有任何代码读取、也不向原始输入源同步**——PLAN 中"`CameraInputEnabled` 保持 true"一类表述是否有实际意义？AC-PA-03 的真实依赖链是否被 PLAN 描述准确；
6. S6 是否真的实现了"Equip/Swap 永不因背包满拒绝"（结合"容量无限"前提，指出该约束在实际代码里是否退化为无意义校验）；
7. **隐藏工作量**：PLAN 是否有"已解决"但实际需要新增资产或编辑器配置的项（如 Timeline 的 `rewardItem` 绑定、Input Manager 新增按键条目、Sword 的 `EquipmentData.asset`）？逐项列出并评估是否已在阶段任务中体现；
8. **`OpenBox`/`LeverUp` 的角色目标分支未接通**（架构文档明确：代码里虽按 `evt.actorManager != null` 算了目标位置/朝向，但始终把 `evt.interactiveObjectController` 传给 `InteractiveObjectController` 重载）：PLAN 重构 `DoAction` 优先级分流时，是否会把这条**未接通的角色分支**误当作"既有可用能力"而依赖它？优先级扫描遇到"挂在敌人身上的 OpenBox/LeverUp 事件"时的行为，PLAN 是否定义清楚（现有代码会传 null 目标）；
9. PLAN §0 的 F1（`DoAction` 只取 `overlapEvents[0]`）与架构文档 §5.4/§4.5 的描述是否一致？架构文档同时指出 `StabFront` **不校验朝向**、`OpenBox`/`LeverUp` 校验 90°——PLAN 的优先级重构是否保持了这一差异（不能统一加校验或统一去掉）；
10. PLAN 是否遗漏了架构文档登记、但会被背包系统触及的既有约束（例：`IsFall` 为未接入保留字段、`FSMClearSignals` 不发送跨层消息、`LockUnLockActorController` 只设 Animator `Lock` 参数而不直接锁 `inputEnabled`）——特别是最后一条：PLAN 的暂停时序若假设 Timeline 锁输入＝直接改 `inputEnabled`，即为错误。
11. 区别当前与规划：△+R1/Start尚未接，不将组合抑制说成已解决。检查当前长按/释放/禁用恢复是否幽灵交互，模式与普通方向是否双触发，方向按住是否重复/提前补发；Square是否只发当前格使用请求。↑1/↓2/←3/→4已批准；多方向最终仲裁/实际使用仍未实现。
12. 左右手均可装武器/盾牌是否贯穿数据兼容、工厂/资产、回滚、空手保护、事件与计重；是否把“工厂有L/R参数”误当成右手盾/左手武器战斗能力已完成。

# 输出格式
每条 = 【PLAN 章节/行号】+【原文引用】+【问题】+【证据（对照的 PRD 段落，或 代码文件:行号）】+【建议改法】

严重度：
- **P0**：与硬约束/PRD 冲突、引用不属实、阶段不可编译、AC 遗漏
- **P1**：歧义、依赖缺失、隐藏工作量导致实现分叉
- **P2**：措辞与一致性

只列问题，不要夸奖，不要复述 PLAN 内容。
最后给四样东西：
1. **引用审计表**（独立一节，覆盖全部【文件:行号】）
2. **架构一致性差异表**（PLAN 陈述 vs 架构文档，含裁决与"PLAN 改/文档回改"建议）
3. **总分（1-10）**
4. **最该先修的 3 条**

# 禁区
- 不提新功能、不给"更好的架构"建议、不重写方案
- 不以"我觉得应该"为标准；没有证据的判断必须标"推测"
- 不修改任何文件，只输出审查报告
- 不因 PLAN 写得详细就默认其引用属实

（提示词正文到此结束）
