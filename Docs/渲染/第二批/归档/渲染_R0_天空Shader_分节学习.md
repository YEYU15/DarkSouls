# 渲染 R0：让画面画出天空（渐变与方向染色）

本课是整个渲染线的第一课。在它之前，`AcademyWard_Art` 的相机使用纯色背景，背景颜色是 `(0.16,0.19,0.22)` 的一块灰蓝，没有天空。本课加入一个自己写的天空盒，让画面先有"天"，后面才有条件讨论灯光、雾和区域配色。

本课只处理天空本身。灯光清理、距离雾、高度雾、体积雾都不在本课范围内。

> **本文档描述的自研天空 shader 已归档，不再使用（2026-10-26）。**
>
> 实测发现云层是 frag 的最后一步、权重 1.0，把底层渐变与方向染色 100% 覆盖：把方向染色从 0.08 拉到 1.0 并把向阳侧改成纯红，天空平均只变化 **1.45/255（0.6%）** 的像素。同时现成全景图的画面质量本身超过自研版本（自研版因 tint 加渐晕，天空平均亮度从 98 压到 58）。因此改用 `Skybox/Panoramic`。
>
> shader 与材质已移到 `归档/Sky/`，实际使用的是 `Assets/Shaders/Sky/Sky_Panoramic.mat`。
>
> **保留本文档的理由**：第 2 至 7 节讲的是天空盒原理（为什么跟随相机、为什么 `ZWrite Off` 与 `Cull Off`、`unity_ObjectToWorld` 怎么拆出方向、URP 靠哪三个 Tag 认它是天空盒），这些与"用不用自研 shader"无关，换成 Panoramic 后依然成立。
>
> 判断依据与实测数据见[路线图](../开发/渲染与Shader_后续开发路线图.md)第 9 节。


新增 [GradientDirectionalSky.shader](Sky/GradientDirectionalSky.shader) 与[Sky_GradientDirectional.mat](Sky/Sky_GradientDirectional.mat)。没有新增 C# 脚本，没有修改任何场景、灯光、Volume 或渲染配置。

## 1. 从本批新增的数据传递关系开始

```text
天空盒盒体的顶点数据 positionOS
    → GPU 执行 vert
        → TransformObjectToHClip：把顶点送到裁剪空间，决定这块几何画在屏幕上哪里
        → mul((float3x3)unity_ObjectToWorld, positionOS)：去掉平移，只留方向
    → GPU 光栅化，并在像素之间插值 viewDirWS
    → GPU 执行 frag
        → normalize：恢复单位长度
        → saturate(dir.y) 与 pow：算出上下渐变的位置
        → 两段 lerp：地平线 → 中天 → 天顶
        → dot(dir, sunDir)：判断这个像素偏向阳还是背阴
        → 两次 lerp：把方向颜色混进基色
        → dot(dir, 相机前向)：判断这个像素离画面中心多远
        → 乘法：压暗边缘
    → 输出 col * _Exposure，交给 HDR 颜色缓冲区与 Tonemapping
```

`vert`和`frag`是通过`#pragma`指定的 GPU 入口，彼此不是普通函数调用。顶点结果先经过光栅化和插值，才成为片元输入。`TransformObjectToHClip`是在入口内部调用的 URP 函数。

关键新增代码全部在 `Assets/Shaders/Sky/GradientDirectionalSky.shader` 里，顺序是：`Properties` → `CBUFFER` → `vert` → `frag`。

## 2. 先说清"天空盒"到底是什么

这是本课最容易误解的一处。

天空盒不是一个贴在屏幕上的背景图，它是**一个永远跟着相机走的盒体**。Unity 每帧先在渲染队列的最前面画它，再画建筑和角色。所以：

- 玩家永远走不到天上去，因为盒子跟着相机移动。
- 它必须"没有厚度"，所以 SubShader 里写了 `ZWrite Off`。否则盒体的面会把后面的东西挡住。
- 它必须双面可见（相机在盒子内部，看到的是背面），所以写了 `Cull Off`。
- 它被排在 `Queue = "Background"`，保证先于所有不透明物体绘制。

既然盒子永远跟着相机，那么"这个像素在盒子上的哪个位置"就没有意义，只有"朝哪个方向看"有意义。这就是 `vert` 要做的事。

## 3. vert：把顶点变成视线方向

源码位置：`vert`函数。

```hlsl
OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);

// 天空盒物体跟随相机，但带平移；只取 3x3 部分即得到"方向"而不是"位置"
OUT.viewDirWS = normalize(mul((float3x3)unity_ObjectToWorld, IN.positionOS.xyz));
```

`unity_ObjectToWorld`是完整的 4×4 变换矩阵，它除了旋转和缩放，还包含**当前位置**。如果直接用它变换顶点，得到的是"盒体上这一点的世界坐标"，而这个坐标会随着相机移动而移动。

`(float3x3)`把矩阵裁成只保留旋转和缩放的部分，丢掉平移。变换完再归一化成单位向量，得到的就是"从相机看出去的方向"。

`OS`表示 Object Space（模型空间），`WS`表示 World Space（世界空间）。这个命名沿用项目里其他 Shader 的写法，读到后缀就知道处于哪个空间。

## 4. frag 第一段：三层基色

源码位置：`frag`函数第 1 段。

```hlsl
float  h = saturate(dir.y);                 // 0 = 地平线，1 = 正上方
float  t = pow(h, _GradientExponent);

float3 lower = lerp(_HorizonColor.rgb, _MidColor.rgb,
                    saturate(t / max(_MidPivot, 1e-4)));
float3 upper = lerp(_MidColor.rgb, _ZenithColor.rgb,
                    saturate((t - _MidPivot) / max(1.0 - _MidPivot, 1e-4)));
float3 col = (t < _MidPivot) ? lower : upper;
```

逐句说：

- `dir.y`是视线方向的竖直分量。抬头看天顶时接近 1，平视地平线时接近 0，向下看为负，所以外面套一层`saturate`夹到 0 至 1。
- `pow(h, _GradientExponent)`用来控制渐变"往哪边挤"。指数大于 1 时，颜色会更集中在地平线附近，天顶大片同色，这在真实天空里更常见。
- 内层`lerp(a, b, k)`是线性插值：`k`为 0 得到`a`，为 1 得到`b`。所以先把`t`除以`_MidPivot`，得到"在中天以下占了多少比例"；`upper`同理算中天以上。
- `max(_MidPivot, 1e-4)`是防止有人把中天位置调成 0 导致除以零。
- 最后按`t`落在中天以下还是以上，二选一。这样三层颜色能连成一条不断开的曲线。

为什么不用一条从地平线直接插到天顶：因为中间那段往往是过渡色，直接插值会得到一个发灰的结果，和真实天空差得远。

## 5. frag 第二段：太阳方向染色

这一段是这个 Shader 存在的理由。Unity 自带的三种天空盒都能做上下渐变，但都不能"向阳侧暖、逆光侧冷"。

```hlsl
float3 sunDir = normalize(_SunDirection.xyz);
float  d      = dot(dir, sunDir);

float  warmW = pow(saturate( d), _DirectionPower);
float  coolW = pow(saturate(-d), _DirectionPower);

col = lerp(col, _SunsideColor.rgb,  warmW * _DirectionStrength);
col = lerp(col, _BacksideColor.rgb, coolW * _DirectionStrength);
```

- `dot(a, b)`是点积。两个单位向量方向完全相同时结果为 1，互相垂直为 0，完全相反为 -1。所以`d`直接表达了"这个像素朝向和太阳朝向有多接近"。
- `saturate(d)`只保留正的一半，即偏向阳的部分；`saturate(-d)`只保留偏背阴的部分。两半互不重叠，所以两种颜色不会同时作用于同一个像素。
- `pow(..., _DirectionPower)`控制颜色向太阳方向聚拢还是铺开。指数越大，暖色越集中在太阳附近；越小，整个半边天都偏暖。
- `_DirectionStrength`是总开关，0 表示完全不加方向色，1 表示完全替换成方向色。

需要注意：`_SunDirection`是材质上的一个参数，**不会自动跟随场景里的方向光**。它和主光方向不一致时，天空的暖色会和建筑受光方向对不上，这一点在第 8 节有一个专门的实验。

## 6. frag 第三段：天空内渐晕

```hlsl
float3 camFwd = -UNITY_MATRIX_V[2].xyz;
float  facing = saturate(dot(dir, normalize(camFwd)));
float  vig    = smoothstep(_VignetteStart, 1.0, facing);
col *= lerp(1.0, vig, _VignetteStrength);
```

`UNITY_MATRIX_V`是视图矩阵。它的第三列是相机自己在世界空间的 Z 轴，而 Unity 相机的 Z 轴指向**后方**，所以要取负号，才得到相机的前向。

`facing`为 1 表示这个像素在画面正中心，接近 0 表示在画面边缘。`smoothstep`把这段关系变成平滑的过渡，`lerp(1.0, vig, ...)`保证中心不受影响、边缘按强度压暗。

**这一段和 Volume 里的 Vignette 不是一回事。** Volume 的 Vignette 作用于整幅画面，会把角色和 UI 一起压暗；这里只压天空。想清楚这个区别，比记住代码更重要。

## 7. URP 怎么把这块材质当天空盒

三处标记缺一不可：

| 位置 | 写法 | 作用 |
| --- | --- | --- |
| SubShader 的 `Tags` | `"Queue" = "Background"` | 排在最前绘制 |
| SubShader 的 `Tags` | `"RenderType" = "Background"` | 让 Unity 把它识别为天空盒类型 |
| SubShader 的 `Tags` | `"PreviewType" = "Skybox"` | 材质球预览时用球形显示 |

另外 `renderPipeline`标记为`UniversalPipeline`，确保在 URP 下走正确分支。

材质本身要挂到**场景的 `RenderSettings.skybox`**，位置是 `Window → Rendering → Lighting → Environment → Skybox Material`。然后在相机上把`Clear Flags`设为`Skybox`。只改相机不改环境设置，看到的仍然是纯色。

## 8. 在 Unity 里观察

### 8.1 打开一个独立场景

不要用`AcademyWard_Art`。天空盒材质写在场景的`RenderSettings`里，而那个场景同时被地图素材那边使用，两边都改会互相覆盖。

新建空场景，保存到`Assets/Scenes/Previews/`，例如`Sky_R0_Preview`。

### 8.2 接上材质

1. 打开`Window → Rendering → Lighting`，在`Environment`面板把`Skybox Material`设为`Sky_GradientDirectional`。
2. 场景里若有相机，把相机的`Clear Flags`设为`Skybox`。
3. 把`Scene`视图切成`Game`查看实际画面。

### 8.3 按顺序做五个小实验

| 实验 | 改动 | 应该看到什么 |
| --- | --- | --- |
| 基线 | 不改 | 上深下浅的冷色天，地平线附近偏亮 |
| 地平线 | 把`地平线色`调成暖黄 | 只有贴近地平线的一条带变黄，天顶不变 |
| 中天位置 | 把`中天位置`从 0.32 调到 0.6 | 冷色区域向上扩张，亮带变窄 |
| 太阳方向 | 把`太阳方向`的 x 从正改负 | 左右两侧的冷暖互换 |
| 渐晕 | 把`渐晕强度`从 0.22 调到 0.8 | 画面四角明显变暗，中心不变 |

### 8.4 出问题怎么分辨是哪一段

| 现象 | 大概率原因 |
| --- | --- |
| 画面全黑或全粉 | Shader 编译失败，或材质没有正确引用这个 Shader |
| 画面是单一纯色、看不到渐变 | `Clear Flags`仍是`SolidColor`，天空根本没画 |
| 有渐变但没有方向色 | `_SunDirection`朝向与预期差很远，或被压成了 0 |
| 地平线附近出现明显色带 | `_GradientExponent`太小，把颜色挤在了一小段里 |
| 天空亮但没有层次 | `_Exposure`太高，把上半部分压到了同一个亮度 |

## 9. 本批验证与下一步

**已完成的检查**

- Shader 第一次导入时报告 ShaderLab 解析错误，原因是`[Header(三层基色)]`的属性参数按标识符解析，不接受中文。四个`Header`改成英文后重新导入。
- 修正后通过 MCP 请求 Unity 刷新资源，再读取 Console：0 条 Error、0 条 Warning。这是编辑器侧的结果，不等于画面效果已经通过。

**尚未验证**

- 天空的实际观感：偏亮、偏暗还是偏灰，地平线是否分得清，左右冷暖是否看得出来。
- 材质尚未挂到任何场景的`RenderSettings`，相机`Clear Flags`也没有改。

**下一步**

- 本课确认后进入 R1：清理 67 盏灯的用途，并打开原生距离雾。届时天空的颜色会成为雾色的基准，两件事必须一起看。
