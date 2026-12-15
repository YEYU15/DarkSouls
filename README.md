# 又是类魂（Yet Another Soulslike）

![又是类魂](Assets/Art/Textures/UI/TitleScreenBackdrop.png)

基于 **Unity 6（`6000.4.10f1`）** 与 **Universal Render Pipeline（URP）** 独立开发的第三人称类魂动作角色扮演游戏（ARPG）原型，包含完整的可玩关卡循环、标题与多存档界面、篝火休息与传送、双人处决演出、行为树首领战、数据驱动背包换装、屏幕空间高度雾与死亡消融渲染效果，以及基于独立打包实测的性能优化实践。

- **实机演示视频（Bilibili）**：https://www.bilibili.com/video/BV1kYCRznExR
- **开发引擎**：Unity `6000.4.10f1`（URP `17.4.0` / Input System `1.19.0` / AI Navigation `2.0.12` / Timeline `1.8.12`）

---

## 核心功能模块

### 1. 输入系统与角色动作状态机
- 同时接入键盘鼠标与 PlayStation 手柄两个输入源，输入管理器在运行期按最近有效输入自动切换界面按键提示。
- 实现三段轻击连招、重击、举盾防御、弹反、翻滚、疾跑、目标锁定、独立跳跃以及单双手武器切换。
- 通过动画状态机分层控制与攻击输入缓冲处理连段衔接，修复了重击触发与转向状态冲突等问题。

### 2. 战斗判定与双人交互演出
- 由动画事件驱动武器伤害盒开关，沿相邻两帧剑刃移动路径补充胶囊检测并过滤单次挥砍的重复命中，避免高攻速下漏判或单刀多次扣血。
- 基于 Unity Timeline 与 `PlayableGraph` 实现正面弹反处决、背后背刺、开启宝箱与拉动机关的同步演出；运行期克隆时间轴资产并动态绑定角色轨道，通过独立解绑攻击者动画轨道支持玩家在敌人起身阶段提前恢复操作。

### 3. 多形态敌人与 Boss 人工智能
- 结合 **Behavior Designer** 行为树与导航网格（`NavMesh`）拆分感知、决策与动作执行层，避免 `NavMeshAgent` 与动作游戏根运动、刚体物理冲突。
- **石像敌人**：支持近战连招、远程抛石、独立韧性条与破韧硬直打断，以及砸地碎裂与冲击视觉反馈。
- **大剑首领（Boss）**：支持地面与空中双形态切换、候选招式防重复抽取、侧闪与绕行换位，并在二阶段通过动画事件与地表射线检测触发大剑点燃、挥砍火焰与触地火焰效果。

### 4. URP 渲染与特效
- **屏幕空间高度雾**：自定义 `ScriptableRendererFeature`（`HeightFogFeature`）与 `HeightFog.shader`，根据相机深度重建世界坐标实现随高度与距离衰减的大气雾效。
- **角色死亡消融与余烬**：编写 `CharacterDissolve.shader` 实现噪声消融与亮边燃烧效果，借助 `MaterialPropertyBlock` 统一驱动多部位材质进度，并结合蒙皮采样发射边缘余烬粒子。
- **环境与战斗特效**：包含篝火火焰着色器（`BonfireFlame.shader`）、命中血液与地面血迹、动态全景天空与环境材质。

### 5. 数据驱动背包、换装与多槽位安全存档
- 使用 `ScriptableObject` 定义物品静态配置，将运行时库存格子、装备状态与业务校验抽离为纯 C# 领域类，界面订阅事件自动刷新；在增删、换装及事件通知期间禁止嵌套修改库存，防止重入导致物品丢失或重复。
- 支持分类筛选、装备拖拽与右键穿脱、快捷栏绑定、锁定保护以及按数量丢弃并在场景中重新拾回。
- 提供独立标题界面与三栏多存档槽位管理，并在正式关卡中接入三座篝火（墓地、石像、教堂门前）的点燃、休息刷新、复活与互相传送功能。
- 存档按物品编号与场景唯一键保存背包、拾取物、宝箱、拉杆、篝火与动态丢弃物；写档由后台线程先写临时文件并强制刷盘，再原子替换正式存档并保留旧备份，支持正式档损坏时自动回退。

### 6. AssetBundle 与 xLua 热更新验证模块
- 位于 `Assets/Scripts/HotUpdate/`，完整实现清单校验、SHA-256 指纹比对、三处本地复用与增量下载、以及内置版本 / 最近启用版本 / 回退版本三级本地兜底。
- 新版本采用独立候选 `AssetBundle` 与临时 `LuaEnv` 双缓冲试加载，试跑通过后再切换静态引用、通知界面刷新并按顺序释放旧资源。
- 正式游玩默认关闭自动启动钩子以保持物品原始显示，保留 `HotUpdateChecker.CheckOnStartup()` 演示入口。

---

## 性能优化实测（Unity 6 / URP 独立包基线）

在 Windows 64 位独立 `Development Build` 下连接 Unity Profiler，于 `Cemetery_Of_Ash` 关卡三个固定点位各采样 `1,800` 帧（合计 `5,400` 帧）完成优化前后对照（详见 [性能优化实测对比报告](Docs/性能优化/06_优化前后打包实测终极对比与简历总结.md)）：

| 实测指标 | 优化前 | 优化后 | 变化幅度 |
| :--- | :--- | :--- | :--- |
| 常驻贴图显存（`Texture Memory`） | `2.75 ~ 2.85 GB` | `806.54 ~ 997.42 MB` | **-65.8% ~ -71.4%** |
| Unity 总使用内存（`Total Used Memory`） | `3.69 ~ 3.79 GB` | `1.70 ~ 1.89 GB` | **-50.1% ~ -53.9%** |
| 极端视角峰值三角面数 | `19.07M ~ 19.47M` | `11.08M ~ 12.54M` | **-34.2% ~ -43.1%** |
| 峰值 SRP Draw Calls | `5,582 ~ 6,294` | `1,931 ~ 2,415` | **-56.7% ~ -69.3%** |
| 离屏可见蒙皮峰值（`Visible Skinned`） | `53` | `7` | **-86.8%** |
| 业务脚本常驻每帧托管内存分配（GC Alloc） | `551 ~ 592 B / 帧`（含水印） | 常规每帧 **`0 B`**（首领战 `GC.Collect` 0 次） | **业务常驻 GC 清零** |
| 首领死亡消融协程单帧峰值 | `23.83 ms` | `3.95 ms`（分 4 帧预热与缓冲复用） | **-83.4%** |
| 首领战主线程活跃 CPU 峰值 | `29.34 ms` | `9.19 ms` | **-68.7%** |
| 未压缩 Shader 二进制总大小 | `48.57 MB` | `23.20 MB`（`URP/Lit` 变体数减半） | **-52.2%** |

---

## 主要场景与目录结构

### 构建场景顺序（`ProjectSettings/EditorBuildSettings.asset`）
1. `Assets/Scenes/TitleScreen.unity` — 独立开始主界面与三栏多存档入口
2. `Assets/Scenes/Levels/Cemetery_Of_Ash.unity` — 灰烬墓地正式可玩关卡（含三座篝火、石像与大剑 Boss 战）
3. `Assets/Scenes/Levels/Cemetery_Nave.unity` — 教堂中殿场景
4. `Assets/UnityDefaults/Scenes/SampleScene.unity` — 早期基础功能与动作验证场景

### 目录概览
```text
Assets/
├── Art/                 # 角色、武器、篝火、环境材质、贴图、动画控制器与预制体
├── Data/                # ScriptableObject 物品与防具配置资产
├── Editor/              # 标题、篝火、主菜单与精简打包编辑器工具
├── Resources/           # 运行时按名称加载的武器、防具与配置资源
├── Scenes/              # 标题场景与正式关卡场景
├── Scripts/
│   ├── Controller/      # 玩家、敌人共用角色控制器与动作输入处理
│   ├── Effects/         # 消融、余烬、血液、篝火与 Boss 二阶段特效控制
│   ├── EnemyAI/         # BehaviorTree / Combat / Controllers / Effects / Pose / Editor
│   ├── FSM/             # Animator 状态机回调脚本
│   ├── HotUpdate/       # AssetBundle 与 xLua 热更新检查与试加载模块
│   ├── Input/           # 键盘鼠标与手柄两个输入源管理与背包输入缓冲
│   ├── Inventory/       # 纯 C# 库存/装备核心类与 UGUI 多级背包界面
│   ├── Manager/         # 角色、战斗、武器、状态、交互与界面总控管理器
│   ├── Rendering/       # URP 自定义 ScriptableRendererFeature（高度雾等）
│   ├── Save/            # 多槽位安全存档、篝火目录与场景状态恢复
│   ├── Timeline/        # 双人处决、背刺与交互演出绑定及提前脱身控制
│   ├── UI/              # 标题界面、篝火休息传送界面与快捷传送 HUD
│   └── Wardrobe/        # 角色换装挂载与外观同步
├── Shaders/             # URP 自定义着色器（高度雾、消融、火焰、环境与粒子）
└── ShaderLearning/      # 分阶段着色器学习副本与实验场景（独立于正式代码）
Docs/                    # 各模块开发文档、架构记录与性能优化实测报告
```

---

## 运行说明

1. 使用 **Unity `6000.4.10f1`** 打开本工程根目录。
2. 在 Unity 编辑器中打开 `Assets/Scenes/TitleScreen.unity`（从完整标题与存档流程进入）或直接打开 `Assets/Scenes/Levels/Cemetery_Of_Ash.unity` 进入主关卡试玩。
3. 支持键盘鼠标与 PlayStation 手柄即插即用，按键提示会随当前输入设备自动切换。
4. 为控制仓库体积，`.gitignore` 默认忽略 `Assets/ThirdParty/` 与 `Assets/Nephilite Studios/` 下未被关卡引用的素材文件，当前关卡与角色实际依赖的第三方资源及其 `.meta` 均已显式纳入 Git 版本管理。

---

## 更多文档

- [内部开发与分节学习文档入口](Docs/README.md)
- [性能优化实测对比报告](Docs/性能优化/06_优化前后打包实测终极对比与简历总结.md)
- [项目协作与编码约定](AGENTS.md)
