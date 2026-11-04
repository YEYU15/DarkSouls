# Shader S3：用噪声与clip让物体消融

本课沿用S2的UV和贴图采样，新增灰度噪声与片元裁剪。最终目标和后续批次见[Shader阶段开发任务](../开发/Shader_阶段开发任务.md)。当前只在练习模型上手动调整进度，先理解缺口怎样产生。

源码：[S3_Dissolve.shader](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)。材质：[S3_Dissolve.mat](../../../../Assets/ShaderLearning/Materials/S3_Dissolve.mat)。新增的[噪声图](../../../../Assets/ShaderLearning/Textures/LearningDissolveNoise.png)是程序按固定随机种子生成的平滑灰度数据，材质已指定它和原来的石砖贴图。

当前状态：源码、材质与噪声数据已添加，用户反馈大概看懂；Unity编译和显示未单独确认。学习材质已统一移入`Assets/ShaderLearning/Materials`，原参数和GUID保留。S1、S2资产及正式敌人材质没有被本课替换。

## 1. 本课的执行与数据传递关系

```text
网格第一组UV → vert(input)
    ├─ TRANSFORM_TEX(input.uv, _BaseMap)  → output.baseUV
    └─ TRANSFORM_TEX(input.uv, _NoiseMap) → output.noiseUV
GPU插值两个UV → frag(input)
    ├─ SAMPLE_TEXTURE2D：读取噪声红通道，得到noise
    ├─ lerp：把材质进度映射为threshold
    ├─ clip(noise - threshold)
    │    ├─ 小于0：丢弃当前片元
    │    └─ 大于等于0：继续计算颜色
    └─ SAMPLE_TEXTURE2D：读取石砖颜色，再乘_BaseColor
```

GPU分别执行`vert`与`frag`，中间负责光栅化和插值；`vert`没有直接调用`frag`。`TRANSFORM_TEX`、`SAMPLE_TEXTURE2D`是编译时展开的宏；`lerp`和`clip`是HLSL内置函数，不是C#回调。本课没有C#脚本。

## 2. 两张贴图怎样分别收到UV

源码位置：[Properties、Attributes、Varyings与vert](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)。颜色贴图与噪声贴图都从`Attributes.uv`出发，但分别使用各自的平铺和偏移。

```hlsl
output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
```

`Varyings.baseUV : TEXCOORD0`和`Varyings.noiseUV : TEXCOORD1`使用两个插值通道。这里的`TEXCOORD1`只是在顶点输出中传递第二份数据，不代表程序读取了模型的第二组UV：两行运算的输入都还是第一组`input.uv`。

`_BaseMap_ST`、`_NoiseMap_ST`放在`UnityPerMaterial`里；纹理与采样器在缓冲区外声明，写法与S2相同。调整Noise Map的Tiling，只改变缺口分布；调整Base Map的Tiling，只改变石砖图案。

## 3. frag怎样把灰度当作消失顺序

源码位置：[frag中的noise采样](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)。

```hlsl
float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV).r;
```

这张图的RGB相同，所以读红通道就能得到灰度值。此时灰度不用于显示颜色，而用于决定当前位置何时消失。值越低的位置会越早被裁掉，值越高的位置会保留到后面。

噪声图作为数据导入，已关闭`sRGB (Color Texture)`，避免把灰度控制值按颜色进行sRGB到线性的转换；石砖图仍按颜色贴图读取。本课不要求学习噪声生成算法，先把这张图当作一份分布在表面上的0到1数值。

## 4. 进度怎样变成阈值，clip怎样决定去留

源码位置：[frag中的threshold与clip](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)。

```hlsl
float threshold = lerp(-0.01, 1.01, _DissolveAmount);
clip(noise - threshold);
```

`lerp(a, b, t)`按`t`在两个数之间线性插值，等价于`a + (b - a) * t`。这里把材质中0到1的进度映射成略超出噪声范围的阈值：

| Dissolve Amount | threshold | 现象 |
| --- | --- | --- |
| 0 | -0.01 | 噪声都大于阈值，完整保留 |
| 0.5 | 0.5 | 噪声小于0.5的位置消失，其他位置保留 |
| 1 | 1.01 | 阈值高于最大噪声值，全部消失 |

小幅超出0到1是为了保证两端明确。如果直接使用阈值1，噪声刚好为1时，差值为0，`clip(0)`仍会保留这个片元。

例如阈值为0.5时，当前位置噪声为0.2，差值为-0.3，片元被丢弃；噪声为0.8时差值为0.3，片元保留。依据是[HLSL clip定义](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-clip)：参数小于0时丢弃。

阈值0.5不保证恰好消失一半面积，这取决于噪声分布、模型UV和当前视角。连续拖动时，同一位置由保留变为消失；它并没有逐渐变透明。

## 5. 保留的片元怎样显示原图

源码位置：[frag末尾的颜色采样与return](../../../../Assets/ShaderLearning/Shaders/S3_Dissolve.shader)。

```hlsl
half4 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV);
return half4(textureColor.rgb * _BaseColor.rgb, 1.0);
```

这段延续S2。通过`clip`的片元继续显示石砖，被丢弃的位置露出后面的物体或背景。不透明绘制状态保持原样，不需要开启透明混合；被裁掉的片元也不会像黑色颜料一样把背景盖住。

`clip`只裁掉表面片元，不会给模型生成内部切面或封口；缺口边缘没有厚度是这种表面裁剪的正常限制。

本课没有光照、投射阴影或专门的深度Pass，也没有余烬边缘和火星。正式敌人身体、装备、阴影的统一消融，留到材质适配阶段处理，不能把当前练习材质直接视为最终角色材质。

## 6. 在Unity中观察消融

1. 等待新增资产导入，检查Console有无`S3_Dissolve.shader`相关错误。
2. 使用S1、S2的练习方块，将`Assets/ShaderLearning/Materials/S3_Dissolve.mat`拖到方块上，不替换正式敌人材质。
3. 选中材质，确认Shader为`DarkSouls/Learning/S3_Dissolve`，Base Map是石砖、Noise Map是新增灰度噪声、Base Color为白色。
4. 将`Dissolve Amount`设为0，应看到完整的石砖方块。
5. 缓慢拖向0.5，再拖到1，应观察到缺口扩大，最后完全消失。再拖回0，应恢复完整。
6. 保持进度约0.5，将Noise Map的Tiling由`(1, 1)`改为`(2, 2)`，应看到消融图案重复得更多，石砖图案不随之缩小。
7. 测试后恢复进度0，Noise Map的Tiling恢复`(1, 1)`，Offset保持`(0, 0)`。

噪声的导入设置应关闭sRGB、使用Repeat和Bilinear；本课已在meta中配置。没有指定噪声图时，默认灰图会导致大量片元在同一阈值附近一起消失，无法得到分散的缺口。

本课最小检查是：没有Shader编译错误；进度0完整、1消失、中间值有缺口；进度倒退能够恢复。[离线检查脚本](../../../../.workbuddy/validation/shader-s3/CheckDissolve.ps1)已验证阈值范围、噪声数据采样和保留数量递减；此结果不代表Shader编译通过，实际显示结果等待用户反馈。

## 7. 一个可恢复的小练习

临时把噪声采样语句改成`float noise = 0.5;`。所有位置现在共享同一个值，进度低于中点时全部保留，高于中点时一起消失。随后恢复原采样语句。

这说明`clip`只负责比较和丢弃，噪声图负责让不同位置具有不同的消失顺序。继续阅读已添加的[S4余烬边缘](Shader_S4_余烬边缘_分节学习.md)，利用同一份噪声与阈值差值选出亮边。
