# Shader S2：贴图与UV

S1已经能够输出材质指定的纯色。S2让模型按UV读取贴图，并在此基础上调整颜色、平铺和偏移，继续使用ShaderLab与HLSL。

本课新增[S2_Texture.shader](../../../../Assets/ShaderLearning/Shaders/S2_Texture.shader)与[S2_Texture.mat](../../../../Assets/ShaderLearning/Materials/S2_Texture.mat)，材质已指定项目原有的[石砖贴图](../../../../Assets/Art/Textures/brick_pavement_0100_02_preview.jpg)。S1的Shader、材质和现有场景保持原样。

当前状态（2026-10-18）：S2源码与练习材质已添加，材质引用和使用的宏已核对；用户反馈“大概看懂”，未单独确认全部Unity操作。后续按用户安排优先学习消融Shader，受击闪色已取消；进度见[Shader阶段任务](../开发/Shader_阶段开发任务.md)。

## 1. 先看本课新增的数据传递与执行关系

```text
材质的Base Map → _BaseMap贴图、sampler_BaseMap采样器
材质的Tiling、Offset → _BaseMap_ST
材质的Base Color → _BaseColor

网格顶点的位置与第一组UV → Attributes
    → GPU执行vert(input)
        ├─ TransformObjectToHClip：转换顶点位置，与S1相同
        └─ TRANSFORM_TEX：对顶点UV应用平铺和偏移
    → 输出Varyings
    → GPU光栅化三角形，对uv进行透视校正插值
    → GPU执行frag(input)
        ├─ SAMPLE_TEXTURE2D：按片元UV读取贴图颜色
        └─ 贴图RGB × _BaseColor.rgb → 输出RGB，Alpha固定为1
```

`vert`和`frag`仍由GPU分别执行，不是`vert`在C#或HLSL中直接调用`frag`。`TransformObjectToHClip`是函数；`TRANSFORM_TEX`和`SAMPLE_TEXTURE2D`是宏，编译时展开为对应运算或平台采样写法。本课没有新增C#方法或事件。

S1的`frag()`不需要输入。S2改成`frag(Varyings input)`，因为每个片元需要自己对应的UV；它收到的UV是GPU插值后的值，不是把某个顶点的UV直接复制到整个三角形。

## 2. 材质怎样把贴图和参数交给Shader

源码位置：[S2_Texture.shader中的Properties、纹理声明与UnityPerMaterial](../../../../Assets/ShaderLearning/Shaders/S2_Texture.shader)。

```shaderlab
[MainTexture] _BaseMap("Base Map", 2D) = "white" {}
_BaseColor("Base Color", Color) = (1, 1, 1, 1)
```

`_BaseMap`是程序里的参数名，`Base Map`是材质Inspector中的标签，`2D`表示二维贴图。`[MainTexture]`把它标为材质主贴图；本课采样仍然使用明确的`_BaseMap`名字。

没有指定图片时使用默认白色贴图。材质已经保存了石砖贴图、Tiling `(1, 1)`、Offset `(0, 0)`与白色的`Base Color`，可以直接开始观察。

```hlsl
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    float4 _BaseMap_ST;
CBUFFER_END
```

先把它们分别理解为：

| 声明 | 用途 |
| --- | --- |
| `TEXTURE2D(_BaseMap)` | 声明要读取的贴图资源 |
| `SAMPLER(sampler_BaseMap)` | 声明读取这张贴图时使用的过滤、寻址设置 |
| `half4 _BaseColor` | 接收材质保存的RGBA颜色 |
| `float4 _BaseMap_ST` | 接收该贴图的平铺、偏移数值 |

贴图与采样器放在常量缓冲区外；颜色和四个平铺、偏移数值放在`UnityPerMaterial`中。`_BaseMap_ST`不必再加一条`Properties`声明，Unity会根据`_BaseMap`的材质配置提供它；后缀`_ST`要与宏的命名约定一致。

## 3. vert怎样读取UV并应用平铺和偏移

源码位置：[S2_Texture.shader中的Attributes、Varyings与vert](../../../../Assets/ShaderLearning/Shaders/S2_Texture.shader)。执行关系是网格UV进入`Attributes.uv`，经过`vert`处理后写入`Varyings.uv`。

UV是二维坐标，表示“到图片的哪个位置取颜色”。它独立于物体的位置；本课直接使用模型已经保存的第一组UV，不会自动展开模型或生成UV。

```hlsl
// Attributes和Varyings中都新增这一项。
float2 uv : TEXCOORD0;
```

`float2`包含两个浮点分量，分别作为U、V。在顶点输入中，`TEXCOORD0`让Unity提供网格第一组UV；在顶点输出与片元输入之间，它标识传递数据所用的插值通道。这个名字不意味着通道只能传UV，只是本课恰好用它传UV。

对常见的0到1的UV区域，`(0, 0)`和`(1, 1)`描述贴图的两端；`(0.5, 0.5)`描述中心。UV可以小于0或大于1，超过范围后怎样读取由采样器的寻址设置决定。

```hlsl
output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
```

这个宏在本项目安装的Core包中展开为：

```hlsl
output.uv = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
```

`_BaseMap_ST.xy`对应Tiling，`_BaseMap_ST.zw`对应Offset，运算按分量进行。例如：

```text
原UV：        (0.25, 0.5)
Tiling：      (2, 1)
Offset：      (0.1, 0)
变换后UV：    (0.25 × 2 + 0.1, 0.5 × 1 + 0) = (0.6, 0.5)
```

注意这里缩放、移动的是采样坐标，不是模型几何。使用Repeat寻址时，Tiling增大会让同一块模型表面覆盖更多次贴图，因此砖块看起来更小。Offset为正表示采样位置增加，不能直接理解为图片在画面中一定向同方向移动。

`vert`返回之后，GPU根据三角形顶点的输出，为内部片元插值UV。在默认的透视校正插值下，倾斜的表面仍能保持正确的贴图透视关系。本课不手写这一步运算。

## 4. frag怎样按UV读取颜色

源码位置：[S2_Texture.shader中的frag](../../../../Assets/ShaderLearning/Shaders/S2_Texture.shader)。执行关系是GPU把插值后的`Varyings input`交给`frag`，再由采样宏读取贴图。

```hlsl
half4 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
```

三个参数依次表示：读哪张贴图、用哪个采样器、读取哪个UV位置。采样器会参与决定UV超出范围时怎样处理、相邻纹素之间怎样过滤，以及如何使用贴图的不同细节级别；本课先沿用已有设置。

这里的纹素是图片中存储的颜色单元，片元是当前绘制产生的数据。一个片元的采样结果可能由多个纹素过滤得到，并不总是“一个片元对应图片中一个整数像素”。

这也解释了为什么少量顶点能显示复杂图片：顶点提供UV，GPU对三角形内部的UV插值，再由片元程序读取纹理细节。纹理细节不要求网格中每个纹素都有一个对应顶点。

## 5. 采样颜色怎样与Base Color相乘

源码位置：[S2_Texture.shader中frag的返回语句](../../../../Assets/ShaderLearning/Shaders/S2_Texture.shader)。采样后，程序对两个RGB向量按分量相乘：

```hlsl
return half4(textureColor.rgb * _BaseColor.rgb, 1.0);
```

例如采样值是`(0.6, 0.4, 0.2)`：

| Base Color的RGB | 输出RGB | 效果 |
| --- | --- | --- |
| `(1, 1, 1)` | `(0.6, 0.4, 0.2)` | 保留采样颜色 |
| `(1, 0.5, 0.5)` | `(0.6, 0.2, 0.1)` | 减少绿、蓝分量，产生偏红效果 |
| `(0, 0, 0)` | `(0, 0, 0)` | 输出黑色 |

这属于乘法染色，不是直接把原图替换为指定纯色，也不是后续受击闪白所用的颜色混合。数值示例说明的是Shader中的运算，最终屏幕颜色还可能经过色彩空间转换和后处理。

本课继续固定输出Alpha为1，不实现透明度、光照或阴影，也不替换正式角色材质。使用的宏和参数布局可对照[Unity官方URP纹理示例](https://docs.unity3d.com/cn/6000.0/Manual/urp/writing-shaders-urp-unlit-texture.html)，同时已核对本项目安装的Core包宏定义。

## 6. 在Unity中配置并验证

可以直接使用S1的练习场景与方块，不需要改游戏场景或渲染管线设置。

1. 等待Unity导入新增资产，检查Console中是否出现与`S2_Texture.shader`有关的错误。
2. 在Project中选中`Assets/ShaderLearning/Materials/S2_Texture.mat`，确认Shader为`DarkSouls/Learning/S2_Texture`，`Base Map`已经指定石砖图片，`Base Color`为白色。
3. 将这个材质拖到S1的练习方块上，或指定到Mesh Renderer的第一个材质位置。应看到石砖图案，而不是原来的整块纯色；编辑模式即可操作。
4. 将`Base Color`改成浅红色，观察砖缝、砖面细节是否保留且整体偏红，再改回白色。
5. 将`Base Map`下面的Tiling从`(1, 1)`改成`(2, 2)`。在同一个方块面上应出现更多次贴图，砖块看起来更小。原贴图已使用Repeat寻址，本课没有修改它的导入设置。
6. 保持Tiling `(2, 2)`，将Offset的X从0改成0.25，观察贴图位置是否变化。不要使用整数偏移观察Repeat贴图，因为完整偏移一次可能回到相同图案。
7. 操作后将`Base Color`恢复白色、Tiling恢复`(1, 1)`、Offset恢复`(0, 0)`，方便下一课从相同状态开始。

最小验证包括：Shader没有编译错误，石砖显示正常，颜色相乘有效，平铺和偏移有效。Unity中的实际编译和显示结果由用户反馈，静态引用检查不代表运行通过。

如果显示纯色，先确认用的是S2材质、`Base Map`已经指定图片且`Base Color`不是黑色；没有贴图时的默认白图乘颜色，本来就会得到纯色。如果平铺变成边缘拉伸，检查所选贴图的Wrap Mode是否为Repeat。如果出现洋红色，先保留Console中完整的Shader报错。

## 7. 两个定位数据来源的小练习

1. 临时把`frag`中的采样坐标`input.uv`改为`float2(0.5, 0.5)`。整个方块应使用中心位置的同一采样颜色，图案细节消失。随后恢复`input.uv`。这验证贴图本身提供颜色，而UV决定读哪个位置。
2. 临时把`vert`里的UV赋值改成`output.uv = input.uv;`。贴图仍能显示，但调整材质Tiling和Offset不再生效，因为代码没有使用`_BaseMap_ST`。随后恢复`TRANSFORM_TEX`写法。

显示操作见第6节，小练习可按需要进行。下一课已调整为[S3基础消融](Shader_S3_基础消融_分节学习.md)：采样噪声、比较阈值并使用clip裁剪片元；命中停顿、血液和火星粒子暂缓，先集中学习Shader。
