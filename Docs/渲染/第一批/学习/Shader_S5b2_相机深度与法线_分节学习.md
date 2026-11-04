# Shader S5b-2：让相机深度和法线遵循消融

本课沿用S5b1的颜色、阴影和燃烧公式，只补当前PC管线实际需要的相机深度与法线Pass。用户反馈“大概测试完了”并批准进入本批；不据此补写S5b1全部实验、截图或学习理解已确认的结论。

源码：[S5b2_DepthNormalsDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S5b2_DepthNormalsDissolve.shader)。练习资产：[右球材质](../../../../Assets/ShaderLearning/Materials/S5b2_DepthNormalsDissolve.mat)、[左球对照材质](../../../../Assets/ShaderLearning/Materials/S5b2_Reference.mat)、[地面材质](../../../../Assets/ShaderLearning/Materials/S5b2_LabSurface.mat)、[独立场景](../../../../Assets/ShaderLearning/Scenes/S5b2_DepthNormalsDissolve.unity)、[独立Profile](../../../../Assets/ShaderLearning/Settings/S5b2_PostProcessing.asset)。没有新增C#运行脚本或自定义Renderer Feature。

## 1. 先看新增入口怎样执行

```text
URP中现有的ScreenSpaceAmbientOcclusionPass.Setup
    → 当前Source是DepthNormals，请求深度和法线
    → URP安排相机的深度与法线预处理
    → 按LightMode选择新Shader中的DepthNormalsOnly Pass
        → GPU执行DepthNormalsVert
            → TransformObjectToHClip：生成相机裁剪空间位置
            → TRANSFORM_TEX：计算噪声UV
            → TransformObjectToWorldNormal：变换网格法线
        → GPU光栅化，并插值UV与世界法线
        → GPU执行DepthNormalsFrag
            → ApplyDissolveClip：继续使用S5b1的消融规则
            → normalize：恢复单位法线
            → 将世界法线写入法线目标，保留的片元同时写入深度
    → URP的SSAO读取这些数据，计算屏幕空间环境光遮蔽
    → 后续颜色绘制继续执行原有vert和frag
```

`DepthNormalsVert`与`DepthNormalsFrag`由新Pass的`#pragma`指定，它们不是C#直接调用的方法，彼此也不进行普通函数调用。顶点输出通过GPU光栅化和插值成为片元输入；`ApplyDissolveClip`才是片元入口内部调用的普通HLSL函数。

S5b1的阴影阶段仍然存在，但它写入的是从光源方向观察的阴影贴图。本批新增的是从相机方向观察的预处理。这些阶段各自绘制筛选出的物体，不是每个物体按源码顺序连续执行全部Pass。

## 2. 为什么当前只新增DepthNormalsOnly

核对文件：`Assets/Settings/Rendering/PC_Renderer.asset`、`PC_RPAsset.asset`，以及本地URP 17.4的`ScreenSpaceAmbientOcclusion.cs`、`ScreenSpaceAmbientOcclusionPass.cs`与`UniversalRendererRenderGraph.cs`。

| 当前配置 | 对本课的影响 |
| --- | --- |
| PC Renderer为Forward+ | 本课按当前前向管线的数据格式实现 |
| SSAO开启，Source为1 | 本地枚举中1表示DepthNormals，需要深度和法线 |
| SSAO的AfterOpaque为0 | 需要在不透明颜色绘制前准备输入 |
| Depth Priming关闭、Copy Depth Mode为默认值 | 没有另外配置强制的纯深度预处理 |
| PC管线请求Depth Texture | 需要区分相机深度纹理与颜色绘制时的深度附件 |

SSAO是Screen Space Ambient Occlusion，即屏幕空间环境光遮蔽。它使用屏幕中的深度和法线，估计表面周围是否有遮挡，不等于上一课从主光源方向计算的投影阴影。

本地`ScreenSpaceAmbientOcclusionPass.Setup`会为当前Source调用：

```csharp
ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
```

URP因此安排深度与法线预处理。`DepthNormalOnlyPass`同时绑定法线目标和深度目标，在当前完整预处理中会接受`DepthNormals`或`DepthNormalsOnly`标签。本课使用`DepthNormalsOnly`，与现有的`UniversalForwardOnly`颜色Pass配套；只增加一个Pass即可提供当前所需的两种数据。

| Shader Pass | 当前职责 |
| --- | --- |
| `ShadowCaster` | 从光源方向生成阴影深度，沿用S5b1 |
| `DepthNormalsOnly` | 从相机方向写入深度和世界法线，本批新增 |
| `UniversalForwardOnly` | 从相机方向计算最终表面颜色，沿用S5b1 |
| `DepthOnly` | 供纯深度预处理选择，当前这条流程没有单独使用，因此不添加 |

`DepthNormalsOnly`中的Only不表示“只写法线，不写深度”。这个Pass同样写深度。也不要因为开启了Depth Texture就断定必须执行`DepthOnly`：URP在不同配置下可能使用预处理，也可能复制已有的相机深度。本课结论只针对上表配置，今后切换SSAO来源、强制纯深度预处理或改变渲染路径时，再核对实际需求。

## 3. DepthNormalsVert：按相机方向传递位置、UV与法线

源码位置：`DepthNormalsAttributes`、`DepthNormalsVaryings`与`DepthNormalsVert`。

```hlsl
output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
output.normalWS = TransformObjectToWorldNormal(input.normalOS);
```

网格传入顶点位置、法线和第一组UV。这里的位置变换与颜色Pass一致，使用当前相机矩阵；不能复制`ShadowVert`中的阴影偏移，否则预处理中的表面位置会与颜色绘制不一致。

噪声UV继续使用同一材质的`_NoiseMap_ST`平铺和偏移。法线继续使用URP的专用变换函数，能处理模型的非均匀缩放。

这些结果经过光栅化和插值，再传到`DepthNormalsFrag`。本批没有新增顶点变形；以后如果颜色Pass移动了顶点，相关深度与法线Pass也需要采用相同的变形规则。

## 4. DepthNormalsFrag：先裁剪，再写入世界法线

源码位置：`DepthNormalsFrag`。

```hlsl
ApplyDissolveClip(input.noiseUV);
return half4(normalize(input.normalWS), 0.0);
```

第一行继续调用S5b1的裁剪函数，不再复制阈值公式。片元被`clip`丢弃后，这个位置既不写入该表面的深度，也不写入该表面的法线；后面如果还有地面等表面，可以由它们提供数据。

第二行将插值后的法线重新归一化，写入法线目标。当前本地URP的`DepthNormalsPass.hlsl`在普通前向路径中输出带正负号的世界法线，`DeclareNormalsTexture.hlsl`也按这个格式读取。因此这里不能使用普通可视化示例中的`normalWS * 0.5 + 0.5`：那会改变SSAO实际读取的方向。法线纹理支持有符号数据，预览时部分通道很暗不一定是错误。

返回值中的0是法线输出的第四个分量，不表示材质透明。这个Pass不负责输出材质颜色、灯光或余烬，也没有把法线当作最终画面显示。

本课限定当前Forward+配置，不新增延迟管线准确法线所用的八面体压缩变体，也不输出当前功能未请求的Rendering Layers纹理。以后切换相关设置时应一起核对编码与读取方式。

## 5. 深度从哪里写入

源码位置：`DepthNormalsOnly` Pass的状态、`DepthNormalsVaryings.positionHCS`及`DepthNormalsFrag`返回值。

```shaderlab
ZWrite On
ZTest LEqual
Cull Back
```

URP已经为本次绘制绑定法线目标和深度目标。`positionHCS : SV_POSITION`用于光栅化；片元没有被裁掉且通过深度测试时，GPU会按当前位置写入深度。片元函数返回的世界法线写入另一个目标，深度不是由这个返回值提供，也不需要另写`SV_Depth`。

S5b1的阴影Pass使用`ColorMask 0`，因为它只需要深度。本课的深度与法线Pass不能照搬该状态，否则会把法线目标的写入也关闭。这里保留正常的颜色目标写入，让返回的向量成为法线数据。

这些目标是后续计算的输入，不会自动替换Game视图中的材质颜色。最终颜色仍由原有的`frag`输出。

## 6. 在Unity里观察数据与消融是否一致

### 6.1 打开独立双球场景

保存当前场景，打开`Assets/ShaderLearning/Scenes/S5b2_DepthNormalsDissolve.unity`，使用Game视图、16:9比例。无需进入Play模式，先检查Console的Shader编译错误。

| 对象 | 配置与作用 |
| --- | --- |
| `S5b2 Left - S5b1 Reference` | 左球，使用本课独立对照材质，仍引用S5b1 Shader，没有相机深度与法线Pass |
| `S5b2 Right - Depth Normals` | 右球，使用S5b2 Shader，增加DepthNormalsOnly |
| `S5b2 Ground` | 使用S5b2地面材质，参与相机深度与法线预处理，作为球体缺口后方的可见表面 |
| `S5b2 Main Light` | 沿用白色主方向光与硬阴影 |
| `S5b2 Post Processing` | 独立Profile，Neutral、曝光0、Bloom Intensity为0 |

左右球的消融进度均为0.5，闪动关闭；贴图、噪声和颜色参数一致。两个球都保留主光照与投影阴影。左球的对照材质是本批独立资产，实验不修改旧S5b1材质。地面材质也独立，不修改正式管线或Renderer配置。

**先不要用“右球颜色是否明显变暗”判断本课成功。** 新Shader沿用的颜色Pass没有采样SSAO结果；当前AfterOpaque为0时，SSAO也不是最后覆盖整张画面的调色。本课先让模型正确提供深度和法线，暂不增加材质消费SSAO的着色公式。

### 6.2 在Frame Debugger中找到新增绘制

1. 打开`Window > Analysis > Frame Debugger`并启用帧调试，目标选择当前Game视图。
2. 在相机不透明颜色绘制之前，找到深度与法线预处理，分组可能显示为`Depth Normal Prepass`等名称。按实际Pass和目标纹理辨认，不依赖固定事件序号。
3. 找到右球的绘制事件，确认Shader是`S5b2_DepthNormalsDissolve`，Pass是`DepthNormalsOnly`。同一阶段还应有地面的绘制；左球没有对应的深度与法线绘制。
4. 在该预处理结束处查看法线目标，通常名为`_CameraNormalsTexture`。右球保留部分提供弯曲表面的法线，缺口位置显示后方地面或背景的数据；左球的位置没有它自己的法线，而是后方表面的数据。
5. 在这个阶段查看绑定的深度目标，确认右球保留部分提供较近的深度，缺口由后方地面或背景提供深度。若当前UI将深度显示在单独的目标选项中，切换到该目标再比较。深度的灰度方向与显示范围取决于图形API和预览方式，不把“必须更白”作为判断条件。

观察预处理的结果时，要停在预处理结束的位置，不要选中后续颜色绘制再将其相机深度附件误认为同一份中间结果。URP可能在后续阶段继续写入或复制深度。法线目标不会因为某个没有对应Pass的物体后来画了颜色，就自动补上该物体的法线。

### 6.3 三个小实验

调整材质前先关闭帧调试，修改后重新启用并找到同一阶段，避免一直观察旧帧。

| 实验 | 操作 | 期望结果 |
| --- | --- | --- |
| 完整、部分与完全消失 | 只将右球材质Dissolve Amount依次设为0、0.5、1 | 右球在颜色、投影阴影和相机预处理中的保留范围随同一进度改变；进度1时深度与法线中没有右球残留 |
| 噪声坐标一致 | 右球进度0.5，修改其Noise Map的Tiling或Offset | 颜色缺口与相机深度、法线中的缺口一起改变，不停留在旧坐标 |
| 数据由哪个Pass提供 | 进度恢复0.5，暂将右球Renderer的材质换成本课S5b2_Reference，再观察预处理 | 右球仍可画颜色和阴影，但不再提供该预处理中的球体深度与法线；换回S5b2材质后恢复 |

进度1时绘制事件仍可能存在，因为URP可以提交网格后再由片元裁剪掉所有片元。验证目标是数据没有残留，不是要求绘制事件从列表消失。

比较的是“当前相机可见的保留表面”，不能要求所有缺口都显示背景：光线穿过正面缺口后，可能仍遇到模型背面未消融的表面。纹理Mip采样、不同视角和阴影偏移也会影响细小轮廓；阴影与相机输出共享规则，不代表它们逐像素重合。

实验结束后恢复右球材质为`S5b2_DepthNormalsDissolve`，进度0.5，Noise Map Tiling为(1,1)、Offset为(0,0)，关闭Frame Debugger。修改材质会直接保存到资产，退出Play模式不会自动还原。

## 7. 验证记录与本批边界

静态检查脚本：[CheckDepthNormals.cjs](../../../../.workbuddy/validation/shader-s5b2/CheckDepthNormals.cjs)。在项目根目录运行：

```powershell
node .workbuddy/validation/shader-s5b2/CheckDepthNormals.cjs
```

检查当前管线需求、Pass标签、共享裁剪与UV、法线格式、S5b1原有代码保留、材质及场景引用和文档链接。该脚本不启动Unity，不编译Shader，也不模拟完整GPU渲染。

本批静态检查通过；代理没有运行Unity或编译Shader。用户后续反馈“大概看懂了”“大概没问题”，分别记录为初步理解与初步测试反馈，不补写逐项Frame Debugger结果。用户另行批准开始[S5c第一批角色材质适配](Shader_S5c_角色身体材质_分节学习.md)；火星和战斗流程继续留到后面。

实现依据为项目本地URP 17.4的`ScreenSpaceAmbientOcclusionPass.cs`、`UniversalRendererRenderGraph.cs`、`DepthNormalOnlyPass.cs`、`DepthNormalsPass.hlsl`与`DeclareNormalsTexture.hlsl`，未修改包源码。参考：[Unity的SSAO来源配置](https://docs.unity3d.com/cn/6000.0/Manual/urp/ssao-renderer-feature-reference.html)、[Unity的Pass标签说明](https://docs.unity3d.com/cn/6000.0/Manual/urp/urp-shaders/urp-shaderlab-pass-tags.html)。法线预览用的颜色映射与URP实际存储格式应按用途区分，本课以本地管线的读写代码为准。
