# Shader S5b-1：让阴影与消融同步

S5a已经由用户反馈完成Unity验证。本课继续使用模型自带的法线，只新增主方向光的接收阴影和投射阴影，不接入真实角色、战斗流程或相机深度Pass。

源码：[S5b1_ShadowDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S5b1_ShadowDissolve.shader)。练习资产：[球体材质](../../../../Assets/ShaderLearning/Materials/S5b1_ShadowDissolve.mat)、[地面与遮挡物材质](../../../../Assets/ShaderLearning/Materials/S5b1_LabSurface.mat)、[独立场景](../../../../Assets/ShaderLearning/Scenes/S5b1_ShadowDissolve.unity)、[独立后处理配置](../../../../Assets/ShaderLearning/Settings/S5b1_PostProcessing.asset)。没有新增C#运行脚本。

## 1. 先看本课两次绘制的数据关系

```text
URP绘制主光源阴影贴图（相机颜色绘制之前）
    → 按LightMode选择ShadowCaster Pass
    → GPU执行ShadowVert
        → 模型位置与法线变换到世界空间
        → ApplyShadowBias：给阴影位置做小偏移
        → TransformWorldToHClip：转换到光源的裁剪空间
        → ApplyShadowClamping：处理近裁剪边界
        → TRANSFORM_TEX：计算噪声UV
    → GPU光栅化并插值
    → GPU执行ShadowFrag
        → ApplyDissolveClip：采样噪声、计算阈值、clip
        → 保留下来的片元写入阴影深度

URP从相机绘制物体颜色
    → 按LightMode选择UniversalForwardOnly Pass
    → GPU执行vert（沿用S5a，新增输出positionWS）
    → GPU光栅化并插值
    → GPU执行frag
        → ApplyDissolveClip：使用相同裁剪规则
        → 沿用焦化、余烬和法线计算
        → TransformWorldToShadowCoord：用世界位置定位阴影贴图
        → GetMainLight(shadowCoord)：获得包含阴影衰减的主光照
        → 受光底色乘shadowAttenuation
        → 最后独立加上emission
```

`ShadowVert`和`ShadowFrag`、`vert`和`frag`是两组GPU入口，各自由所在Pass的`#pragma`指定。它们不互相调用，顶点入口与片元入口之间由GPU完成光栅化和插值。`ApplyDissolveClip`是两个片元入口内部调用的普通HLSL函数。

URP按渲染任务和`LightMode`选择Pass，不按照源码从上到下调用所有Pass。源码中颜色Pass写在前面，是为了便于对照S5a；阴影贴图仍要先准备好，颜色Pass才能读取。项目PC管线使用四级级联阴影，同一个投影物可能为不同级联绘制多次，不必理解成每个模型每帧恰好只绘制两次。

## 2. 两个Pass先共用材质数据与裁剪函数

源码位置：`SubShader`中的`HLSLINCLUDE`和`ApplyDissolveClip`。

```hlsl
float ApplyDissolveClip(float2 noiseUV)
{
    float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV).r;
    float threshold = lerp(-0.01, 1.01, _DissolveAmount);
    float dissolveDistance = noise - threshold;
    clip(dissolveDistance);
    return dissolveDistance;
}
```

调用方传入已经完成平铺和偏移的噪声UV。函数继续使用S5a的公式：噪声低于阈值时，`clip`丢弃当前片元；否则函数返回差值。颜色Pass继续用差值计算焦化和余烬，阴影Pass不使用返回值，只需要完成裁剪。

将纹理、采样器、`UnityPerMaterial`常量缓冲区和函数放入`HLSLINCLUDE`，可以让两个Pass编译时都得到这些声明。它不是一次先于所有Pass执行的初始化，也不是把两个Pass合成一个函数。常量缓冲区只有一份布局声明，两个Pass读取相同材质参数。

如果颜色Pass调用`clip`，阴影Pass却直接投射整个网格，模型会出现缺口，地面却仍保留完整球形投影。共用函数可以避免两个地方的阈值公式逐渐不一致。噪声仍不随时间变化，闪动只影响余烬颜色。

## 3. ShadowVert：从光源方向观察网格

源码位置：`ShadowCaster` Pass的`ShadowAttributes`、`ShadowVaryings`和`ShadowVert`。

`ShadowVert`从网格接收模型空间的顶点位置、法线和第一组UV。它先调用与S5a相同的空间变换函数，然后处理阴影位置：

```hlsl
float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
float3 biasedPositionWS = ApplyShadowBias(positionWS, normalWS, _LightDirection);
output.positionHCS = TransformWorldToHClip(biasedPositionWS);
output.positionHCS = ApplyShadowClamping(output.positionHCS);
output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
```

`_LightDirection`由URP在绘制阴影前设置，表示从表面指向当前投影光源的世界空间方向。本课只有主方向光，不加入点光源、聚光灯的投影变体。

`ApplyShadowBias`沿光源方向和法线对位置做很小的偏移，减少深度精度误差导致的阴影条纹。偏移过大会让阴影离开物体，或者让细小缺口的投影变化，因此不应把偏移理解为越大越好。它不移动相机颜色Pass中的模型。

`TransformWorldToHClip`仍表示世界空间到当前裁剪空间的变换。关键在于：URP绘制阴影时绑定的是光源的观察与投影矩阵，绘制颜色时绑定的是相机矩阵。因此同一个函数可以服务于两次不同的观察。

`ApplyShadowClamping`沿用本项目URP 17.4的原生`ShadowCasterPass.hlsl`处理方式，修正方向光阴影的近裁剪边界。先认识它在流程中的位置，本课不展开图形API的深度方向差异。

噪声UV必须继续使用`_NoiseMap`的平铺和偏移，而不是换成主贴图UV或世界坐标。`noiseUV`经过光栅化插值后传给`ShadowFrag`。

## 4. ShadowFrag：裁剪后写入阴影深度

源码位置：`ShadowFrag`和`ShadowCaster` Pass的渲染状态。

```hlsl
half4 ShadowFrag(ShadowVaryings input) : SV_Target
{
    ApplyDissolveClip(input.noiseUV);
    return 0;
}
```

`ShadowFrag`调用第2节的函数。被丢弃的片元不写阴影深度；留下的片元参与深度测试，阴影贴图记录光源观察方向上最近的遮挡表面。

| 状态 | 本课作用 |
| --- | --- |
| `ZWrite On` | 保留下来的片元可以写入深度 |
| `ZTest LEqual` | 按深度测试保留较近表面；图形API的深度方向由Unity处理 |
| `ColorMask 0` | 关闭颜色写入，只需要阴影深度 |
| `Cull Back` | 剔除背面，沿用普通封闭网格的单面绘制方式 |

这里的`return 0`不会把地面涂成黑色。这个Pass没有输出地面的最终颜色，它只准备阴影深度；后面的颜色Pass再根据深度比较结果决定底色有多暗。

## 5. vert与frag：从相机绘制时读取阴影

源码位置：`Varyings.positionWS`、`vert`末尾和`frag`的主光照部分。

`vert`新增一项输出：

```hlsl
output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
```

它与法线一样经过插值，成为当前片元所在的世界空间位置。`frag`沿用焦化与余烬计算，然后新增：

```hlsl
float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
Light mainLight = GetMainLight(shadowCoord);
```

`TransformWorldToShadowCoord`将当前片元的世界位置映射到阴影空间。项目开启级联阴影时，URP函数会根据这个位置选择级联，所以本课在片元阶段计算，不在顶点阶段选好级联后跨整个三角形插值。

S5a的无参数`GetMainLight()`将`shadowAttenuation`设为1，不读取当前位置的阴影。传入`shadowCoord`的重载会继续调用`MainLightRealtimeShadow`，比较当前位置的深度与阴影贴图记录的深度，得到阴影衰减。

这里得到的是比较结果，不是直接把阴影深度当颜色使用。未被遮挡时衰减接近1；完全遮挡且灯光Shadow Strength为1时接近0；软阴影边缘可能得到中间值。

```hlsl
half3 litBase = charredBase * mainLight.color
    * (NdotL * mainLight.distanceAttenuation * mainLight.shadowAttenuation);
return half4(litBase + emission, 1.0);
```

`NdotL`回答“表面朝向光源的程度”，`shadowAttenuation`回答“光源和表面之间是否有东西挡住”。朝向光源的表面仍然可能被方块遮挡；背光表面即使没有遮挡，直接光也仍然为0。余烬继续独立相加，所以被方块阴影覆盖后仍能发亮。本课没有环境光，完全阴影中的底色可以很黑。

颜色Pass的`_MAIN_LIGHT_SHADOWS`、`_MAIN_LIGHT_SHADOWS_CASCADE`和软阴影编译选项，让URP选择对应的Shader变体。它们不负责开灯或生成阴影贴图。当前Renderer没有屏幕空间阴影功能，本课不添加该变体；固定练习范围内也暂不增加阴影距离淡出。

## 6. 在Unity里按顺序观察

### 6.1 打开独立场景

保存当前场景，打开`Assets/ShaderLearning/Scenes/S5b1_ShadowDissolve.unity`。使用Game视图和16:9比例，不需要进入Play模式。先检查Console是否有Shader导入或编译错误。

| 对象或资产 | 初始状态 |
| --- | --- |
| `S5b1 Sphere - Dissolve` | 位置(0,1.5,0)，缩放(2.8,2.8,2.8)，接收与投射阴影开启 |
| `S5b1_ShadowDissolve`材质 | 消融进度0.5，闪动强度0，余烬亮度3 |
| `S5b1 Ground` | 薄方块，上表面高度0，接收阴影，不投射阴影 |
| `S5b1 Blocker - Enable For Receiving Test` | 默认停用，位置(1,3.8,-1.5)，启用后可以挡住主光照 |
| `S5b1_LabSurface`材质 | 地面与方块共用，使用本课Shader，灰色、无贴图、进度0、余烬亮度0 |
| `S5b1 Main Light` | 白色方向光，Intensity为1，Hard Shadows，Shadow Strength为1，旋转(50,-30,0) |
| `S5b1 Post Processing` | 独立Profile，Neutral、曝光0、Bloom Intensity为0 |

地面与方块复用本课Shader，是为了只使用已经学过的直接光模型，避免额外引入标准Lit材质的环境光或高光。实验只改变球体的`S5b1_ShadowDissolve`材质，不改共用的`S5b1_LabSurface`。本课没有更改你已验证的S5a资产。

### 6.2 四个小实验

| 顺序 | 操作 | 期望观察 |
| --- | --- | --- |
| 1：投射阴影 | 保持遮挡方块停用，球体进度设为0，再缓慢增加到0.5、1 | 完整球体有地面投影；消融时投影随剩余表面变化；进度1时球体与它的主光源投影都消失 |
| 2：接收阴影 | 球体进度设为0，启用遮挡方块，在当前位置附近沿X轴左右移动 | 方块阴影扫过球体朝向光源的表面，底色随遮挡变暗 |
| 3：余烬独立 | 保持方块启用，球体进度恢复0.5，调整方块X位置，让阴影覆盖部分余烬边缘 | 阴影中的底色变暗，尚未被裁掉的余烬仍亮；需要对照时切换方块的Cast Shadows为Off和On |
| 4：同一套UV | 停用方块，进度保持0.5，改变球体材质Noise Map的Tiling或Offset | 球体缺口改变，地面投影也随同一套噪声裁剪变化，不再停留在旧形状 |

阴影里某个位置仍然有遮挡，不一定表示裁剪失败：光线穿过球体正面的洞后，仍可能撞到球体背面的剩余表面。模型表面与投影也不是从同一方向观察，不能要求地面每个洞与相机中看见的洞一一对应。阴影分辨率、偏移及纹理Mip采样差异也会影响细小轮廓；本课同步的是裁剪规则，不承诺逐像素重合。

完成后恢复：球体进度0.5、Noise Map Tiling为(1,1)、Offset为(0,0)；遮挡方块停用并恢复位置(1,3.8,-1.5)与Cast Shadows为On；灯光恢复Hard Shadows。材质修改直接保存到资产，退出Play模式不会自动恢复。

### 6.3 用Frame Debugger确认两次绘制

在Unity菜单`Window > Analysis > Frame Debugger`中启用帧调试，找到主光源阴影贴图的绘制事件，确认球体使用`ShadowCaster`；再找到相机的不透明物体绘制事件，确认球体使用`ShadowDissolveForward`。具体事件分组名称随Unity版本和渲染路径变化，按目标纹理和Pass名称辨认即可。

保持方块停用，将球体进度设为1，观察阴影贴图里不再保留球体深度。绘制事件仍存在也不代表失败：即使片元全部被`clip`丢弃，URP仍可能提交这次网格绘制。完成后恢复进度0.5并关闭帧调试。

## 7. 本批验证边界与后续

[CheckShadows.ps1](../../../../.workbuddy/validation/shader-s5b1/CheckShadows.ps1)用于检查共享裁剪调用、阈值边界、S5a燃烧公式保留、阴影接入、材质引用和场景内部引用。此检查不启动Unity，也不编译Shader，不能替代上面的实际观察。

本批交付时已完成静态检查，未由代理运行Unity。用户后续反馈“大概测试完了”并批准进入下一批，记录为初步测试反馈，不补写四个实验、Frame Debugger或学习理解全部确认的结论。

`ShadowCaster`写的是光源观察方向的阴影深度，不等于供相机后处理使用的深度纹理。相机所需Pass的核对与实现见[S5b-2](Shader_S5b2_相机深度与法线_分节学习.md)，按当前需求增加DepthNormalsOnly并继续共用裁剪。项目当前PC Renderer中有屏幕空间环境光遮蔽功能，本课未接入其着色计算，也没有宣称相机深度链路已经完整验证。

接口依据：[Unity在自定义URP Shader中使用阴影](https://docs.unity3d.com/cn/6000.0/Manual/urp/use-built-in-shader-methods-shadows.html)。实现以项目本地URP 17.4的`RealtimeLights.hlsl`、`Shadows.hlsl`和`Shaders/ShadowCasterPass.hlsl`为准，未修改包源码。
