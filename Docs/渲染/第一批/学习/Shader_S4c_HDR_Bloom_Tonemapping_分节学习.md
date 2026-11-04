# Shader S4c：HDR、Bloom与Tonemapping对照

本课接在S4b后面，先理解余烬颜色怎样经过后处理显示出来，再进入S5光照。使用Unity原生Bloom和Tonemapping，不新增运行脚本。

打开[练习场景](../../../../Assets/ShaderLearning/Scenes/S4c_HDRBloomTonemapping.unity)。上方从左到右是输出倍率为0.25、1、4、8的白色样片，下方是固定在半消融状态的球体。观察Game视图，建议固定为1280×720，整个实验保持相同尺寸。

## 1. 先沿颜色的传递顺序阅读

本课没有新增C#方法调用。GPU入口和URP后处理的执行关系如下：

```text
GPU执行S4c_HDRColor.vert，变换顶点位置
    → 光栅化
    → GPU执行frag，返回Base Color × Intensity
    → 写入相机颜色缓冲区
    → URP从图像提取亮部，生成Bloom模糊纹理
    → Uber后处理合成原图与Bloom
    → 应用Post Exposure、Tonemapping和颜色分级
    → 输出到显示目标
```

这是本项目当前使用的LDR颜色分级路径。Tonemapping与颜色分级、Bloom合成可以在同一个全屏Pass中执行，不代表每个概念各有一个Pass。球体使用原S4b的`vert`、`frag`，输出颜色进入同一条后处理路径。

对应资产：

- [S4c_HDRColor.shader](../../../../Assets/ShaderLearning/Shaders/S4c_HDRColor.shader)：沿用S1，只增加HDR颜色面板和输出倍率。
- [S4c_Brightness4.mat](../../../../Assets/ShaderLearning/Materials/S4c_Brightness4.mat)：以白色乘4为例，其他三个样片只有倍率不同。
- [S4c_FrozenBurning.mat](../../../../Assets/ShaderLearning/Materials/S4c_FrozenBurning.mat)：继续使用S4b Shader，消融进度0.5、闪动强度0；其余参数从原材质复制。
- [S4c_PostProcessing.asset](../../../../Assets/ShaderLearning/Settings/S4c_PostProcessing.asset)：本场景使用的Volume Profile。

## 2. Shader输出超过1是什么意思

先看`Properties`中的`_Intensity`，再看`UnityPerMaterial`，最后读`frag`：

```hlsl
return half4(_BaseColor.rgb * _Intensity, 1.0);
```

白色`(1,1,1)`乘4得到`(4,4,4)`。这里没有`saturate`，因此Shader没有主动把它压到1。`half`也可以表达4和8，并非只能保存0到1。

`[HDR]`改变材质颜色选择器，让它支持高亮度输入；真正写入图像的数值仍由HLSL计算。本实验保持Base Color为白色、颜色选择器的Exposure为0，仅调整独立的Intensity，避免两个倍率一起变化。

接下来由渲染目标的格式决定是否能够保留这些值。HDR颜色缓冲区可以保留大于1的亮度，让后处理继续区分1、4、8。关闭HDR后，普通颜色缓冲区无法完整保留这部分范围，后面的效果也无法还原已经丢失的亮度差别。

本课学习的是**渲染过程中的HDR**。普通显示器也能做实验；HDR显示器输出是另一项设置，练习相机已关闭HDR Output，统一观察普通显示范围的结果。

## 3. Bloom怎样形成光晕

Bloom读取已经渲染好的画面，筛选亮部，对亮部图像进行降采样、模糊和合成。因此它能把亮边的影响扩散到物体轮廓之外的背景。

本课固定参数：

| 参数 | 初始值 | 本课观察内容 |
| --- | --- | --- |
| Threshold | 1 | 选择哪些亮部参与；URP面板以Gamma空间表达阈值，内部转换后计算 |
| Intensity | 0.35 | 控制合成的光晕强度；设为0关闭Bloom |
| Scatter | 0.5 | 控制扩散表现；本次比较期间保持不变 |
| Tint | 白色 | 保留输入亮部的颜色 |
| Filter | Gaussian | 固定滤波算法，不混入算法差异 |
| High Quality Filtering | 开启 | 固定采样质量 |
| Dirt Intensity | 0 | 不引入镜头污渍 |

阈值附近有柔和过渡，所以输出1的样片也可能产生少量Bloom，不能用“恰好等于1，所以一定完全不发光”判断效果是否正确。

Bloom不会创建真正的飞散火星，也不会自动照亮旁边的模型。现在球体仍使用无光照材质，真实表面光照和空间中的粒子留到后续阶段。

## 4. Tonemapping怎样影响余烬颜色

Tonemapping将较大的亮度范围映射到目标显示范围。颜色仍在画面里，但原本很大的数值差异被压缩，亮部不再只靠最终截断显示。

| 模式 | 比较重点 |
| --- | --- |
| None | 不应用色调映射曲线；当前普通显示输出仍有范围限制，高亮可能截成白色 |
| Neutral | 比较亮度压缩后，亮边的渐变和颜色保留情况 |
| ACES | 与Neutral比较亮部、整体对比以及橙红色的色相和饱和度变化 |

ACES不是“自动变真实”的开关。先保持材质和曝光不变，观察曲线带来的差异，再根据整体美术目标选择。四块灰白样片便于看亮度，球体上的黄、橙、红更适合看颜色变化。

`Color Adjustments / Post Exposure`固定为0。本版本URP在Bloom提取之后应用它，因此提高Post Exposure与提高材质发光强度并不等价：前者不会把原本未达到Bloom阈值的输入重新送进亮部提取。

项目当前`PC_RPAsset`开启HDR渲染，但Color Grading Mode为Low Dynamic Range。这两个设置含义不同。本地URP源码的`UberPostProcessPass`会在LDR颜色分级路径中启用None、Neutral或ACES，所以当前实验不需要改项目级管线资产。

## 5. Unity配置与对照操作

### 5.1 打开后先确认固定条件

1. 保存当前场景，再单独打开`Assets/ShaderLearning/Scenes/S4c_HDRBloomTonemapping.unity`，不要叠加加载正式场景。
2. 打开Game视图，设为1280×720。四块样片从左到右为0.25、1、4、8，下方球体有静止的消融缺口与余烬亮边。
3. 选中`Main Camera`：Rendering中的Post Processing开启，Output中的HDR为Use Pipeline Settings。相机为固定的正交视角，不需要进入Play模式就能比较。
4. 选中`S4c Post Processing`，确认Profile指向`S4c_PostProcessing`。初始为Bloom Intensity 0.35、Tonemapping Neutral。
5. Color Adjustments的曝光、对比、色相和饱和度均为0，滤色为白色。White Balance为0，Lift/Gamma/Gain为中性值，暗角和运动模糊强度为0。保持这些值不变。

项目默认Volume Profile带有调色，管线默认Profile还带有Bloom与暗角。因此本实验明确覆盖这些值。**关闭Bloom时把Intensity设为0，并保留参数左侧的覆盖勾选；不要通过取消覆盖勾选或禁用整个组件来做对照。** Tonemapping也保持Mode的覆盖勾选，直接切换Mode。

### 5.2 按顺序做六组比较

相机Output里的HDR通常提供Off与Use Pipeline Settings。下面“开启”表示Use Pipeline Settings；项目PC管线的HDR已经开启。这里调整的是HDR，不是HDR Output。

| 编号 | 相机HDR | Bloom Intensity | Tonemapping | 主要观察 |
| --- | --- | --- | --- | --- |
| A | 开启 | 0 | None | 上方1、4、8最终是否都接近白色；球体亮边是否丢失颜色层次 |
| B | 开启 | 0.35 | None | 保持A的其他条件，只看背景中新增的光晕与高亮差异 |
| C | 关闭 | 0.35 | None | 与B比较：高亮差异丢失后，4和8的光晕区别是否减小 |
| D | 开启 | 0 | Neutral | 与A比较：没有Bloom也能看到Tonemapping带来的亮度压缩 |
| E | 开启 | 0.35 | Neutral | 与D比较Bloom，与B比较Tonemapping |
| F | 开启 | 0.35 | ACES | 与E比较余烬的颜色、亮部层次和整体对比 |

每组在同一Game视图尺寸下截一张图，建议命名`S4c_A.png`到`S4c_F.png`。先完成这一轮，再调整参数。实验结束恢复E：HDR开启、Bloom Intensity 0.35、Tonemapping Neutral。

这些是观察方向，实际截图仍需要在Unity确认。输出4和8经过曲线后也可能很接近，不能要求最终画面保持两倍的视觉亮度。

### 5.3 看不到变化时沿渲染流程检查

- 所有对象变粉色：先看Console中的Shader编译错误，确认当前管线是URP。
- None、Neutral、ACES没有明显区别：确认在Game视图比较、相机Post Processing开启、选中的是S4c Profile、Mode覆盖勾选开启。
- Intensity为0仍有光晕：确认没有叠加打开其他场景，且Intensity覆盖勾选仍开启。
- 4和8始终一样：先看B组的光晕，确认相机HDR开启；只看None模式下已经截成白色的中心区域，无法判断中间图像是否保留HDR。
- 两边样片被裁掉：将Game视图恢复为16:9，不要移动相机或样片来适应竖屏比例。

## 6. 留下第一份渲染分析记录

完成视觉对照后，可以先做一次简单观察，不要求本批写自定义Pass：

1. 使用Frame Debugger捕获E组，找到Bloom预过滤、降采样和上采样相关事件，以及最后的Uber后处理；名称以当前Unity版本显示为准。
2. 查看Bloom相关中间纹理，辨认背景大部分变暗、亮边保留，以及逐渐扩散的结果。切换D组后重新捕获，比较Bloom相关工作是否消失。
3. 用Frame Debugger中的实际渲染目标格式判断HDR，不靠最终PNG推断。PNG记录显示结果，不保留渲染过程中的HDR数值。
4. 性能测量时关闭Frame Debugger，在相同分辨率、相机与质量配置下预热，分别采集D、E的GPU时间。若当前平台没有GPU数据，记录“不可用”，不要用总帧时间代替Bloom耗时。小场景差值可能低于测量噪声，稳定性不够时如实记录。

| 记录项 | 当前状态 |
| --- | --- |
| Unity版本 | 6000.4.10f1；实际运行时核对 |
| Game视图分辨率 | 计划1280×720，待用户运行 |
| A至F截图 | 待用户采集 |
| Bloom中间纹理与HDR目标格式 | 待用户查看 |
| D组GPU时间 / E组GPU时间 | 待测量，不预填结果 |

## 7. 本批完成边界

已创建练习Shader、四个亮度材质、固定消融材质、独立Volume Profile和场景；静态检查覆盖资产引用、场景内部引用、固定参数与项目默认调色的覆盖。没有运行Unity、编译Shader或采集实际截图、GPU数据，视觉结果等待用户反馈。

本课完成的标准是：能够解释HDR保留了什么、Bloom扩散了什么、Tonemapping改变了什么，并留下同条件对照。之后进入S5主光照、法线与阴影；火星粒子和手写Bloom各自另开一批。

参考：[Unity Bloom参数说明](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-bloom.html)、[Unity Tonemapping说明](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-tonemapping.html)。当前执行顺序还核对了项目本地URP包中的`BloomPostProcessPass.cs`、`UberPostProcessPass.cs`及`Shaders/PostProcessing/Common.hlsl`，未修改包源码。
