# Shader S1：让物体显示你指定的颜色

本课从零开始，只做一个可以在材质Inspector里调整颜色的不透明Shader。项目使用Unity 6000.4.10f1、URP 17.4.0。

本课新增两个资产：

- [S1_SolidColor.shader](../../../../Assets/ShaderLearning/Shaders/S1_SolidColor.shader)：定义模型如何绘制。
- [S1_SolidColor.mat](../../../../Assets/ShaderLearning/Materials/S1_SolidColor.mat)：引用这个Shader，并保存一份蓝色的颜色配置。

当前状态（2026-10-18）：用户反馈S1已测试完成、没有问题，记录为本课Unity操作正常。本次没有由代理重新运行Unity，也不扩大为其他Shader效果已经验证；本课概念不再追加逐项问答验收。

## 1. 先看本课的执行关系

本课没有新增C#脚本。`vert`和`frag`是GPU程序入口，不是MonoBehaviour生命周期方法，也不是C#事件回调。

```text
Mesh Renderer使用S1_SolidColor材质
    ├─ 材质引用DarkSouls/Learning/S1_SolidColor这个Shader
    └─ 材质保存_BaseColor颜色值

URP安排绘制，GPU执行：
    网格顶点 → vert(input)
                  └─ TransformObjectToHClip(input.positionOS.xyz)
                       → 返回裁剪空间位置
    GPU裁剪、投影、光栅化三角形，生成片元
             → frag()
                  └─ 读取材质的_BaseColor.rgb
                       → 返回这个片元的颜色
```

只有`vert`内部调用`TransformObjectToHClip`是源码里直接写出的函数调用。`vert`不会自己调用`frag`；GPU根据两个`#pragma`入口声明，分别执行这两个阶段。

模型由顶点和三角形构成。顶点阶段负责处理顶点；光栅化决定三角形覆盖屏幕的哪些位置，并生成用于这些位置的片元。片元可能经过深度等检查后被丢弃，因此先把片元理解为“准备参与形成屏幕像素的一份数据”，不要把它和最终像素完全等同。

本课只需先记住：`vert`处理位置，`frag`计算颜色。

## 2. Unity如何找到Shader和颜色参数

源码位置：[Shader声明与Properties](../../../../Assets/ShaderLearning/Shaders/S1_SolidColor.shader)。按文件从上往下读。

```shaderlab
Shader "DarkSouls/Learning/S1_SolidColor"
```

这个字符串是材质选择Shader时使用的名字和菜单路径。它不要求与磁盘文件名相同。

```shaderlab
Properties
{
    _BaseColor("Base Color", Color) = (0.2, 0.6, 1, 1)
}
```

这里的四部分分别表示：

| 写法 | 含义 |
| --- | --- |
| `_BaseColor` | 参数在代码里的名字 |
| `"Base Color"` | 材质Inspector中显示的标签 |
| `Color` | 参数类型，让Inspector提供颜色选择器 |
| `(0.2, 0.6, 1, 1)` | 默认RGBA颜色，依次是红、绿、蓝和Alpha |

`Properties`属于ShaderLab，是Unity识别的外层配置，不是HLSL函数。材质保存实际参数值；修改Shader里的默认值，不会自动覆盖已有材质保存的颜色。

`SubShader`包含供某条渲染管线使用的绘制实现。这里的`RenderPipeline = UniversalPipeline`标明它用于URP，`RenderType = Opaque`标明不透明类型。`Pass`包含本课的一组顶点、片元程序，`LightMode = SRPDefaultUnlit`让URP按对应的无光照Pass处理它。

`HLSLPROGRAM`到`ENDHLSL`之间是HLSL程序及其编译指令。外层ShaderLab负责描述配置，里面的HLSL负责计算位置和颜色。本课的`Fallback Off`表示没有备用Shader。

## 3. vert如何把模型顶点交给GPU后续阶段

源码位置：[Attributes、Varyings与vert](../../../../Assets/ShaderLearning/Shaders/S1_SolidColor.shader)。

```hlsl
#pragma vertex vert
#pragma fragment frag
```

它们告诉编译器：顶点入口叫`vert`，片元入口叫`frag`。名字由我们选择，指令中的名字必须与函数名一致。

`Core.hlsl`是URP提供的基础代码，其中引入了本课使用的坐标转换函数和宏，不需要自己重写这些功能。

```hlsl
struct Attributes
{
    float4 positionOS : POSITION;
};

struct Varyings
{
    float4 positionHCS : SV_POSITION;
};
```

`Attributes`是我们给顶点输入结构起的名字，`Varyings`是顶点输出结构的名字。冒号后面的内容是语义，用来说明这份数据的用途，不能当作普通变量名随意修改。

- `POSITION`：从网格读取顶点位置。
- `SV_POSITION`：在这里表示顶点程序输出的位置，供GPU后续裁剪和光栅化使用。
- `OS`：Object Space，物体自身的坐标系。例如方块的顶点位置以方块自身为参照。
- `HCS`：Homogeneous Clip Space，齐次裁剪空间。GPU还要继续处理它，不能把它直接当作屏幕像素坐标。
- `float4`：由四个浮点分量组成的数据。位置计算涉及的第四个分量本课先保留，不要求现在掌握齐次坐标数学。

```hlsl
Varyings vert(Attributes input)
{
    Varyings output;
    output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
    return output;
}
```

执行顺序是：读取输入顶点的`positionOS`，取出它的`xyz`三个分量，调用`TransformObjectToHClip`转换位置，再将结果放进`output.positionHCS`返回。

`TransformObjectToHClip`综合物体变换、相机视图和投影，把物体自身的顶点位置转换为裁剪空间位置。因此移动物体或相机后，GPU仍能把物体画在对应位置。本课先理解转换目的，不展开矩阵推导。

## 4. frag如何读取材质颜色

源码位置：[UnityPerMaterial与frag](../../../../Assets/ShaderLearning/Shaders/S1_SolidColor.shader)。

```hlsl
CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
CBUFFER_END
```

`Properties`让Unity显示并保存颜色，HLSL中的声明让GPU程序能读取它。两处都叫`_BaseColor`，Unity才能把对应参数传入程序。

`CBUFFER_START`和`CBUFFER_END`是宏，将参数组织为常量缓冲区。`UnityPerMaterial`是这里按URP约定使用的名称，有助于满足SRP Batcher对材质参数布局的要求。本课只需理解“这里接收当前材质的参数”，暂时不展开批处理机制。

`half4`表示四个以`half`精度声明的分量，适合本课的颜色数据；具体精度取决于目标平台。位置使用`float4`，先不要把这两种类型机械地互换。

```hlsl
half4 frag() : SV_Target
{
    return half4(_BaseColor.rgb, 1.0);
}
```

`frag`返回四分量颜色，`SV_Target`表示把结果输出到颜色渲染目标。

`_BaseColor.rgb`读取材质颜色的红、绿、蓝三个分量，最后的`1.0`固定输出Alpha为1。本课不会根据材质的Alpha变透明，也没有开启透明混合；仅降低颜色选择器里的Alpha不会让方块消失。

所有片元都返回同一个材质颜色，且没有计算灯光，所以物体各个面没有由这个Shader计算的明暗区别。这就是本课所说的Unlit（无光照）。没有投射阴影的Pass，也没有读取阴影；不能直接拿它替换正式角色材质。画面若经过曝光、色调映射或其他后处理，最终显示颜色仍可能被这些后续处理改变。

外层结构、材质参数声明和颜色返回方式可对照[Unity官方URP颜色入门示例](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/writing-shaders-urp-unlit-color.html)。坐标转换函数签名也已与本项目安装的URP/Core包源码核对。

## 5. 在Unity中配置并验证

先保存你正在编辑的场景，避免切换场景时丢失改动。用一个单独的临时练习场景完成本课即可。

1. 等待Unity导入新增资产，在Console中检查是否有与`S1_SolidColor.shader`相关的错误。如果有，先保留完整报错，不继续修改正式角色材质。
2. 新建一个普通的Basic场景，保留或添加Camera和Directional Light。不需要改渲染管线设置。
3. 在Hierarchy中创建`3D Object → Cube`，命名为`ShaderPracticeCube`，将Position设为`(0, 0, 0)`，Scale保持`(1, 1, 1)`。
4. 将Camera设为Position `(0, 0, -5)`、Rotation `(0, 0, 0)`。如果Game视图没有方块，确认相机启用、方块启用，且相机能看到Default层。
5. 在Project窗口找到`Assets/ShaderLearning/Materials/S1_SolidColor.mat`，把它拖到方块上。也可在方块的Mesh Renderer组件里，将Materials的第一个位置指定为这个材质。
6. 选中这个材质，确认Shader显示为`DarkSouls/Learning/S1_SolidColor`。将`Base Color`改为红色、绿色或蓝色，观察方块是否跟着改变。编辑模式即可观察，不需要进入Play模式。
7. 临时关闭Directional Light，颜色应仍然显示；重新打开灯光。本Shader没有计算灯光，先观察颜色是否仍存在，不要求经过后处理后的屏幕颜色与输入数值完全一致。

本课最小验证：材质引用正确、Console没有此Shader的编译错误、改颜色能改变方块显示。请按实际观察记录结果；源码核对不代表Unity编译或显示已经通过。

如果物体呈现洋红色，先看Console中的Shader报错和材质选择，不把洋红色当成预设蓝色。若物体看不见，先确认相机和材质指定正确。

## 6. 两个小练习

1. 复制`S1_SolidColor.mat`，给副本选另一种颜色，再复制方块并放到旁边。分别指定两个材质，观察“两个材质使用同一个Shader，但保存不同颜色”。两个方块若使用同一个材质，修改该材质就会影响它们两个。
2. 临时把`frag`的返回语句改为`return half4(1, 0, 0, 1);`并保存，等待导入。此时再调整材质颜色，方块仍应是红色，因为片元程序没有读取`_BaseColor`。观察后恢复原来的返回语句。

学完本课后，尝试用自己的话回答：`Properties`、材质和`frag`各自负责什么？为什么调整材质颜色不需要重新写`vert`？

S2贴图与UV的源码和练习材质已添加，继续阅读[S2分节学习](Shader_S2_贴图与UV_分节学习.md)。S2的Unity编译与显示验证等待用户执行。
