# 01. 高频脚本每帧常驻 GC 分配与反射调用消除

- **优化日期**：2026-12-09
- **对应问题**：[00_优化前性能问题诊断报告.md](00_优化前性能问题诊断报告.md#问题-1高频脚本每帧持续产生托管内存垃圾gc-alloc)
- **涉及脚本**：
  - [GreatswordGripPose.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GreatswordGripPose.cs)
  - [OnGroundSensor.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/OnGroundSensor.cs)
  - [RootMotionController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/Controller/RootMotionController.cs)
  - [ActorController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/Controller/ActorController.cs)、[GolemEnemyController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GolemEnemyController.cs)、[GreatswordEnemyController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GreatswordEnemyController.cs)

---

## 一、打包基线定位证据（优化前）

在 Windows 独立打包基线（[优化前打包基线分析报告.md](优化前打包基线分析报告.md)，每份录像有效分析 1800 帧）中，扣除 `Development Build` 自带开发水印 `GUIUtility.BeginGUI()`（每帧 `368 B`）后，项目业务代码中的全部常驻每帧托管内存分配集中在以下 3 处：

| 来源方法 | 触发频率 | 优化前实测分配（打包基线） | 1800 帧区间累计 |
| :--- | :--- | :--- | :--- |
| `GreatswordShoulderCarry.LateUpdate()` → `GreatswordGripPose.BlendedWeight()` | 每渲染帧 | 固定 **`102 B` / 帧**（墓地与石像均持续触发） | **`179.3 KB`** |
| `OnGroundSensor.FixedUpdate()` | 每物理帧（50 Hz） | 单帧最高 **`208 ~ 232 B`** | **`50.8 ~ 75.5 KB`** |
| `RootMotionController.OnAnimatorMove()` 及 `OnUpdateRootMotion` 子调用 | 每物理帧（50 Hz） | 单帧最高 **`84 ~ 112 B`**（含子调用） | **`20.5 ~ 36.5 KB`** |

在首领战基线中，持续累积的托管垃圾共触发 `2` 次 `GC.Collect`（最重单次停顿 **`2.99 ms`**）。

---

## 二、根因与具体改动

### 1. 大剑握姿查询复用列表与名称缓存（[GreatswordGripPose.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GreatswordGripPose.cs)）
- **根因**：`GreatswordShoulderCarry.LateUpdate()` 每帧通过 `ReadParryCounterRecoveryWeight()` 调用静态方法 `BlendedWeight()`。该方法调用无缓冲重载 `animator.GetCurrentAnimatorClipInfo(0)` / `GetNextAnimatorClipInfo(0)`（每次分配新数组），并在循环中读取 `clip.clip.name`（Unity 每次读取 `Object.name` 均从底层复制新字符串）。
- **改动**：
  - 新增静态复用列表 `sharedClipBuffer`、静态片段名缓存字典 `sharedClipNames` 与静态委托字段 `parryCounterRecoveryMeasure`；
  - `BlendedWeight()` 改用零分配重载 `animator.GetCurrentAnimatorClipInfo(0, sharedClipBuffer)` 与 `GetNextAnimatorClipInfo(0, sharedClipBuffer)`，按 `for` 循环遍历并从 `sharedClipNames` 读取缓存名称。

### 2. 接地检测消除临时数组与反射通知（[OnGroundSensor.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/OnGroundSensor.cs)）
- **根因**：玩家与非玩家分支每物理帧均调用 `LayerMask.GetMask("Ground")`（`params string[]` 临时数组分配）；非玩家分支仅需布尔结果却调用 `Physics.OverlapCapsule`（每次分配 `Collider[]` 数组），随后以 `SendMessageUpwards("IsGround" / "IsNotGround")` 做字符串反射通知。
- **改动**：
  - 在 `Awake()` 中一次性缓存 `groundLayerMask` 与 `actorController = GetComponentInParent<ActorController>()`；
  - 非玩家分支将 `Physics.OverlapCapsule` 替换为无分配的 `Physics.CheckCapsule(point1, point2, radius, groundLayerMask)`，并直接调用 `actorController.IsGround()` / `actorController.IsNotGround()`。

### 3. 根运动同步消除 `Vector3` 装箱与反射（[RootMotionController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/Controller/RootMotionController.cs) 等）
- **根因**：`OnAnimatorMove()` 每动画物理帧将值类型 `animator.deltaPosition` 强转为 `(object)` 装箱，并通过 `SendMessageUpwards("OnUpdateRootMotion", ...)` 反射分发给父物体，接收方再拆箱回 `Vector3`。
- **改动**：
  - 在 `RootMotionController.Awake()` 缓存 `actorController = GetComponentInParent<ActorController>()`；
  - 将 [ActorController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/Controller/ActorController.cs)、[GolemEnemyController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GolemEnemyController.cs)、[GreatswordEnemyController.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Scripts/EnemyAI/GreatswordEnemyController.cs) 的 `OnUpdateRootMotion` 参数类型统一改为强类型 `Vector3`；
  - `OnAnimatorMove()` 直接调用 `actorController.OnUpdateRootMotion(animator.deltaPosition)`，彻底消除装箱、拆箱与字符串反射。

---

## 三、验证记录

- **独立代码编译检查**：已使用 Unity `6000.4.10f1` 内置 Roslyn 编译器与 `Assembly-CSharp.csproj` 全部编译宏完成全量 `Assembly-CSharp` 独立编译检查，退出码为 `0`（0 错误）。
- **调用方核对**：已检索全部 `Assets` 脚本，确认 `IsGround` / `IsNotGround` 与 `OnUpdateRootMotion` 的所有调用与实现均已同步为强类型直接调用。
- **Unity 独立包终极复测结果（2026-12-10，见 [优化后打包基线分析报告.md](优化后打包基线分析报告.md)）**：
  - 在 `After_01_Cemetery`、`After_02_Golem`、`After_03_Boss` 三份独立包录像中，`GreatswordShoulderCarry.LateUpdate()` 与 `OnGroundSensor.FixedUpdate()` 均已从 GC 排行榜彻底消失（`0 B`），且 `OnGroundSensor.FixedUpdate()` 平均耗时从 `0.016 ms` 降至 `0.007 ~ 0.009 ms`；
  - `RootMotionController.OnAnimatorMove()` 在墓地与石像点位全程 `0 B`，装箱与 `SendMessageUpwards` 反射分配已 100% 消除；
  - 扣除 `Development Build` 自带界面水印 `GUIUtility.BeginGUI`（`368 B/帧`）与 URP `DebugUpdater`（`31 B`）后，项目业务代码常规每帧 GC 已降至 **`0 B`**，首领战全程 `GC.Collect` 从 `2` 次降至 **`0` 次**。

### 前后对比数据（独立包实测）

| 指标 | 优化前（打包基线） | 优化后（打包实测） | 实测优化幅度 |
| :--- | :--- | :--- | :--- |
| `GreatswordShoulderCarry.LateUpdate()` 单帧 GC | `102 B`（1800 帧 `179.3 KB`） | **`0 B`（累计 `0 B`）** | **`-100%`（彻底清零）** |
| `OnGroundSensor.FixedUpdate()` 单物理帧峰值 GC | `208 ~ 232 B`（累计 `50.8 ~ 75.5 KB`） | **`0 B`（累计 `0 B`）** | **`-100%`（彻底清零）** |
| `RootMotionController.OnAnimatorMove()` 装箱/反射 GC | `84 ~ 112 B`（区间 `20.5 ~ 36.5 KB`） | **墓地/石像 `0 B`**（首领战子调用仅余 `6.5 KB`） | **装箱与反射 `-100%`**（总计 `-82.2% ~ -100%`） |
| 常规每帧总 GC（含开发包 `GUIUtility` 固定 `368 B`） | `551 ~ 592 B / 帧` | **`390 ~ 409 B / 帧`**（业务代码常规 **`0 B`**） | **业务代码常驻每帧 GC 归零** |
| 首领战 `GC.Collect` 次数 / 最大停顿 | `2` 次 / `2.99 ms` | **`0` 次 / `0.00 ms`** | **`-100%`（零垃圾回收停顿）** |

---

## 四、简历撰写素材参考（已填入打包实测数据）

- 基于独立 `Development Build` + Unity Profiler 定位主线程高频托管内存分配链路，消除 3 处常驻 GC 热点：`GreatswordGripPose.BlendedWeight` 复用静态 `List<AnimatorClipInfo>` 与片段名字典缓存（消除 `102 B/帧`）、`OnGroundSensor.FixedUpdate` 缓存 `LayerMask` 并以 `Physics.CheckCapsule` 替代 `OverlapCapsule`（消除 `232 B/物理帧`）、`RootMotionController.OnAnimatorMove` 以强类型直接调用替代 `Vector3` 装箱与 `SendMessageUpwards` 反射，实现业务脚本常规每帧 **`0 B` GC 分配**，将首领战 `GC.Collect` 停顿由 `2 次（最大 2.99 ms）` 降至 **`0 次`**。
