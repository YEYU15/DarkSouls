# Shader S4b：从纯色边带到燃烧渐变

本课按用户对真实感的反馈，在S4之后增加一批表面表现改进，暂缓进入S5光照。保留S4硬边算法与材质，只更正其中“没有Bloom一定截断HDR”的注释；新增[S4b_BurningDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S4b_BurningDissolve.shader)与[S4b_BurningDissolve.mat](../../../../Assets/ShaderLearning/Materials/S4b_BurningDissolve.mat)，便于对照。

本课目标是更自然的艺术化燃烧表现，不是物理温度模拟。主体仍为无光照Shader，角色光照、阴影与火星尚未接入。

## 1. 先判断外部建议中的适用范围

| 建议 | 本次处理 |
| --- | --- |
| 1、2、4、6：柔和过渡、冷热配色、焦化和亮度衰减 | 合并实现，复用同一份消融差值 |
| 7：保留原图，叠加自发光 | 实现，先压暗原图，再加上发光颜色 |
| 5：让燃烧跳动 | 只让亮度随时间轻微起伏，不移动用于clip的噪声 |
| 3、13：边缘宽度更稳定 | 本次仍用噪声差值。燃烧区域不必处处等宽；像素宽度归一化留到有明确视觉需要时再做 |
| 8：用smoothstep改善锯齿 | 柔化颜色过渡已经实现，但clip裁剪的几何轮廓仍是硬切，不能把两者当成同一个问题 |
| 9：加入Fresnel | 当前不添加。视角相关变亮是一种风格选择，不是燃烧必须具备的物理规则 |
| 10：HDR、Bloom与Tonemapping | 需要区分。Bloom扩散高亮，Tonemapping映射显示范围；没有Bloom不意味着HDR值必然立即截断，本轮不改场景后处理 |
| 11：进度曲线 | 线性进度不必然逐帧跳变；视觉速度也取决于噪声分布和更新频率。自动播放曲线仍留在C#驱动阶段 |
| 12：默认灰图像开关 | 判断成立。材质已指定真正的噪声，新工具也能持续生成不同噪声 |

两段外部示例也需要留意：直接用`baseColor * 0.2`作为最终底色，会把远离边缘的表面一起压暗；给clip噪声持续加入时间偏移，则可能让已经消失的区域重新出现。本次分别用局部焦化遮罩和稳定的裁剪采样避免这两种结果。

## 2. 新增运算的执行顺序

```text
GPU执行vert：位置与两份UV，沿用S4
    → 光栅化与插值
    → GPU执行frag
        → 稳定采样noise，计算threshold与dissolveDistance
        → clip：确定当前片元是否保留
        → 将保留区域的差值归一化为t
        → smoothstep得到热量heat与冷热颜色heatColor
        → 用charMask局部压暗原图，得到charredBase
        → 细节噪声与时间只用于亮度起伏flicker
        → 原图底色 + 自发光emission
```

没有新增C#调用这段Shader。`vert`与`frag`仍是GPU入口，`smoothstep`、`saturate`、`sin`、`lerp`是HLSL内置函数；采样仍通过`SAMPLE_TEXTURE2D`宏。

## 3. 保持clip不动，再把差值变成渐变

源码位置：[frag前半段](../../../../Assets/ShaderLearning/Shaders/S4b_BurningDissolve.shader)。噪声采样、阈值与clip保持S3/S4的方向，时间没有进入这段计算。

```hlsl
float t = saturate(dissolveDistance / _EdgeWidth);
float heat = 1.0 - smoothstep(0.0, 1.0, t);
```

`saturate`将数值限制在0到1。紧贴缺口时`t`接近0，走到发亮区外侧时`t`达到1。`smoothstep(0, 1, t)`在两端平缓过渡，取反后热量从1降到0；不像S4的step那样只输出两个离散值。定义见[HLSL smoothstep](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-smoothstep)。

`Edge Width`和`Char Width`的滑动条范围都是0.001到0.2，直接使用材质中的正数宽度。按用户2026-10-19的要求，取消max兜底与宽度为0的关闭判断。

```hlsl
float burnActive = smoothstep(0.0, 0.04, _DissolveAmount);
```

这个因子让起始阶段的燃烧着色逐渐出现。进度0时它为0，完整表面不会预先变黑或发亮；进度1时表面已经由clip全部丢弃。

## 4. 热量怎样控制颜色和焦化

源码位置：[heatColor、charMask与charredBase](../../../../Assets/ShaderLearning/Shaders/S4b_BurningDissolve.shader)。

```hlsl
half3 heatColor = lerp(_HotColor.rgb, _EdgeColor.rgb,
    smoothstep(0.0, 0.7, t));
```

缺口附近先使用浅黄色`Hot Color`，向外变成橙红色`Ember Color`；同时乘上逐渐减弱的`heat`，外侧亮度也随之下降。因此颜色变化和亮度变化分别有自己的计算。

焦化遮罩在发亮区内保持较强，在`Char Width`范围内逐渐退回0：

```hlsl
half3 charredBase = baseColor * (1.0 - _CharStrength * charMask);
```

远离边缘时`charMask = 0`，原图不变。靠近边缘时原图变暗但仍保留砖缝等细节，不是覆盖一整条纯黑色。最终将发光叠加上去，从缺口向外可观察到浅黄、橙红、暗化的原图，再过渡回正常原图。

## 5. 闪动为什么只影响发光

源码位置：[detail、pulse、flicker与emission](../../../../Assets/ShaderLearning/Shaders/S4b_BurningDissolve.shader)。再次采样同一张噪声，但使用更密的UV，给不同位置提供不同的起伏相位。

```hlsl
float pulse = 0.5 + 0.5 * sin(_Time.y * _FlickerSpeed
    + detail * 6.2831853);
```

`sin`在-1到1之间变化，乘0.5再加0.5后得到0到1。`Flicker Speed`控制时间变化速度，细节噪声让不同位置不完全同时明灭。`Flicker Strength = 0`时亮度不随时间变化；速度为0时相位保持静止。

```hlsl
return half4(charredBase + emission, 1.0);
```

这里是底色加上发光，不是把原图完全替换掉。亮度乘数为0时只剩焦化的原图；将`Edge Intensity`和`Char Strength`都设为0，可以关闭燃烧着色而保留消融。RGB可以超过1，但不会因此自动照亮地面；Bloom光晕和角色光照仍是后续渲染过程。关于Bloom的Threshold与Intensity，可参考[Unity官方说明](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-bloom.html)。

## 6. 在Unity中与S4对照

1. 等待导入，检查Console中的Shader和编辑器C#编译错误。
2. 将`Assets/ShaderLearning/Materials/S4b_BurningDissolve.mat`拖到练习方块，保持Base Color为白色，把消融进度调到约0.5。
3. 在S4和S4b材质之间切换，比较纯色带与渐变、原图纹理是否被保留，以及边缘外侧的焦化。
4. 先把`Flicker Strength`设为0，集中观察静态颜色；再在Play模式中恢复0.25，保持消融进度不变，观察亮度轻微起伏而缺口位置不移动。
5. 调整`Edge Width`控制热区，`Char Width`控制外侧过渡，`Char Strength`控制原图压暗程度。两种宽度仍是噪声数值单位，不是像素厚度。
6. 检查进度0完整且不预先变黑，进度1完全消失；两种宽度的滑动条最小都为0.001，观察较窄时的效果后恢复默认值。
7. 如亮度3看起来偏白，可先降到1附近再观察配色。当前没有改动场景Bloom与Tonemapping，画面上的高亮显示仍受现有后处理配置影响。

S4b默认指定新增的[三层细节噪声](../../../../Assets/ShaderLearning/Textures/LearningDissolveNoise_Detail.png)。它使用下面工具中的实际数值算法生成，参数为256分辨率、种子20261018、基础网格8、细节3层。原128噪声与S3/S4材质保留。

## 7. 噪声生成工具与检查结果

从Unity菜单`Tools → Shader Learning → Generate Dissolve Noise`打开生成窗口。工具的调用顺序、参数解释和操作见[噪声生成工具学习](Shader_噪声生成工具_分节学习.md)。

本轮已独立编译编辑器工具，并运行噪声复现、插值、周期边界和S4b公式边界检查，脚本见[RunChecks.ps1](../../../../.workbuddy/validation/shader-s4b/RunChecks.ps1)。这些检查没有执行Unity窗口操作、Unity中的PNG导入或Shader编译；实际显示和工具运行仍等待用户验证。

可恢复练习：将`_CharStrength`设为0观察没有焦化的结果，再将`_EdgeIntensity`设为0观察只有焦化的结果。这样可以分别理解“原图压暗”和“叠加发光”，操作后恢复默认值。
