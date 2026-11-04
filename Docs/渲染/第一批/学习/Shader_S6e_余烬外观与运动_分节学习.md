# S6e：一起改善余烬外观和运动

这次把五项一起学：不规则贴图、大小与寿命差异、逐渐缩小、亮度与冷却差异、轻微漂移和拉伸。出生位置继续由S6c筛选，本批仍只从mesh1发射。

## 1. 先按实际调用顺序读

主要源码：[S6e_EmberAppearance.cs](../../../../Assets/ShaderLearning/Scripts/S6e_EmberAppearance.cs)、[S6e_Ember.shader](../../../../Assets/ShaderLearning/Shaders/S6e_Ember.shader)。

```text
S6a.Awake：创建粒子系统并完成原配置
  → S6e.Awake → ConfigureAppearance：配置外观、重力、图集
S6c.Start：关闭自动发射，准备边缘取样，记住刚设置的重力
  → S6e.Start：改成较弱且有差异的上升速度，加入Noise
点击播放后，每帧：
  S6c.LateUpdate → TryEmitSample → Emit：从通过余烬条件的位置生成粒子
  S6e.LateUpdate：根据出生位置预览开关，决定是否启用Noise和速度拉伸
  原生粒子系统计算运动、寿命颜色、尺寸和图集UV
  → Renderer提交顶点 → Shader的vert → frag → 混合到画面
```

`Awake`、`Start`、`LateUpdate`是Unity回调；`ConfigureAppearance`是`Awake`直接调用的普通方法。`DefaultExecutionOrder(100)`让S6e的同类回调晚于原脚本：重力在S6c记住它之前设置，上升速度在S6c设置之后覆盖。不要把这理解为一个角色执行完所有生命周期后，才轮到另一个脚本。

## 2. ConfigureAppearance：每颗粒子怎样不同

| 配置 | 现在怎样变化 |
| --- | --- |
| Start Lifetime | 每颗随机存活0.65～1.8秒 |
| Start Size | 面片尺寸0.07～0.17，图集中透明留白会让实际碎屑更小 |
| Start Color | RandomColor从渐变随机取色，前85%的色带较暗，末段少量偏亮 |
| Color over Lifetime | 出生颜色继续乘寿命颜色；快速显现，再变橙红、变暗并淡出 |
| Size over Lifetime | 出生尺寸再乘一条1到0的曲线，逐渐收缩 |
| Rotation | 随机初始角度，并缓慢旋转 |

这些变化由原生粒子模块计算。C#只配置一次，不逐帧遍历每颗粒子。较亮粒子和较大粒子分别随机，两者没有强制绑定。

[余烬图集](../../../../Assets/ShaderLearning/Textures/S6e_EmberAtlas.png)分成2×2四格，每格是一块不同的炭屑。Texture Sheet Animation为每颗粒子随机选择起始格，`frameOverTime=0`让它一直使用同一格，不会在飞行途中变成另一种形状。

## 3. Start：弱上升、缓慢漂移、轻微拉伸

S6c仍给粒子沿表面法线的初速度。S6e把额外上升速度改为每颗0.12～0.35，横向各有少量差异；重力倍率从-0.025减弱到-0.004，持续向上的加速度也随之减弱。

用户反馈初版偏小、偏少后，S6e的Start将`SamplesPerSecond`设为640，候选频率是旧版160的4倍；通过原有窄带筛选后才生成火星，实际颗数并不固定。旧场景仍默认160，出生位置预览仍为1600。粒子同时存活上限提高到240，避免继续受原来的80颗限制。

原生Noise增加轻微弯曲与侧向漂移。这里只影响位置，不额外改变尺寸和旋转。低频、低强度和一层噪声用于缓慢扰动，最终幅度仍要看实际画面调整。

Renderer使用Stretched Billboard，按速度轻微拉长面片；Camera Velocity Scale为0，避免镜头移动额外拉长火星。它只改变当前面片形状，不会生成一条保留历史轨迹的拖尾。距离排序让同一系统内的透明炭屑按远近绘制。

原来的Preview Birth Positions仍能使用。S6c新增只读属性让S6e读取这个开关；预览时S6e关闭Noise并改回普通Billboard，其他出生位置规则不变。

## 4. Shader：让炭屑有暗边和亮裂纹

原生模块已经把选中的图集UV和当前粒子颜色写入顶点，`vert`直接传给`frag`。片元入口只做下面几步：

```text
ember = 根据UV采样图集
alpha = 图集Alpha × 当前粒子Alpha × 材质Alpha
color = 图集RGB × 当前粒子RGB × 材质Tint × Intensity
输出 = (color × alpha, alpha)
```

图集Alpha决定不规则轮廓，RGB同时保留较暗的炭化表面和明亮裂纹。颜色与亮度再由粒子和材质控制。

混合使用`Blend One OneMinusSrcAlpha`，公式是：

```text
最终颜色 = color × alpha + 背景颜色 × (1 - alpha)
```

这样深色炭屑也能遮住一部分背景，亮裂纹则可以输出HDR颜色。RGB已在`frag`里乘过Alpha，源混合因子用One，只乘一次。透明区域的Alpha为0，因此既不加颜色，也不压暗背景。

本批独立Profile的原生Bloom Intensity设为0.12，只添加少量光晕；不规则轮廓和裂纹来自贴图，关闭Bloom仍应存在。

## 5. 一次验证完整效果

1. 保存当前工作，从Project打开[S6e_C2410EmberAppearance场景](../../../../Assets/ShaderLearning/Scenes/S6e_C2410EmberAppearance.unity)，进入Play，点击“播放消融”。右侧火星节点应有S6a、S6c、S6e三个脚本，自动播放仍由角色上的S6d控制。
2. 观察火星是否有大小、亮度、寿命差异，轨迹是否轻微弯曲，熄灭时是否缩小。进度到1后不再生成，约2秒内旧火星消散；重置和中途重播仍可用。
3. 为看清外观，先点击重置，再手动把右侧角色的统一进度固定为约0.5。在Scene窗口选中右侧mesh1按F并拉近，观察不规则轮廓和内部明暗。远处很小的碎屑不会显示全部裂纹细节。
4. 勾选火星节点S6c的Preview Birth Positions，等待约2秒，检查新粒子的出生位置仍大致沿余烬窄带。取消后应恢复漂移与轻微拉伸。
5. 在[S6e Profile](../../../../Assets/ShaderLearning/Settings/S6e_PostProcessing.asset)中临时把Bloom Intensity改为0，确认炭屑形状仍在，再恢复0.12。需要调亮时，先改[S6e火星材质](../../../../Assets/ShaderLearning/Materials/S6e_Spark.mat)的Intensity，留意亮裂纹是否过曝成白点。

要继续调大小与数量：退出Play，选中右侧火星节点，在S6e组件调整 **Start Size Range**（默认0.07～0.17）和 **Candidate Samples Per Second**（默认640），再进入Play。这两个参数在初始化时读取，Play中改动不会立即重新配置。

退出Play后可打开旧S6d场景，在同样视角比较原来的圆点效果。旧学习场景、材质和用户注释保留；本批没有接入真实敌人死亡。

图集由内置imagegen生成并保留透明通道，[完整提示词](../../../../.workbuddy/validation/shader-s6e/AtlasPrompt.txt)已保存。原始PNG为1254×1254，导入最大尺寸1024，开启sRGB与Mip Map，关闭Read/Write，使用Clamp和透明边缘颜色扩展。

检查记录：已通过五个接入脚本的独立Unity引用编译，以及图集四格与透明通道、预乘混合边界、预览分支和资产引用的离线检查。用户确认有火花，但反馈偏小、偏少；已将尺寸范围扩大到原来的2倍、候选频率提高到4倍，并通过普通与预览频率检查。调整后的Unity验证结果见下方最新反馈。当前表现是燃烧余烬的近似，没有做燃烧或空气流动物理模拟。

最新反馈：用户随后表示“大概看懂了”，并进一步确认“验证了”，记录为初步理解与调整后的Unity验证完成；不补写逐项截图或性能数据。
