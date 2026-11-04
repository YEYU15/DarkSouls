# Shader S4：给消融缺口加上余烬亮边

S3使用`noise - threshold`决定片元去留，S4复用同一个差值，选出尚未消失、但靠近消失边界的位置，输出橙红色的亮边。本课继续手动调整材质参数，不接入角色死亡、C#自动播放或火星粒子。

源码：[S4_EmberDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S4_EmberDissolve.shader)。材质：[S4_EmberDissolve.mat](../../../../Assets/ShaderLearning/Materials/S4_EmberDissolve.mat)。噪声与颜色贴图复用S3，阶段安排见[开发任务](../开发/Shader_阶段开发任务.md)。

学习材质现在统一位于`Assets/ShaderLearning/Materials`。S1、S2、S3的材质连同meta一起移动，原有参数和GUID保持不变；S4是独立新增的Shader和材质，方便与S3对照。

当前状态：源码、材质和学习说明已添加；检查结果见开发任务。Unity中的Shader编译、实际亮边显示与学习反馈等待用户确认。

## 1. 先看本课的执行与数据传递关系

```text
GPU执行vert：转换顶点位置，并分别计算颜色UV与噪声UV（沿用S3）
    → GPU光栅化、插值
    → GPU执行frag
        → 采样noise，计算threshold（沿用S3）
        → dissolveDistance = noise - threshold
        → clip(dissolveDistance)：负值片元被丢弃
        → step选出0到Edge Width之间的差值，得到edgeMask
        → 阈值还小于0时关闭edgeMask，保证进度0没有亮边
        → 采样原图，计算余烬颜色
        → lerp按edgeMask选择原图或余烬颜色
        → 输出不透明颜色
```

`vert`与`frag`是GPU入口，不是彼此直接调用。新增运算都在`frag`内，按代码顺序读取同一份采样结果。本课的`step`和`lerp`是HLSL内置函数；`SAMPLE_TEXTURE2D`、`TRANSFORM_TEX`仍是宏。

## 2. frag怎样继续使用S3的消融差值

源码位置：[S4_EmberDissolve.shader中的frag前半段](../../../../Assets/ShaderLearning/Shaders/S4_EmberDissolve.shader)。噪声、阈值和裁剪方向与S3相同：

```hlsl
float dissolveDistance = noise - threshold;
clip(dissolveDistance);
```

这个差值不是模型上的米数，也不是屏幕上的像素距离，而是噪声值与阈值之间的数值差。

| 差值 | 位置含义 | 处理 |
| --- | --- | --- |
| 小于0 | 低于当前消融阈值 | 被clip裁掉 |
| 等于0或稍大于0 | 刚好达到阈值、接近消失的一侧 | 选择为余烬边缘 |
| 明显大于0 | 远离当前阈值 | 显示原贴图 |

所以同样的`Edge Width`在不同噪声图或不同Noise Map Tiling下，屏幕上看到的厚度可以不同。噪声变化缓慢的区域，色带可能比较宽；它不是一条保证等像素宽的描边。

## 3. step怎样把数值比较变成遮罩

源码位置：[frag中edgeMask的计算](../../../../Assets/ShaderLearning/Shaders/S4_EmberDissolve.shader)。

```hlsl
float edgeMask = 1.0 - step(_EdgeWidth, dissolveDistance);
edgeMask *= step(0.0, threshold);
```

`step(a, x)`在`x < a`时返回0，在`x >= a`时返回1，边界相等时也是1。官方定义见[HLSL step](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-step)。

第一行将结果用`1 - ...`反过来。假设宽度为0.05，在已经通过clip的片元中：

| dissolveDistance | step结果 | edgeMask |
| --- | --- | --- |
| 0 | 0 | 1，选中边缘 |
| 0.02 | 0 | 1，选中边缘 |
| 0.05 | 1 | 0，使用原图 |
| 0.2 | 1 | 0，使用原图 |

选中的区间是`0 <= dissolveDistance < _EdgeWidth`。宽度为0时，没有通过clip的差值能够落在这个区间里，因此边缘关闭。

第二行负责起始状态。进度为0时，S3的阈值是-0.01；最低噪声附近也可能落在边缘宽度范围内，但物体此时应该完整显示原图。`step(0.0, threshold)`在阈值小于0时返回0，将遮罩关闭。

`edgeMask`是一份数值遮罩，本课不为它生成新贴图。0表示使用原图，1表示使用余烬颜色；它也不负责裁剪，裁剪仍由前面的clip完成。

## 4. lerp怎样把遮罩变成表面颜色

源码位置：[frag中baseColor、emberColor与finalColor](../../../../Assets/ShaderLearning/Shaders/S4_EmberDissolve.shader)。

```hlsl
half3 emberColor = _EdgeColor.rgb * _EdgeIntensity;
half3 finalColor = lerp(baseColor, emberColor, edgeMask);
```

`baseColor`仍然是颜色贴图乘`Base Color`的结果。新增的三个参数分别表示：

| 材质参数 | 含义 | 默认值 |
| --- | --- | --- |
| Edge Width | 噪声差值中选作亮边的宽度 | 0.05 |
| Edge Color | 余烬的RGB颜色 | 橙红色 |
| Edge Intensity | 余烬颜色的亮度乘数 | 3 |

S3已经用过`lerp`计算阈值。本课用它处理RGB向量：遮罩为0时返回`baseColor`，为1时返回`emberColor`。当前step遮罩只有0和1，所以先看到一条边界清楚的色带，不会自动出现柔和渐变。

默认边缘颜色`(1, 0.15, 0.02)`乘亮度3，输出为`(3, 0.45, 0.06)`，红分量大于1。亮度为0会将边缘目标颜色设为黑色；要关闭边缘，用`Edge Width = 0`。两个颜色参数的Alpha都不参与透明度，输出Alpha固定为1。

## 5. 为什么亮边不一定有光晕

本课Shader直接输出较亮的颜色。边缘表面出现橙红色，不需要先开启Bloom；向周围扩散的光晕则属于后处理效果。

若想额外观察Bloom，需要练习场景的HDR渲染、相机后处理和有效Volume中的Bloom配置相互配合，调节Bloom的Threshold与Intensity也会改变结果。可参考[Unity URP Bloom说明](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-bloom.html)。本轮没有修改相机、Volume或场景配置，光晕不列为本课的必要验收。

本课仍是无光照练习，亮边不会自动照亮附近地面或其他模型，也没有生成真正向外飞散的火星。正式角色的光照、装备和阴影处理继续留给后续阶段。

## 6. 在Unity中配置并观察

1. 等待Unity导入新增Shader、材质和移动后的资产，检查Console中有无`S4_EmberDissolve.shader`相关错误。旧场景对S1到S3材质的引用应继续有效。
2. 选中`Assets/ShaderLearning/Materials/S4_EmberDissolve.mat`，确认Shader为`DarkSouls/Learning/S4_EmberDissolve`，两张贴图已指定。
3. 将材质拖到现有练习方块上。进度为0时，模型应完整显示石砖，没有余烬色带。
4. 将`Dissolve Amount`缓慢拖到约0.5，应看到缺口附近出现橙红色带；继续拖动，色带应随消融边界移动。
5. 保持中间进度，把`Edge Width`分别设为0、0.02、0.08，观察亮边关闭、变窄与变宽。测试后恢复0.05。
6. 更改`Edge Color`观察色带颜色变化；调整`Edge Intensity`观察亮度。没有Bloom时不要把“没有周围光晕”判断为Shader失效。测试后恢复橙红色与亮度3。
7. 将进度拖到1，应完全消失；再拖回0，应恢复完整原图且没有亮边。

最小验证：Shader没有编译错误；消融与S3一致；边缘颜色跟随缺口；宽度、颜色、亮度参数有效；进度0和1的状态正确。实际运行反馈由用户提供。

## 7. 一个可恢复的小练习

把颜色混合临时改成`half3 finalColor = half3(edgeMask, edgeMask, edgeMask);`，保留前面的clip。

此时被选为边缘的位置是白色，保留区域的其他位置是黑色，缺口仍被裁掉。观察后恢复`lerp`语句。这个练习把“选中哪些片元”和“选中后显示什么颜色”分开，让你直接看到数值遮罩。
