# Shader阶段开发任务

## 当前目标与进度（2026-10-21）

学习源码已按用户要求集中到[学习脚本目录](../../../../Assets/ShaderLearning/Scripts)和[学习Shader目录](../../../../Assets/ShaderLearning/Shaders)，与正式Effects目录分开。源码、用户注释与meta的GUID保留；旧学习场景继续引用相同GUID，Unity重导入后的实际运行由用户确认。

当前以学习Shader为主，使用ShaderLab与HLSL，先在练习模型上实现敌人死亡消融所需的部分，再接入真实战斗。用户已明确不希望敌人受击时变色，取消受击闪白、闪红的学习实现。

最终希望看到：攻击实际命中时有血液飞溅；敌人死亡动画后，身体逐渐消融，边缘呈现余烬亮色，并有火星飞散。这个最终目标分阶段完成，不把它们一次性塞进当前学习批次。

2026-10-20用户明确时间有限：后续优先使用Unity、URP与项目已有能力，只为实际效果缺口编写代码。取消手写Bloom及其S7a亮部提取练习，不为学习RenderGraph单独增加功能；以后确有自定义渲染需求时再学必要部分。已完成的消融、余烬、阴影同步和火星保留。

| 后续候选 | 取舍 |
| --- | --- |
| Bloom光晕 | 使用原生Volume Bloom，跳过手写亮部提取、降采样、模糊与合成 |
| 调色、曝光、白平衡、Tonemapping | 使用原生Volume，不另写后处理Shader |
| 受击或低血量暗角 | 若以后需要，只驱动原生Vignette颜色、强度或Volume权重；当前不新增需求 |
| 背包景深和暗角 | 若以后需要，复用Depth Of Field与Vignette；景深不等于任意整屏均匀模糊，先确认实际视觉需求 |
| 运动模糊、色差、镜头畸变 | 需要时直接配置原生Volume，不列为必做效果 |
| SSAO、基础灯光与基础雾 | 优先使用原生Renderer Feature、Light、光照探针与Lighting/RenderSettings；自定义材质只补实际需要的接入 |
| 锁定描边 | 保留候选，先确认现有锁定提示是否足够，再评估原生Renderer Feature与最少量Shader，不预设手写整套Pass |
| 体积光等额外效果 | 当前不安排；原生功能未覆盖也不自动成为开发任务 |

值得保留的实际缺口是死亡消融时序、各敌人独立材质进度、实际命中后的血液触发，以及场景刷新后的恢复。粒子运动、颜色和寿命继续交给原生Particle System；只写玩法触发与必要的效果逻辑。当前只调整路线，不自动接入战斗流程。

用户进一步要求先把学习效果整理为正式版本，再接入敌人死亡。正式文件使用不带阶段编号的类名与资产名，不引用Learning运行代码；迁入用户讲解注释并去掉“S几新增”前缀。原生Volume调节作为单独开发阶段保留，取消的是手写后处理算法。

| 阶段 | 学习或开发内容 | 当前状态 |
| --- | --- | --- |
| S1 纯色 | 顶点与片元入口、材质颜色 | 用户反馈测试正常，见[S1学习](../学习/Shader_S1_纯色入门_分节学习.md) |
| S2 贴图与UV | 采样、颜色相乘、平铺和偏移 | 源码与材质已添加；用户反馈大概看懂，未单独确认全部Unity操作，见[S2学习](../学习/Shader_S2_贴图与UV_分节学习.md) |
| S3 基础消融 | 灰度噪声、阈值、clip | 已添加练习资产；用户反馈大概看懂，Unity编译和显示未单独确认，见[S3学习](../学习/Shader_S3_基础消融_分节学习.md) |
| S4 余烬边缘 | 根据噪声与阈值的差值找出窄边，控制边缘颜色与亮度 | 已添加独立Shader与材质，离线边界检查通过；Unity显示与学习待反馈，见[S4学习](../学习/Shader_S4_余烬边缘_分节学习.md) |
| S4b 燃烧渐变 | 柔和热量、冷热配色、局部焦化、加法发光与稳定轮廓下的轻微闪动 | 按用户对真实感的反馈新增；独立数值检查通过，Shader编译与视觉效果待用户验证，见[S4b学习](../学习/Shader_S4b_燃烧渐变_分节学习.md) |
| 噪声生成工具 | 可调种子、分辨率、网格与细节层数，生成新灰度PNG | 编辑器代码独立Unity引用编译、实际数值类检查通过；Unity窗口与导入流程待验证，见[工具学习](../学习/Shader_噪声生成工具_分节学习.md) |
| S4c HDR与原生后处理 | 固定材质和视角，比较HDR、Bloom及None/Neutral/ACES | 已创建练习资产并通过静态检查；用户反馈大概看懂，Unity视觉与性能记录未单独确认，见[S4c学习](../学习/Shader_S4c_HDR_Bloom_Tonemapping_分节学习.md) |
| S5a 主光照与模型法线 | 法线空间变换、主光照方向、基础漫反射，余烬独立相加 | 静态检查通过；用户于2026-10-19反馈“S5a验证完了”，记录为Unity验证完成，学习理解另按反馈记录，见[S5a学习](../学习/Shader_S5a_主光照与法线_分节学习.md) |
| S5b-1 阴影与消融 | 接收与投射主方向光阴影，让阴影遵循相同消融裁剪 | 用户反馈“大概测试完了”并批准进入S5b-2；逐项实验、截图与学习理解不扩大为全部确认，见[S5b-1学习](../学习/Shader_S5b1_阴影与消融_分节学习.md) |
| S5b-2 相机深度与法线 | 按当前SSAO需求增加DepthNormalsOnly，同步消融裁剪 | 用户反馈“大概看懂了”“大概没问题”，分别记录为初步理解与初步测试反馈，见[S5b-2学习](../学习/Shader_S5b2_相机深度与法线_分节学习.md) |
| S5c第一批：角色身体材质 | 核对真实敌人，仅替换一个不透明身体网格并观察蒙皮动画 | 用户按手动替换mesh1教程反馈“没问题”，未据此补写所有动画和Pass检查结果，见[S5c学习](../学习/Shader_S5c_角色身体材质_分节学习.md) |
| S5c第二批：身体与装备统一进度 | 为当前启用部位配置消融材质，用C#统一写入进度 | 离线行为检查、独立Unity引用编译及资产检查通过；用户于2026-10-19确认脚本已挂载，并反馈“验证完了，没问题”，记录为Unity验证完成，见[S5c2学习](../学习/Shader_S5c2_统一消融进度_分节学习.md) |
| S6a 火星粒子基础 | 原生粒子运动和寿命颜色、顶点颜色传递、柔边亮点与加法混合 | 用户于2026-10-19明确反馈“S6a已经看懂且验证了”，记录为学习理解与Unity验证完成，见[S6a学习](../学习/Shader_S6a_火星粒子基础_分节学习.md) |
| S6b 角色表面火星 | 从mesh1蒙皮表面发射，使用统一消融进度开关发射 | 独立Unity引用编译与离线检查通过；用户于2026-10-19反馈“测试了，没问题”，记录为Unity验证通过，见[S6b学习](../学习/Shader_S6b_角色表面火星_分节学习.md) |
| S6c 消融边缘火星 | 蒙皮表面候选点按同源噪声、阈值和宽度筛选后直接Emit | 原生Shape遮罩筛选在用户Unity测试中未正常发射，已改为直接取样；用户确认发射恢复，出生位置预览“大致沿着余烬窄带”，见[S6c学习](../学习/Shader_S6c_消融边缘火星_分节学习.md) |
| S6d 自动播放消融 | 点击播放后按秒推进统一进度，支持重置和重播 | 用户于2026-10-20反馈“看懂了”“验证完了”，记录为学习理解与Unity验证完成，见[S6d学习](../学习/Shader_S6d_自动播放消融_分节学习.md) |
| S6e 余烬外观与运动 | 不规则炭屑图集、亮暗与寿命差异、逐渐缩小、Noise漂移和轻微速度拉伸 | 用户反馈“大概看懂了”，随后确认“验证了”，记录为初步理解与Unity验证完成，见[S6e学习](../学习/Shader_S6e_余烬外观与运动_分节学习.md) |
| 正式版整理（死亡接入前） | 合并为正式角色消融与余烬组件，保留讲解注释，资产独立命名 | 已新建代码和双角色预览场景，独立编译与离线检查通过；用户反馈“验证完了”，记录为正式版本Unity验证完成，见[正式版整理](../学习/Shader_正式消融与余烬_整理与验证.md) |
| S7 敌人死亡接入 | 用正式代码驱动死亡动画后的消融、火星及刷新恢复 | 已接入SampleScene敌人；用户随后反馈“没问题了”并批准进入S8，不补写逐项截图或性能结果，见[S7学习](../学习/Shader_S7_敌人死亡接入_分节学习.md) |
| S8 命中血液 | 实际造成伤害后，在命中位置触发原生血液粒子 | 已接入玩家和敌人；脚本编译与离线检查通过，用户反馈“验证完了”，记录为S8的Unity验证完成，见[S8学习](../学习/Shader_S8_命中血液_分节学习.md) |
| S8b 喷溅调整与地面血迹 | 参考武器挥动方向、缩小血滴、实际落点留下16种短暂血迹 | 已实现并通过方向、扣血入口、独立编译与素材检查；Unity观感和贴地待用户验证，见[S8b学习](../学习/Shader_S8b_喷溅方向与地面血迹_分节学习.md) |
| S9 命中停顿 | 已取消 | 2026-10-20用户确认不需要，已撤回代码、场景组件与学习文件，保留血液和其他效果 |
| S10 原生Volume画面调节 | 配置Bloom、曝光、调色与Tonemapping，结合消融、火星和血液观察效果 | 用户已认可独立预览的Neutral与增强Bloom；参数及冷暗灯光已接入正式SampleScene，资产与引用检查通过，正式实战观感待用户验证；绘制观察与Profiler合并安排在可玩流程成型后，见[S10验证](../学习/Shader_S10_独立画面验证_分节学习.md) |
| 跳过：手写简化Bloom | 使用原生Volume Bloom满足光晕需求 | 用户于2026-10-20取消重复实现；S7a亮部提取未开始，RenderGraph按实际需求再学 |
| 候选：锁定描边 | 目标筛选、自定义渲染Pass等 | 保留路线图候选，当前不实施 |

## 1. S3：先学会哪些位置消失

- 从S2的贴图采样继续，新增一张按数值读取的灰度噪声图。
- 在片元阶段比较噪声与阈值，使用`clip`裁掉选中的片元。
- 先在材质Inspector中手动调整`Dissolve Amount`：0保留完整模型，1完全消失，中间值出现逐渐扩大的缺口；进度降低时恢复。
- 保留下来的片元继续显示原来的颜色贴图。本轮仍是无光照练习，不替换敌人正式材质。
- 新增[S3_Dissolve.shader](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)、[S3_Dissolve.mat](../../../../Assets/ShaderLearning/Materials/S3_Dissolve.mat)和[LearningDissolveNoise.png](../../../../Assets/ShaderLearning/Textures/LearningDissolveNoise.png)。S1、S2源码与材质、现有场景保持原样。

本轮没有命中停顿、血液、火星、自动播放脚本或死亡入口修改。余烬亮边单独留给S4，每批集中理解少量新概念。

检查记录：材质引用、文档链接与新增文件已静态核对；[S3离线检查脚本](../../../../.workbuddy/validation/shader-s3/CheckDissolve.ps1)验证阈值范围、噪声尺寸与灰度采样、保留数量随进度递减、0完整保留及1完全裁掉，通过。此检查没有编译Shader，也没有运行Unity场景；Unity显示结果仍等待用户反馈。

## 2. S4：再学消融边缘怎样发亮

- 复用S3的噪声和阈值，提取尚未被裁掉、但靠近消失边界的一小段区域。
- 提供边缘宽度、余烬颜色与亮度参数，先手动观察效果。
- 区分Shader输出较亮的颜色与后处理Bloom产生的光晕，按实际效果决定是否开启Bloom。
- 本阶段的模型边缘发亮不代表已经生成向外飞散的火星，火星由后续粒子阶段完成。

2026-10-18交付：新增[S4_EmberDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S4_EmberDissolve.shader)与[S4_EmberDissolve.mat](../../../../Assets/ShaderLearning/Materials/S4_EmberDissolve.mat)，沿用S3的噪声、阈值与clip，在保留区域中用step选出窄带，再用lerp选择原图或余烬颜色。进度0不显示亮边；宽度0关闭亮边；亮度0得到黑色边缘。当前不修改Bloom、相机、Volume或正式场景。

学习材质已统一移入`Assets/ShaderLearning/Materials`：S1、S2、S3材质与对应meta的移动前后哈希一致，原参数和GUID保留；本课S4材质直接放入该目录。学习文档中的材质路径已同步更新，其他材质、物理材质和后处理配置保留原位置。

学习Shader也已统一移入`Assets/ShaderLearning/Shaders`，文件名按阶段编号：`S1_SolidColor.shader`、`S2_Texture.shader`、`S3_Dissolve.shader`、`S4_EmberDissolve.shader`。材质中的Shader菜单名称同步使用S1到S4前缀；Shader的meta与GUID保留，除名称声明外的代码和已有学习注释不变。学习文档与离线检查脚本已更新路径，学习材质内容与引用保持不变。

学习材质随后同步编号为`S1_SolidColor.mat`、`S2_Texture.mat`、`S3_Dissolve.mat`、`S4_EmberDissolve.mat`，仍位于`Assets/ShaderLearning/Materials`。材质显示名称与文件名一致，除名称外的参数和Shader引用保留，meta与GUID保持不变，学习文档已更新。

检查记录：[S4离线检查](../../../../.workbuddy/validation/shader-s4/CheckEmberEdge.ps1)覆盖裁剪区、色带边界、零宽度、起始状态和消融两端，通过；材质引用与文档链接已静态核对。没有执行Unity Shader编译或场景显示验证，用户操作步骤见[S4学习第6节](../学习/Shader_S4_余烬边缘_分节学习.md#6-在unity中配置并观察)。

## 3. S4b与噪声生成：先改善消融表现，再进入光照

用户反馈纯色硬边缺少真实感，并要求噪声自动生成工具。本轮保留S4与既有学习注释，新建[S4b Shader](../../../../Assets/ShaderLearning/Shaders/S4b_BurningDissolve.shader)、[S4b材质](../../../../Assets/ShaderLearning/Materials/S4b_BurningDissolve.mat)、[细节噪声](../../../../Assets/ShaderLearning/Textures/LearningDissolveNoise_Detail.png)和[生成窗口](../../../../Assets/Editor/DissolveNoiseGeneratorWindow.cs)，不直接进入S5。

实现：smoothstep连续衰减、浅黄到橙红配色、局部压暗原图、加法发光；时间只驱动发光亮度，不移动clip噪声。保留进度0完整、1消失。2026-10-19按用户要求将Edge Width与Char Width的滑动条下限改为0.001，直接使用参数，取消max兜底和零宽度关闭判断；现有材质宽度0.06、0.08有效，不需要修改。没有把Fresnel、等像素宽度、裁剪抗锯齿或后处理场景改动捆绑进本轮。

外部建议的适用性与纠正记录在[S4b学习第1节](../学习/Shader_S4b_燃烧渐变_分节学习.md#1-先判断外部建议中的适用范围)。特别区分颜色平滑与clip轮廓抗锯齿、HDR显示与Bloom扩散，避免把风格改进描述成物理模拟。

生成工具位于`Tools/Shader Learning/Generate Dissolve Noise`，每次创建新资产，不覆盖原噪声或自动更换材质。S4b默认使用实际生成算法输出的256分辨率、种子20261018、8格、3层噪声；原S3、S4材质和噪声保留。

检查记录：[RunChecks.ps1](../../../../.workbuddy/validation/shader-s4b/RunChecks.ps1)已对新编辑器文件完成独立Unity引用编译，并检查实际噪声算法的参数复现、周期边界及插值，以及Shader公式的渐变、两端与稳定裁剪路径。没有运行Unity窗口、PNG导入、Shader编译或游戏场景，实际效果与学习待用户反馈。

## 4. S4c：先做HDR、Bloom与Tonemapping对照

用户希望demo的技术逐步靠近渲染方向。当时安排先使用原生后处理建立对照，再补光照和阴影、火星粒子，之后学习手写简化Bloom。2026-10-20已按用户时间约束取消手写Bloom，后处理复用原生组件；原有S4c对照学习保留，实际效果需要测量时再记录Pass与GPU耗时。

新增[S4c练习场景](../../../../Assets/ShaderLearning/Scenes/S4c_HDRBloomTonemapping.unity)、[纯色倍率Shader](../../../../Assets/ShaderLearning/Shaders/S4c_HDRColor.shader)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S4c_PostProcessing.asset)。四块白色样片输出0.25、1、4、8，球体复制S4b材质并将消融进度固定为0.5、闪动强度设为0。使用固定正交相机与无光照材质，集中比较颜色如何显示。

Profile明确覆盖项目默认的曝光、白平衡、Lift/Gamma/Gain、饱和度、暗角和运动模糊，避免默认调色干扰。实验保持参数覆盖勾选，用Bloom Intensity 0/0.35及Tonemapping Mode切换。项目PC管线已有HDR渲染，当前LDR颜色分级路径也支持Tonemapping，无需改正式场景和管线资产。

静态检查脚本位于[CheckLab.ps1](../../../../.workbuddy/validation/shader-s4c/CheckLab.ps1)。Unity导入、Shader编译、六组视觉对照、Frame Debugger和GPU数据待用户执行；操作与记录表见[S4c学习](../学习/Shader_S4c_HDR_Bloom_Tonemapping_分节学习.md)。本次没有新增运行脚本，也没有接入粒子、主光照或自定义Pass。

## 5. S5a：先让表面接受主光照

用户已批准先做主光照与模型法线。新增[S5a Shader](../../../../Assets/ShaderLearning/Shaders/S5a_MainLightDissolve.shader)、[材质](../../../../Assets/ShaderLearning/Materials/S5a_MainLightDissolve.mat)、[双球对照场景](../../../../Assets/ShaderLearning/Scenes/S5a_MainLightDissolve.unity)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S5a_PostProcessing.asset)。左球继续使用S4b无光照材质，右球使用本课Shader，初始消融进度同为0.5、闪动关闭。场景固定Neutral、曝光0、Bloom Intensity 0，使用一盏白色方向光观察直接光。

沿用S4b噪声、裁剪、焦化和余烬计算；新增顶点法线读取与世界空间变换，在片元阶段归一化法线，读取GetMainLight，使用饱和点积计算Lambert式直接漫反射。只有底色乘灯光，自发光最后独立相加。PC Renderer当前使用Forward+，新Pass使用UniversalForwardOnly与对应的_CLUSTER_LIGHT_LOOP编译选项。

本批没有环境光、镜面高光、阴影采样、投影Pass或法线贴图，背光表面很暗是当前学习模型的结果。没有改正式场景、管线资产或旧学习Shader。静态检查见[CheckMainLight.ps1](../../../../.workbuddy/validation/shader-s5a/CheckMainLight.ps1)。用户于2026-10-19反馈“S5a验证完了”，记录为Unity验证完成；没有据此补写逐项实验截图或学习理解结论。操作步骤仍见[S5a学习](../学习/Shader_S5a_主光照与法线_分节学习.md)。

### 5.1 S5b-1：主方向光阴影与消融同步

用户已批准开始S5b-1。新增[S5b1 Shader](../../../../Assets/ShaderLearning/Shaders/S5b1_ShadowDissolve.shader)、[球体材质](../../../../Assets/ShaderLearning/Materials/S5b1_ShadowDissolve.mat)、[地面与方块材质](../../../../Assets/ShaderLearning/Materials/S5b1_LabSurface.mat)、[独立场景](../../../../Assets/ShaderLearning/Scenes/S5b1_ShadowDissolve.unity)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S5b1_PostProcessing.asset)。保留用户验证时修改过的S5a材质、场景和其他资产。

颜色Pass新增世界位置传递，在片元阶段计算阴影坐标，用GetMainLight(shadowCoord)读取主光源阴影，只让底色乘阴影衰减。新增方向光ShadowCaster Pass，按本地URP 17.4的ApplyShadowBias与ApplyShadowClamping处理位置，写入经过消融裁剪的阴影深度。两个片元入口共用ApplyDissolveClip，保持同一材质常量缓冲区布局。

场景使用一个球体、一块地面和默认停用的遮挡方块，先观察球体投影随消融变化，再启用方块观察球体接收阴影及余烬独立发亮。主方向光默认使用硬阴影，Neutral、曝光0、Bloom Intensity为0，不修改正式管线资产。当前练习限定方向光与阴影距离内，不加入点光源投影、阴影距离淡出或屏幕空间阴影变体。

静态检查见[CheckShadows.ps1](../../../../.workbuddy/validation/shader-s5b1/CheckShadows.ps1)，覆盖共享裁剪、阈值边界、S5a燃烧公式保留、阴影接入及资产引用，通过。没有运行Unity或编译Shader；四个实验、Frame Debugger与学习理解待用户反馈，详见[S5b-1学习](../学习/Shader_S5b1_阴影与消融_分节学习.md)。相机DepthOnly、DepthNormals与当前屏幕空间环境光遮蔽的需求核对留给S5b-2，不自动推进。

### 5.2 S5b-2：按当前需求补相机深度与法线

用户反馈“大概测试完了”并批准开始本批，不据此补写S5b1逐项实验全部通过。新增[S5b2 Shader](../../../../Assets/ShaderLearning/Shaders/S5b2_DepthNormalsDissolve.shader)、[右球材质](../../../../Assets/ShaderLearning/Materials/S5b2_DepthNormalsDissolve.mat)、[左球对照材质](../../../../Assets/ShaderLearning/Materials/S5b2_Reference.mat)、[地面材质](../../../../Assets/ShaderLearning/Materials/S5b2_LabSurface.mat)、[双球场景](../../../../Assets/ShaderLearning/Scenes/S5b2_DepthNormalsDissolve.unity)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S5b2_PostProcessing.asset)。S5b1原文件与用户已有注释保留，新Shader只保留本批新增功能的注释，并标明“S5b2新增：”。

当前PC Renderer使用Forward+，SSAO开启且Source为DepthNormals、AfterOpaque关闭。按本地URP 17.4的ScreenSpaceAmbientOcclusionPass.Setup与UniversalRendererRenderGraph流程，需要颜色绘制前的深度与法线预处理。新增一个LightMode为DepthNormalsOnly的Pass，同时写相机深度与世界法线；没有单独使用纯深度预处理，因此不添加DepthOnly。

DepthNormalsVert与颜色Pass使用相同的位置和噪声UV变换，不应用阴影偏移。DepthNormalsFrag调用原有ApplyDissolveClip，裁剪后按当前Forward+的格式写入带正负号的单位世界法线，不做0到1的可视化映射。本批不新增SSAO着色公式、法线贴图、八面体压缩、Rendering Layers输出或自定义渲染功能。

左球仍引用S5b1 Shader，右球与地面使用S5b2 Shader。颜色公式相同，重点通过Frame Debugger观察右球在DepthNormalsOnly预处理中的数据，比较左球缺少该Pass的结果。操作流程与三个实验见[S5b-2学习](../学习/Shader_S5b2_相机深度与法线_分节学习.md)。

静态检查：[CheckDepthNormals.cjs](../../../../.workbuddy/validation/shader-s5b2/CheckDepthNormals.cjs)，通过当前管线需求、原有代码保留、共享裁剪、法线格式与资产引用核对。未运行Unity或编译Shader，实际数据和学习理解仍等待用户验证。后续角色材质适配、火星与战斗流程不自动开始。

### 5.3 S5c第一批：真实敌人的单个身体材质

用户已批准开始本批。核对SampleScene中的EnemyHandle及EnemyController.PlayerModel，定位到c2410out。模型有14个SkinnedMeshRenderer，本批选择mesh1，实际使用0 1.mat：URP Lit、不透明、无Alpha裁剪、只绑定身体颜色贴图，未绑定法线或其他表面贴图。目录中的其他同名身体材质不等于该Renderer的实际引用，材质接入说明见[S5c学习](../学习/Shader_S5c_角色身体材质_分节学习.md)。

当前输入已由S5b2覆盖，因此复用原Shader，不复制相同着色代码。新增[S5c身体材质](../../../../Assets/ShaderLearning/Materials/S5c_C2410Body.mat)、[原材质对照副本](../../../../Assets/ShaderLearning/Materials/S5c_C2410BodyReference.mat)、[地面材质](../../../../Assets/ShaderLearning/Materials/S5c_LabSurface.mat)、[待机控制器](../../../../Assets/ShaderLearning/Animator/S5c_C2410Idle.controller)、[双角色场景](../../../../Assets/ShaderLearning/Scenes/S5c_C2410BodyDissolve.unity)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S5c_PostProcessing.asset)。右侧仅替换mesh1，其他部位保留实际材质和开关；左侧使用原材质副本对照。角色保留骨骼与蒙皮引用，去掉玩法脚本与碰撞体。

新Animator Controller仅播放原Idle片段，保留模型Avatar，关闭根运动，不调用战斗状态行为。进度由用户手动调整；本批没有C#驱动、法线贴图、全身统一进度或战斗流程接入。原Lit与学习Shader的完整光照模型不同，不以两者最终明暗完全一致作为验证目标。

[CheckCharacter.cjs](../../../../.workbuddy/validation/shader-s5c/CheckCharacter.cjs)已通过贴图迁移、两份模型层级和骨骼顺序、单部位替换、动画控制器与资产引用静态检查。原敌人场景、角色资产和已有Shader保持不变。没有运行Unity或观察实际蒙皮，待用户按[S5c学习](../学习/Shader_S5c_角色身体材质_分节学习.md)验证贴图、待机、裁剪与三个Pass的数据，再安排后续部位。

### 5.4 S5c第二批：多个材质共用一个进度

用户已批准开始本批。新增[S5c2_DissolveGroup.cs](../../../../Assets/ShaderLearning/Scripts/S5c2_DissolveGroup.cs)，在独立场景右侧角色根节点配置8个独立角色材质。Update每帧将Inspector进度传给ApplyAmount，后者使用Material.SetFloat写入_DissolveAmount；OnDisable传入0恢复完整状态。新增注释标明“S5c2新增”，已有Shader与注释保留。

当前11个启用的蒙皮网格均已接入，3个备用部件保持关闭。相同贴图与底色的身体、腿部材质复用；头部原材质存在父材质，迁移时按有效继承属性核对颜色与底色。继续使用S5b2 Shader，不新增着色公式。材质直接修改限定在本批独立资产；正式需要多个敌人各自消融时，再使用每个角色自己的材质实例。

新增[独立场景](../../../../Assets/ShaderLearning/Scenes/S5c2_C2410GroupDissolve.unity)、8个S5c2_C2410角色材质、[地面材质](../../../../Assets/ShaderLearning/Materials/S5c2_LabSurface.mat)及[Profile](../../../../Assets/ShaderLearning/Settings/S5c2_PostProcessing.asset)。左侧保持上一批对照，动画继续使用已有S5c待机控制器，原场景及用户手动换材质后的资产不改动。操作说明见[简短学习文档](../学习/Shader_S5c2_统一消融进度_分节学习.md)。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s5c2/RunChecks.ps1)已完成实际脚本的离线行为检查、独立Unity引用编译，以及11个Renderer、8个材质、继承属性与场景引用静态核对。用户于2026-10-19确认脚本已挂载，并反馈“验证完了，没问题”，记录为Unity验证完成；不据此补写逐项截图或性能检查结果。没有由代理运行Unity场景，本批未接入死亡流程、粒子或命中反馈。

## 6. S6a：独立火星粒子

用户已批准开始火星基础练习。新增[S6a Shader](../../../../Assets/ShaderLearning/Shaders/S6a_Spark.shader)、[材质](../../../../Assets/ShaderLearning/Materials/S6a_Spark.mat)、[配置脚本](../../../../Assets/ShaderLearning/Scripts/S6a_SparkEmitter.cs)、[独立场景](../../../../Assets/ShaderLearning/Scenes/S6a_SparkParticles.unity)和[独立Profile](../../../../Assets/ShaderLearning/Settings/S6a_PostProcessing.asset)。脚本已挂在S6a Sparks节点，材质已绑定；Awake在Play时添加原生Particle System及Renderer，配置完成后调用Play。未进入Play时没有这两个粒子组件，属于本批配置方式。

原生粒子系统负责圆锥向上发射、运动和按寿命变色淡出。Renderer使用Billboard，只提交Position、Color和UV；Shader传递顶点颜色，用UV计算柔边圆形，将粒子颜色、材质Tint和Intensity相乘，再由Blend SrcAlpha One混合到背景。保留深度测试，关闭深度写入。没有额外贴图、逐帧粒子更新脚本或自定义渲染Pass。

场景使用固定正交相机、深色背景和Neutral，Bloom Intensity初始为0，可单独打开观察额外光晕。新增注释标明“S6a新增”，原Shader和角色场景保留。本批不接入角色表面、消融边缘发射、死亡时序或命中反馈。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6a/RunChecks.ps1)已通过配置脚本独立Unity引用编译，以及场景内部引用、脚本挂载、材质、顶点流、柔边轮廓和颜色淡出静态检查；旧学习资产、正式场景和已记录项目配置哈希一致。用户于2026-10-19明确反馈“S6a已经看懂且验证了”，记录为学习理解与Unity验证完成。代理没有运行Unity或编译Shader，未补写截图或性能结果。学习说明见[简短学习文档](../学习/Shader_S6a_火星粒子基础_分节学习.md)。

### 6.1 S6b：mesh1表面发射与统一进度

用户已批准开始本批。新增[S6b_SurfaceSparks.cs](../../../../Assets/ShaderLearning/Scripts/S6b_SurfaceSparks.cs)，与S6a_SparkEmitter共同挂在新场景右侧角色的S6b Mesh1 Sparks子节点。复用S6a的Awake配置，在S6b的Start中把圆锥改为SkinnedMeshRenderer、三角形表面发射，绑定右侧mesh1；沿表面法线缓慢散开，再叠加世界向上的速度。新粒子的出生位置随蒙皮变化，已发射的粒子继续在World空间运动。

S5c2_DissolveGroup仅新增只读属性DissolveAmount，原有注释、材质写入和OnDisable恢复逻辑保留。S6b的Update读取该属性，仅在统一进度组件启用且0小于进度小于1时开启Emission；S6b停用时也关闭Emission，不清除已有火星。注释只标明本批新增内容，使用“S6b新增”。原S6a脚本和Shader没有修改。

新增[独立场景](../../../../Assets/ShaderLearning/Scenes/S6b_C2410SurfaceSparks.unity)、8个独立角色材质、火星材质、地面材质和Profile，保留11个启用网格、3个备用关闭部件，以及左侧对照和原待机动画。原角色FBX仅将Read/Write开启，满足运行时网格表面发射的数据读取要求；GUID和其余导入参数保留，会增加该模型的CPU网格内存占用。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6b/RunChecks.ps1)已通过S5c2、S6a、S6b三个脚本一起进行的独立Unity引用编译，以及场景引用、脚本挂载、mesh1绑定、材质迁移、发射条件离线检查。用户于2026-10-19反馈“测试了，没问题”，记录为Unity验证通过；代理未运行Unity粒子模拟，不补写逐项截图或性能结果。操作仍见[简短学习文档](../学习/Shader_S6b_角色表面火星_分节学习.md)。Shader的clip不会删除网格三角形，本批仍从整个mesh1发射，精确沿消融边缘发射、自动播放和死亡接入继续留到后续。

### 6.2 S6c：从通过余烬条件的表面点直接生成火星

用户批准本批后，初版采用运行时黑白遮罩与Shape贴图筛选。用户在Unity反馈启用遮罩没有火星、停用后恢复；实际日志在进度0.535、宽度0.06时有5816/65536个白色纹素。颜色采样开关与更换贴图对象均未恢复，具体原生原因没有确认，不记录为Unity缓存缺陷已证实。

当前新增[S6c_EdgeSparks.cs](../../../../Assets/ShaderLearning/Scripts/S6c_EdgeSparks.cs)，与S6a配置脚本共同挂在[独立场景](../../../../Assets/ShaderLearning/Scenes/S6c_C2410EdgeSparks.unity)右侧火星节点，移除该场景中的S6b自动发射与旧遮罩组件。原[S6c_EdgeSparkMask.cs](../../../../Assets/ShaderLearning/Scripts/S6c_EdgeSparkMask.cs)恢复排查前内容，保留用户注释作参考，当前场景不使用它。旧S6a、S6b脚本、Shader、材质及场景不改动。

Start关闭自动Emission与Shape，读取mesh1的三角形索引及UV。LateUpdate在动画更新后通过BakeMesh取得当前姿势，按每秒160个候选点随机选三角形及内部权重；同一组权重插值位置、法线与UV，读取mesh1实际材质的噪声及平铺偏移。仅在0≤noise-threshold<Edge Width时转换为世界位置，调用Emit生成一颗。阈值保持lerp(-0.01,1.01,amount)。进度两端与组件停用时不再生成，旧火星自然消散。

新增Preview Birth Positions用于验证出生位置：关闭上升与重力，新粒子速度为0、寿命0.15秒，候选速率提高到1600；取消后恢复普通飘散。当前保持单位缩放，三角形等概率取样，因此细分密的部位可能密集；BakeMesh会增加CPU工作，不据此推广到大量敌人。候选点与CPU纹理采样不代表GPU逐像素验证。

本批继续使用8个独立角色材质、火星及地面材质、Profile与[S6c噪声副本](../../../../Assets/ShaderLearning/Textures/S6c_DissolveNoise.png)。噪声副本开启Read/Write、关闭Mip Map，保持线性、双线性和Repeat。原纹理、模型配置、正式场景不改动。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6c/RunChecks.ps1)已通过接入脚本独立Unity引用编译、同权重插值、三角形内部权重与窄带两侧边界离线检查，以及场景挂载、蒙皮和材质引用检查。用户于2026-10-19先确认直接发射版本“有火星了”，随后确认出生位置预览“大致沿着余烬窄带”；记录为发射恢复与边缘位置初步验证通过，不扩展为所有性能、截图或生命周期实验均已确认，见[简短学习文档](../学习/Shader_S6c_消融边缘火星_分节学习.md)。

### 6.3 S6d：在独立场景自动播放一次消融

用户已批准本批。新增[S6d_DissolvePlayback.cs](../../../../Assets/ShaderLearning/Scripts/S6d_DissolvePlayback.cs)，挂在[独立场景](../../../../Assets/ShaderLearning/Scenes/S6d_C2410AutoDissolve.unity)右侧角色。OnGUI提供“播放消融”和“重置”按钮；PlayDissolve先调用ResetDissolve恢复进度并清空旧火星，再允许Update按Time.deltaTime/duration推进。默认3秒完成，Mathf.MoveTowards保证停在1。正常结束不清空粒子，让剩余火星自然消散；重置和重播才清空。

S5c2_DissolveGroup仅新增SetDissolveAmount方法，同时更新保存的进度与全部材质，避免依赖两个Update的先后顺序。原有代码与注释保留，新增注释标明“S6d新增”。继续使用S5b2角色Shader、S6a粒子配置和S6c边缘直接发射；8个角色材质、火星材质、地面材质和Profile使用S6d独立副本，噪声继续引用S6c副本，不修改该贴图。没有修改正式场景或接入死亡事件。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6d/RunChecks.ps1)已通过实际源码的开始、推进、结束、重置和中途重播离线检查，以及四个接入脚本的独立Unity引用编译；场景挂载、材质副本、蒙皮引用与旧资产哈希核对通过。用户于2026-10-20反馈“看懂了”“验证完了”，记录为学习理解与Unity验证完成。代理没有运行Unity，不补写逐项截图或性能结果，操作仍见[简短学习文档](../学习/Shader_S6d_自动播放消融_分节学习.md)。

### 6.4 S6e：一起改善余烬外观与运动

用户认为当前火星的运动和画面都不够真实，要求把相关改进一起实现并一起学习。新增[S6e_EmberAppearance.cs](../../../../Assets/ShaderLearning/Scripts/S6e_EmberAppearance.cs)、[S6e_Ember.shader](../../../../Assets/ShaderLearning/Shaders/S6e_Ember.shader)、[不规则炭屑图集](../../../../Assets/ShaderLearning/Textures/S6e_EmberAtlas.png)和[独立场景](../../../../Assets/ShaderLearning/Scenes/S6e_C2410EmberAppearance.unity)。场景继续复用S6a配置、S6c边缘直接发射与S6d播放重置，新增组件已挂在右侧火星节点。10个材质和Profile使用S6e独立副本。

S6e执行顺序为100。Awake调用ConfigureAppearance配置随机寿命、尺寸、出生颜色、寿命冷却、收缩和旋转，并提前设置较弱的负重力供S6c.Start缓存；Start在S6c完成原设置之后覆盖上升速度，启用低强度原生Noise。Texture Sheet Animation从2×2图集中为每颗粒子随机选择一格并固定，Renderer使用轻微速度拉伸和距离排序。没有逐帧遍历粒子或新增自定义后处理。

新Shader直接采样原生模块提交的图集UV，以纹理RGB表现焦黑表面与亮裂纹，以Alpha表现不规则轮廓。使用预乘Alpha混合，RGB只在片元入口乘一次Alpha，使深色碎屑也能遮住部分背景。Profile的原生Bloom强度为0.12，外观轮廓不依赖Bloom。

S6c新增PreviewBirthPositions只读属性，供S6e在预览时关闭Noise并恢复普通Billboard；SamplesPerSecond属性允许S6e提高普通候选频率，旧场景默认160，预览仍为1600。边缘筛选与Emit位置保留，用户注释仅修正对应速率说明。图集由内置imagegen生成并复制到项目，实际为1254×1254 RGBA；导入最大尺寸1024，sRGB与Mip Map开启，Clamp、透明边缘扩展、Read/Write关闭，提示词见[生成记录](../../../../.workbuddy/validation/shader-s6e/AtlasPrompt.txt)。

[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6e/RunChecks.ps1)已通过五个接入脚本的独立Unity引用编译，以及RGBA四格内容、透明留白、预乘混合边界、预览分支、场景挂载与材质引用检查。旧资产哈希及S6c原有内容核对通过。代理没有运行Unity或编译Shader；实际运行结果以下方用户反馈为准。整批学习与验证集中在[一份文档](../学习/Shader_S6e_余烬外观与运动_分节学习.md)，当前不接入真实死亡流程。

2026-10-20用户确认有火花，但反馈偏小、偏少。S6e尺寸范围由0.035～0.085改为0.07～0.17，候选次数由每秒160提高到640，同时存活上限从80提高到240；尺寸范围与候选次数在S6e Inspector中提供初始化参数。已通过独立编译、普通及预览候选次数检查和旧资产保留核对，后续用户已确认验证完成，不将候选次数记录为固定实际发射颗数。

用户随后反馈“大概看懂了”，并进一步确认“验证了”，记录为初步理解与调整后的Unity验证完成，不补写逐项截图或性能数据。下一步建议正式接入敌人死亡，先保证每个敌人的材质进度独立，再安排死亡动画与消融时序；当前仅核对已有死亡入口，不自动开始实现。

### 6.5 正式版本整理：先合并代码，再接入死亡

用户明确要求新建正式Shader与脚本，逻辑沿用已验证内容，把仍适用的讲解注释合并保留，去掉阶段前缀。新增[CharacterDissolve.cs](../../../../Assets/Scripts/Effects/CharacterDissolve.cs)合并统一进度和自动播放，新增[DissolveEmbers.cs](../../../../Assets/Scripts/Effects/DissolveEmbers.cs)合并粒子创建、外观、运动与边缘直接发射。预览按钮独立在Preview目录，正式角色效果不含OnGUI。粒子配置在一个Awake中依次调用ConfigureAppearance和ConfigureMotion，移除旧脚本之间的执行顺序依赖。

新建[角色Shader](../../../../Assets/Shaders/Effects/CharacterDissolve.shader)与[余烬Shader](../../../../Assets/Shaders/Effects/EmberParticle.shader)，Shader计算与原有效版本保持一致。用户补充的矩阵、Pass、图集UV、预乘Alpha、颜色相乘和重心插值等注释迁入正式文件；旧类名改为当前方法名，矩阵乘积、附加光说明与Noise.damping的错误解释作了修正。旧Learning源码和用户注释未改动。

正式材质、纹理、预览动画与Profile均新建独立资产，使用无阶段编号的名称。新建[双角色预览场景](../../../../Assets/Scenes/Previews/DissolveEffectPreview.unity)，两侧都配置正式组件和11个启用部位。CharacterDissolve为每个角色分别复制8种材质，同一角色内部继续复用；退出时恢复原材质并释放运行实例。两侧可以分别播放和重置。当前没有改SampleScene、ActorManager、ActorController、EnemyController或存档流程。

[RunChecks.ps1](../../../../.workbuddy/validation/formal-dissolve/RunChecks.ps1)已通过实际角色组件的独立材质、统一写入、播放、重播、重置、停用及释放离线行为检查；三个正式脚本独立Unity引用编译通过，未引用Learning代码。另已核对Shader计算与注释迁移、表面取样、场景引用、材质迁移及旧文件哈希。代理没有运行Unity或编译新命名Shader；用户随后反馈“验证完了”，记录为正式版本Unity验证完成，不扩展为逐项截图或性能检查均已确认。操作说明见[整理和验证文档](../学习/Shader_正式消融与余烬_整理与验证.md)。

### 6.6 S7：真实敌人死亡接入

正式版本经用户验证后，本批新增[EnemyDeathDissolve.cs](../../../../Assets/Scripts/Effects/EnemyDeathDissolve.cs)。ActorManager.Die保留原有死亡处理和玩家复活分支，仅为配置了该组件的敌人调用PlayAfterDeath。协程等待基础层进入Die且normalizedTime达到1，再停用EnemyController、冻结刚体、关闭子物体碰撞体并调用CharacterDissolve.PlayDissolve。进度达到1后，按原生火星模块的最长寿命等待，再隐藏整个EnemyHandle。死亡开始后让Animator在镜头外继续更新，避免动画等待停住。

SampleScene已有EnemyHandle挂载正式消融与死亡效果组件；11个身体和装备渲染器使用对应的8份正式材质，新Death Embers节点从该敌人的mesh1发射。保留原蒙皮、骨骼、AI配置、动画控制器和存档代码。休息、复活与读档继续重载场景，生成完整敌人；当前不增加原尸体重新启用或死亡状态存档。

[本批检查](../../../../.workbuddy/validation/shader-s7/RunChecks.ps1)已通过实际协程的动画等待、消融等待、控制与碰撞关闭、剩余火星等待和角色独立隐藏检查，以及运行脚本独立Unity引用编译与场景资产检查。代理没有运行Unity；真实动画衔接、画面、碰撞、暂停和刷新待用户按[简短学习文档](../学习/Shader_S7_敌人死亡接入_分节学习.md)验证。血液、命中停顿与Volume仍留在后续阶段。

### 6.7 S8：血液外观、喷溅运动与实际扣血触发

新增正式[BloodHitEffect.cs](../../../../Assets/Scripts/Effects/BloodHitEffect.cs)、[血滴材质](../../../../Assets/Art/Materials/Effects/BloodDroplet.mat)和[透明图集](../../../../Assets/Art/Textures/Effects/BloodDropletAtlas.png)。材质使用原生URP Particles/Unlit，普通Alpha混合、关闭深度写入和发光，没有新增手写Shader。内置imagegen生成1254×1254 RGBA四格血滴图集，保留透明背景，导入使用sRGB、Mip Map、Clamp与最大1024尺寸；[提示词](../../../../.workbuddy/validation/shader-s8/BloodAtlasPrompt.txt)已保存。

BloodHitEffect.Awake创建独立Blood Spray子节点并配置原生粒子：世界空间、锥形散布、随机速度与寿命、向下重力、寿命淡出、随机图集格和轻微速度拉伸。自动Emission关闭，每次Play一次Emit默认18颗；碰到Ground或Obstacle后结束，不生成地面血迹。SampleScene的玩家与敌人根物体均已挂载并绑定材质。

BattleManager.OnTriggerEnter新增身体触发器ClosestPoint近似位置及攻击者指向受击者的方向，经TryDamage传给HitOrDie。HitOrDie在实际扣血后、受击或死亡分支之前调用BloodHitEffect.Play，因此普通与致命伤害都可触发，原有格挡、无敌、弹反、遮挡与未扣血分支不喷血。位置并非蒙皮精确交点，方向未追踪刀刃轨迹。EnemyDeathDissolve明确从DissolveEmbers节点读取最长寿命，避免把新增血液粒子误当火星。

[本批检查](../../../../.workbuddy/validation/shader-s8/RunChecks.ps1)通过实际TryDamage和HitOrDie源码的扣血、致命伤害与不触发分支检查、命中信息传递检查、运行脚本独立Unity引用编译及场景引用检查。已核对图集四格内容和透明Alpha，其他已有脚本、Shader、材质和蒙皮配置保留。用户随后反馈“验证完了”，记录为S8的Unity验证完成，不补写逐项截图或性能数据；操作说明见[简短教程](../学习/Shader_S8_命中血液_分节学习.md)。当前没有命中停顿或Volume改动。

### 6.8 S9：已取消

2026-10-20用户明确不需要命中停顿，已撤回S9代码、角色接入、场景组件与学习文档。S8及后续血液改进、消融、火星和原有暂停流程保留。

### S8b补充：喷溅方向、尺寸与地面血迹

用户反馈S8血液方向不自然、血滴偏大，并要求地面留血及更多形状。WeaponController在LateUpdate保存最近两份武器姿势，GetSwingDirection比较同一局部接触点的世界位置变化；BattleManager结合挥动切向、身体外侧和少量向下分量得到喷溅方向，并把近似出生位置移到朝向攻击者的身体表面外侧。保留原扣血入口与工作区并行的S9改动。

血滴尺寸从0.08～0.2缩小为0.025～0.065，速度从1.8～4.2降低为1～2.4，拉伸从0.025降低为0.008，锥角扩大到40度；寿命延长为0.45～0.85秒以便实际落地。新增BloodGroundMarks接收粒子碰撞消息，在朝上的实际碰撞面留下静止Quad血迹，按法线贴地并随机旋转。血迹使用独立世界节点，敌人隐藏后继续保留；每角色上限128处，前15秒保留、最后5秒淡出，刷新场景时清理。

地面使用独立的BloodGround材质与4×4透明图集，共16种小滴、碎点、拖痕和血斑；内置imagegen生成，保留Alpha，提示词见[记录](../../../../.workbuddy/validation/shader-s8b/BloodGroundAtlasPrompt.txt)。使用原生URP粒子Shader和Quad，不增加Renderer Feature；小平面不会像投影贴花那样跨台阶或弯曲表面自动贴合。

[本批检查](../../../../.workbuddy/validation/shader-s8b/RunChecks.ps1)通过实际方向源码的平移、旋转、横斩与刺击检查，原扣血入口检查、独立Unity引用编译、场景材质与16格图集透明内容检查。核对时识别并保留另项命中停顿修改，没有覆盖其代码或场景组件。实际喷溅方向、大小、碰撞消息和贴地显示仍待用户按[简短教程](../学习/Shader_S8b_喷溅方向与地面血迹_分节学习.md)验证。

用户随后要求墙壁也留血，并使用独立形态。新增BloodWall材质与16格透明BloodWallAtlas图集，图案采用小喷溅和向下流痕；BloodGroundMarks复用原有配置创建地面、墙面两个世界粒子系统。碰撞法线朝上时使用原地面血斑并随机旋转，侧面使用墙面图集并沿重力在墙面的投影摆正；明显朝下的天花板仍跳过。SampleScene的双方BloodHitEffect均已绑定新增材质。流痕当前是静态图案，Unity实际墙面显示与方向等待用户验证，新增内容见[S8b学习文档](../学习/Shader_S8b_喷溅方向与地面血迹_分节学习.md)。

用户在后续可见性排查中提供日志：实际发射18颗，材质、激活状态和视口位置正常；关闭Collision仍看不到，将Main的Start Size临时改为0.2后可以看到。根据该反馈，把血滴默认尺寸与SampleScene双方配置从0.025～0.065调整为0.08～0.14，保留18颗、原运动及地面墙面碰撞，移除临时诊断日志。用户确认的是放大对照可见，最终随机尺寸与恢复碰撞后的血迹仍待验证。

用户继续反馈血液主要飞向攻击者、看不到落地血迹，并要求放大血迹。本次BattleManager改用攻击者指向受击者的水平主方向，出生点取背向攻击者的一侧，最终方向为主方向加0.45倍挥刀切向和0.15倍向下分量。BloodHitEffect寿命由0.45～0.85秒延长为0.9～1.25秒，BloodGroundMarks的地面和墙面面片由0.08～0.18放大为0.25～0.45；空中尺寸0.08～0.14和每次18颗保留。已通过方向计算、理论落地时间预算、独立编译与材质配置检查；未运行Unity，实际碰撞和画面等待用户验证。

用户反馈移动鼠标转动镜头时地面血迹闪烁。BloodGroundMarks创建的静止血迹改用YoungestInFront，固定同一系统内部新旧血迹的绘制先后，移除随相机距离改变排序的因素；空中血滴保持原距离排序。独立编译通过，是否解决实际闪烁仍待用户在Unity验证，不记录为已确认修复。

用户随后确认当前场景的血迹闪烁消失，并反馈血迹少、小，血滴飞得慢。本次每次发射数量从18提高到32，初速度从1～2.4提高到2.5～4.5，寿命从0.9～1.25秒延长为1.1～1.45秒；地面、墙面血迹面片从0.25～0.45放大为0.4～0.7，各系统上限从128提高到256处。SampleScene双方数量已同步，空中血滴尺寸仍为0.08～0.14，保留YoungestInFront。独立编译与配置检查通过，本次参数的实际观感等待用户验证。

用户继续反馈地面血迹数量少、颜色淡。本次将BloodHitEffect与SampleScene双方每次血滴从32增为64颗，增加实际落点；地面、墙面血迹系统上限由256增为512处。仅将BloodGround材质颜色改为RGBA(0.65,0.25,0.22,1)，比原灰色乘色降低绿色、蓝色并提高Alpha；墙面颜色、运动速度、尺寸与YoungestInFront保留。独立编译和配置检查通过，实际地面密度与颜色待用户验证。

用户提供实际统计：发射64颗，碰撞地面64次，生成及存活血迹均为64处，并确认数量已经足够。闪烁仍存在，隐藏Blood Ground Marks后地面恢复，记录为血迹绘制相关，尚不能认定唯一具体原因。本次BloodGround、BloodWall改用原生URP Multiply混合，开启_ALPHAMODULATE_ON，颜色混合DstColor/Zero、Alpha混合Zero/One，保留ZWrite Off与YoungestInFront；空中血滴不改。清除临时碰撞统计。独立编译、材质参数、混合顺序交换与淡出计算检查通过，Unity中的密集血迹闪烁是否解决等待用户验证。

用户确认Multiply仍闪，透明混合顺序未被证实是主要原因。当前只将BloodGroundMarks出生位置的法线间距从0.004临时改为0.03，其他渲染设置保持，进行血迹与表面的深度分离对照。独立编译通过，用户运行结果仍待反馈；3厘米不是已确认的正式间距或最终修复。

用户确认3厘米间距仍闪，并补充少量时不闪、血迹增多后才闪。当前撤回3厘米，恢复0.004；BloodGroundMarks.CreateMarks由Mesh加Quad改为原生Billboard加World对齐，保留碰撞法线3D旋转，进行绘制路径对照。64颗、大小、颜色、寿命与Multiply不变。修正原注释中“贴地必须使用Mesh”的错误说法。独立编译通过，密集闪烁及地面、墙面朝向仍待用户验证，尚未确认引擎版本缺陷或资源上限。

2026-10-20用户对Billboard加World版本反馈“现在好了”，记录为当前场景密集血迹闪烁恢复。保留该绘制路径和4毫米间距，不将原因写成已确认的Unity引擎缺陷，不扩展为所有平台或性能均已验证。

用户进一步反馈墙面血迹正视不清、侧面像并排光栅且不贴紧。当前CreateMarks新增isWall参数：地面保留已验证的Billboard加World，墙面使用固定Mesh加Quad并关闭Mesh GPU Instancing，沿用碰撞法线LookRotation与4毫米间距；其余外观和运动配置共用。独立编译和法线投影方向检查通过，墙面朝向及密集稳定性仍待用户验证。

2026-10-20用户确认墙面“正面清楚、贴墙，连续命中也不闪”，记录为当前场景墙面显示、贴合和连续命中稳定性验证通过。正式保留地面Billboard加World、墙面Mesh加Quad并关闭Mesh GPU Instancing的配置。

## 7. 最终战斗效果的接入要求

- 只有确认实际受到伤害后才触发对应命中反馈；挥空、无敌帧和成功格挡不喷血。
- 血液在实际扣血后短促喷溅；用户补充要求后已加入基于实际落点、20秒内淡出的地面血迹。长期残留与完整投影贴花不列入当前批次。
- 敌人死亡后按动画时序播放消融与火星。模型、装备、阴影应一起处理；C#只驱动参数与生命周期，不在其中重写Shader的采样和裁剪规则。
- 正式接入时核对当前敌人死亡、锁定解除、场景刷新与存档行为，保留已有功能。
- 正式死亡接入使用Effects目录中的正式组件与Shader，不把Learning阶段脚本挂到真实敌人上。

### 7.1 S10：原生Volume画面调节

2026-10-21用户反馈独立预览“现在就还可以”，认可当前Neutral与增强Bloom的观感，并要求加入正式场景。将已确认的完整Volume组件配置同步至正式SceneProfile，保留正式资产名与GUID；SampleScene继续使用优先级10的原Volume。主光强度2改为0.8、颜色RGB(0.84, 0.9, 1)，关闭原5000K色温，环境光改为与预览相同的冷色Gradient、反射强度0.4。保留正式天空盒、主光方向、阴影、相机、玩法与效果代码；仅核对资产与引用，正式实战表现待用户验证。

2026-10-21用户反馈ACES过暗、Neutral更合适且Bloom不明显；将独立预览Profile的初始色调映射改为Neutral，Bloom设为Threshold 0.9、Intensity 0.7、Scatter 0.6，其余冷暗配置保留。核对仅这四项资产参数变化，实际光晕强度仍待用户在Unity确认。

2026-10-21按用户反馈将S10独立验证场景改为冷暗氛围：降低主光和环境光，曝光-0.45、对比度10、饱和度-10、白平衡-10、ACES、暗角0.18，并用中性Lift/Gamma/Gain覆盖默认调色的提亮。Bloom与发光材质保留原值，正式SceneProfile与共用渲染配置未改；引用检查通过，Unity实际观感待用户验证。

2026-10-21按用户要求新增[独立验证场景](../../../../Assets/ShaderLearning/Scenes/S10_PostProcessingPreview.unity)，复用正式双角色、消融、火星和血液，加入地面及后方矮墙碰撞。场景Profile复制当前SceneProfile；按钮使用运行副本，可播放、重置、固定45%进度、喷血、切换全部后处理及Bloom、比较Neutral/ACES。没有修改正式场景和效果代码，也没有接入存档流程；场景、引用与独立C#编译检查通过，Unity运行及画面对照待用户验证。步骤见[S10说明](../学习/Shader_S10_独立画面验证_分节学习.md)。

2026-10-20按用户要求直接覆盖[SceneProfile](../../../../Assets/Settings/Rendering/SceneProfile.asset)。SampleScene已由用户将对应Volume优先级设为10并引用此配置，本轮保留场景、GUID、原始SampleSceneProfile和DefaultVolumeProfile，仅调整以下五个数值：

| 参数 | 调整前 | 当前值 | 目的 |
| --- | --- | --- | --- |
| Bloom Threshold | 1 | 1.1 | 稍提高亮部筛选门槛，减少普通亮表面参与光晕 |
| Bloom Intensity | 0.25 | 0.3 | 温和增强余烬与火星周围的光晕 |
| Bloom Scatter | 0.5 | 0.45 | 稍收紧扩散范围，保留亮边和颗粒轮廓 |
| Color Adjustments Post Exposure | 0 | 0.25 | 小幅提亮整体，保留进一步比较空间 |
| Vignette Intensity | 0.2 | 0.1 | 减轻画面边缘压暗 |

Tonemapping保留Neutral，运动模糊保留关闭，其他调色与材质、灯光保持原值。静态核对确认仅改变上述五个数值，场景引用和Profile GUID未变；没有运行Unity或采集画面对照，这些值是待验证的起点，不记录为最终调色完成。用户可从Project直接选中Profile资产观察，避免场景重载后Inspector继续引用旧Volume。

- 以战斗场景已有Volume配置为基础，调整Bloom阈值和强度，让余烬与火星有适量光晕，并保留纹理细节。
- 结合曝光、Color Adjustments与Tonemapping观察人物、场景、火星和血液，避免整体过暗或亮裂纹过曝成白块。
- 暗角、景深和运动模糊按实际需求决定是否启用，不把全部组件都开启作为验收目标。
- 交付对应Profile配置、参数作用说明与少量同视角开关对照，由用户在Unity验证；不新增手写Bloom或RenderGraph课程。

### 7.2 S10之后：Frame Debugger与Profiler联合分析（待进行）

2026-10-21用户要求将Frame Debugger观察与Profiler性能分析放在一起，当前优先制作可玩短关卡，场景和素材由用户寻找。待游玩流程成型后再开展这一轮分析，不把单独完成工具练习作为关卡开发的前置要求。

Frame Debugger已列在[后续开发路线图§3.2](../../../项目归档_20261111/后续开发路线图.md)的合批分析，以及S4c、S5b学习的验证步骤中。届时结合现有独立效果场景与可玩关卡观察绘制，不新增Shader或Renderer Feature。

- 先在S10独立场景固定45%消融，找到阴影贴图、角色不透明绘制、透明火星/血液和后处理事件，结合目标纹理与Shader Pass确认各自作用；事件名称以当前版本实际显示为准。
- 对比Bloom开关前后增加的事件和中间纹理，观察最终合成位置；查看一次材质与合批信息，理解额外绘制来自哪里，不为了降低数字立即改架构。
- 只保留少量截图和实际观察记录。Frame Debugger用于观察绘制过程，GPU耗时需关闭它后用Profiler等工具单独测量；性能报告仍按实际需要安排，不将已有视觉反馈记成性能验证通过。

本轮在[渲染与Shader后续开发路线图](../../第二批/开发/渲染与Shader_后续开发路线图.md)中编号为 R7，并与局部体积雾（R3）的 GPU 数据合并采集，不重复测量。该路线图同时记录了正式`CharacterDissolve.shader`实测到的三个缺口：没有`_ADDITIONAL_LIGHTS`、没有 FOG 关键字、没有 SH 采样，对应后续的 R4。

## 8. 交付与学习记录方式

每批提供源码、材质配置和分节学习说明。先讲GPU入口、函数调用、宏展开与数据传递，再给Unity操作步骤和可恢复的小练习。

源码检查、Unity运行与用户理解分开记录。S2、S3的“大概看懂”不扩大为全部运行检查通过；学习Shader代码添加不代表最终敌人消融效果完成。

先完成当前Shader学习批次，后续阶段按用户安排逐批推进，不因本文列出完整目标而自动开发全部内容。
