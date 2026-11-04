# Shader S5a：让消融表面接受主光照

本课在S4b之后加入基础漫反射，让贴图表面的明暗随灯光方向变化，余烬仍独立发亮。先学习模型自带的顶点法线，之后再学习阴影和真实角色材质适配。

新增[S5a_MainLightDissolve.shader](../../../../Assets/ShaderLearning/Shaders/S5a_MainLightDissolve.shader)、[练习材质](../../../../Assets/ShaderLearning/Materials/S5a_MainLightDissolve.mat)、[对照场景](../../../../Assets/ShaderLearning/Scenes/S5a_MainLightDissolve.unity)和[后处理配置](../../../../Assets/ShaderLearning/Settings/S5a_PostProcessing.asset)。没有新增C#运行脚本。

## 1. 从本批新增的数据传递关系开始

```text
网格提供positionOS、normalOS与uv
    → GPU执行vert
        → TransformObjectToHClip：沿用位置变换
        → TRANSFORM_TEX：沿用两张贴图的UV变换
        → TransformObjectToWorldNormal：新增法线的空间变换
    → GPU光栅化，并插值normalWS和UV
    → GPU执行frag
        → 沿用S4b的噪声、clip、焦化和emission
        → normalize(input.normalWS)：恢复单位长度
        → GetMainLight()：读取URP提供的主光照数据
        → dot和saturate：根据表面朝向计算直接光贡献
        → 焦化底色 × 主光照颜色 × 直接光贡献
        → 受光底色 + emission
    → 沿用HDR颜色缓冲区与Tonemapping
```

`vert`和`frag`是通过`#pragma`指定的GPU入口，彼此并非普通函数调用。顶点结果经过光栅化和插值，再成为片元输入。`TransformObjectToWorldNormal`、`GetMainLight`则是在入口内部调用的URP函数。

本批关键新增代码在Shader的`Attributes`、`Varyings`、`vert`和`frag`末尾。先沿这一条数据流读，S4b已经学过的燃烧计算只需确认它们继续保留。

## 2. vert：从网格读取法线，再变换到世界空间

源码位置：`Attributes.normalOS`、`Varyings.normalWS`与`vert`。

```hlsl
float3 normalOS : NORMAL;
float3 normalWS : TEXCOORD2;

output.normalWS = TransformObjectToWorldNormal(input.normalOS);
```

法线表示表面朝向。球体不同位置的法线指向不同方向，因此同一盏灯照过来时，各处收到的直接光不同，便产生了体积感。

`NORMAL`让顶点输入从网格读取法线；`normalOS`中的OS表示Object Space，即模型空间。主光照的方向以世界空间表达，必须先把法线变换到相同空间，才能比较两者的夹角。

`TransformObjectToWorldNormal`会使用适合法线的变换方式。模型非均匀缩放时，不能简单把法线当位置变换，也不能认为只乘模型旋转就总是正确。先复用URP函数，之后有需要再展开逆转置矩阵的推导。

`Varyings.normalWS : TEXCOORD2`用于把结果传向片元阶段。这里的`TEXCOORD2`是传递插值数据的语义，不代表一定要从模型读取第三套UV；本课放进去的是三维世界空间法线。

## 3. frag：恢复单位法线，读取主光照

源码位置：`frag`末尾的“S5a新增：主光照漫反射”。

```hlsl
float3 normalWS = normalize(input.normalWS);
Light mainLight = GetMainLight();
```

顶点之间的插值不保证向量仍为单位长度。因此顶点阶段变换法线后，片元阶段仍需要重新`normalize`，使后面的点积主要表达夹角，而不受法线长度影响。

`GetMainLight()`由本课引入的`RealtimeLights.hlsl`提供。它读取URP准备好的主光照数据，并不在Shader中搜索场景GameObject，也不需要我们写C#传灯光Transform。

本课只使用一盏Directional Light，并在场景的Sun引用中指定它。主要读取：

| 字段 | 本课含义 |
| --- | --- |
| `mainLight.direction` | 从表面指向光源的世界空间方向，方向光各处相同 |
| `mainLight.color` | 灯光颜色，已经包含灯光强度，不需要再乘一遍Inspector中的Intensity |
| `mainLight.distanceAttenuation` | 对本课方向光通常为1；这不是让方向光随距离变暗 |

Unity灯光Transform的正前方表示光线照出去的方向，`mainLight.direction`表示指向光源的方向，两者方向相反。转动方向光会改变照射方向，单纯移动它的位置不会改变本课的受光结果。

## 4. frag：用点积算出表面应该多亮

接着上一节的`normalWS`和`mainLight`：

```hlsl
half NdotL = saturate(dot(normalWS, mainLight.direction));
half3 litBase = charredBase * mainLight.color
    * (NdotL * mainLight.distanceAttenuation);
```

当N和L都是单位向量时，`dot(N,L)`就是两者夹角的余弦。`NdotL`读作“N点乘L”。

| 表面法线与光源方向的夹角 | 点积 | `saturate`之后 |
| --- | --- | --- |
| 0°，正对光源 | 1 | 1，直接光最强 |
| 60°，斜向光源 | 0.5 | 0.5 |
| 90°，与光源方向垂直 | 0 | 0 |
| 大于90°，背向光源 | 负数 | 0，直接光不贡献颜色 |

`saturate`将值限制到0至1。这里保留它是因为背光表面不应产生负的直接光颜色，与前面取消宽度参数的除零兜底是不同问题。

`charredBase`仍然是S4b计算出来的焦化底色。本课只给这部分乘上主光照。远离消融边缘时，它就是原贴图颜色；靠近焦化区时，它已经被局部压暗，再参与受光计算。

这是一版用于学习的Lambert式直接漫反射，没有加入环境光、间接光或镜面高光。因此背光处可以非常暗。这里的背光明暗由表面朝向决定，还不是其他物体挡住光源形成的投影阴影。

## 5. frag：最后独立加上余烬

源码位置：`frag`最后的返回值。

```hlsl
return half4(litBase + emission, 1.0);
```

原来的`emission`计算保持相同，仍由热量、冷热配色、亮度与闪动决定。它在底色完成光照后相加，所以转动主光照或将灯光强度设为0时，余烬依然可以发亮。

如果把`litBase + emission`一起乘`NdotL`，余烬就会在背光处一起熄灭。这与当前希望表现的自行发亮的燃烧边缘不同。

这里说的“独立”是指材质着色计算。最终颜色仍然会经过相机的Tonemapping、曝光和可选Bloom；改变这些后处理设置，余烬的显示结果也会变化。当前Shader中的自发光不会自动照亮旁边的物体。

## 6. URP怎样选择这个Pass

源码位置：`Pass`标签与`HLSLPROGRAM`开头。

```hlsl
Tags { "LightMode" = "UniversalForwardOnly" }
#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
```

`UniversalForwardOnly`让这个自行计算光照的Pass可以在Forward或Deferred渲染路径中按前向方式绘制。标签本身不会替我们计算光照，实际明暗仍来自`frag`中的公式。

项目当前PC Renderer使用Forward+。`_CLUSTER_LIGHT_LOOP`编译选项让URP选择与当前管线一致的数据读取路径；本课没有因此新增额外光源循环，也没有开始实现多光源照明。

本课只有这个表面颜色Pass。ShadowCaster、DepthOnly和DepthNormals等Pass是否需要及怎样同步裁剪，留到S5b结合当前管线逐项处理，不直接借用不认识消融规则的普通投影Pass。

## 7. 在Unity里观察

### 7.1 打开独立场景

1. 保存当前场景，单独打开`Assets/ShaderLearning/Scenes/S5a_MainLightDissolve.unity`。
2. 使用Game视图，固定为16:9，例如1280×720。相机不需要移动，也不需要进入Play模式。
3. 左球`S5a Left - S4b Unlit Reference`继续使用S4b无光照Shader；右球`S5a Right - Main Light`使用本课Shader。网格、贴图、消融进度0.5和闪动强度0保持相同。
4. 场景只有一盏`S5a Main Light`：白色、Intensity为1、关闭色温与阴影。`S5a Post Processing`使用独立Profile，Neutral、曝光0、Bloom Intensity为0。

先比较两个球的表面明暗，再观察亮边。Bloom暂时设为0，是为了清楚区分材质中的受光与自发光。

### 7.2 按顺序做四个小实验

| 实验 | 操作 | 期望观察 |
| --- | --- | --- |
| 表面朝向 | 将右球材质Dissolve Amount设为0，选中灯光，逐渐改变Transform的Y旋转；必要时也调整X旋转 | 右球出现随灯光移动的明暗；左球不随灯光转动而改变 |
| 灯光颜色 | 右球保持进度0，将灯光改为浅蓝色 | 右球底色受到灯光颜色影响；完成后恢复白色 |
| 余烬独立发亮 | 右球进度恢复0.5，将灯光Intensity设为0 | 右球表面直接光消失，缺口附近的余烬仍亮；左球仍按无光照方式显示 |
| 非均匀缩放 | 恢复灯光Intensity为1，暂将右球Scale改为(2.8,1.8,2.8)，再转动灯光 | 变成椭球后，表面明暗仍随变形后的法线变化；完成后恢复(2.8,2.8,2.8) |

完成后恢复右球进度0.5、灯光白色且Intensity为1、右球Scale为(2.8,2.8,2.8)。如要观察带光晕的最终组合，再将**S5a Profile**的Bloom Intensity从0改为0.35，保留参数覆盖勾选。

本场景左球复用S4c固定消融材质作为对照，不需要修改它；本轮实验只调整右球的S5a材质。更改材质或Profile资产会保存到资产本身，退出Play模式也不会自动撤销，按上面的值恢复即可。

### 7.3 分辨问题来自哪一段

- 右球变粉色：查看Console中的Shader编译错误，先确认URP包含文件与新增代码导入正常。
- 右球背面黑：当前没有环境光，背光处没有直接光贡献，这是本课模型的结果。
- 移动灯光没有变化：方向光按方向照明，应该旋转灯光。
- 转动灯光时缺口位置变化：先确认没有同时修改材质消融进度、球体旋转或Noise Map参数；本课没有改裁剪公式。
- 余烬仍有光晕：检查S5a Profile中的Bloom Intensity是否为0，且覆盖勾选开启。
- 地面没有投影或别的物体不能遮住光：本批没有接入阴影，不以这些现象作为S5a验证目标。

## 8. 本批验证与下一步

静态检查脚本：[CheckMainLight.ps1](../../../../.workbuddy/validation/shader-s5a/CheckMainLight.ps1)。检查新增法线数据传递、主光照接入、原燃烧计算保留、材质引用和场景内部引用。交付时没有由代理运行Unity、编译Shader或采集视觉结果。用户于2026-10-19反馈“S5a验证完了”，当前记录为用户已完成Unity验证；不据此补写逐项实验截图或学习理解结论。

用户目前对S4c反馈“大概看懂”，没有把该反馈记录为六组截图、Frame Debugger与GPU数据全部完成。本课也分别记录代码交付、Unity显示和学习理解。

下一批[S5b-1](Shader_S5b1_阴影与消融_分节学习.md)先接入阴影，学习接收阴影与投射阴影的区别，让投影遵循相同消融裁剪；相机所需深度Pass留给S5b-2核对。法线贴图、完整PBR和正式角色材质不在本批范围内。

参考：[Unity自定义Shader光照](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/use-built-in-shader-methods-lighting.html)、[Unity ShaderLab Pass标签](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/urp-shaders/urp-shaderlab-pass-tags.html)。本课还核对了项目本地URP的`RealtimeLights.hlsl`、`Core.hlsl`和Core包的`SpaceTransforms.hlsl`，未修改包源码。
