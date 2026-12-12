// GradientDirectionalSky.shader
// ---------------------------------------------------------------
// 用途：本项目自己写的天空盒。R0（2026-10-26）批次新增。
//
// 它解决的问题：Unity 自带的三种天空盒（Procedural、6 Sided、Panoramic）
// 都能做“上深下浅”的渐变，但都没有“太阳这一侧偏暖、背光那一侧偏冷”这个控制项。
// 《艾尔登法环》让天空承担区域配色，靠的正是这个控制项，所以这一块必须自己写。
//
// 它画在哪：这个材质挂在场景的 RenderSettings.skybox 上，也就是
// Window → Rendering → Lighting → Environment → Skybox Material；
// 同时要把相机的 Clear Flags 设为 Skybox。只改相机而没挂材质，画面仍是纯色。
//
// 已知限制（写在这里，避免以后重复踩）：
// 1. 参数 _SunDirection 是材质上的固定值，不会自动跟随场景里的方向光。
//    两者方向不一致时，天空的暖色会和建筑受光方向对不上。
// 2. 云层来自一张静态等距柱状贴图，不做流动、不做时间分档、不做昼夜循环。
//    需要云缓慢移动时再加 UV 偏移（路线图 R0b-4）。
// ---------------------------------------------------------------
// ---------------------------------------------------------------
// 流程总览（先看这里，再看下面代码）
//
// 【数据从哪来】
//   天空的颜色由两部分构成：
//     1) 底层渐变——不采样任何贴图，每个像素的颜色只由一个方向向量算出；
//     2) 云层——额外采样一张等距柱状（2:1）全景图，图里已经画好云的形态与明暗。
//   顶点阶段算两样东西交给片元：
//     positionCS —— 顶点在裁剪空间的位置，决定几何覆盖屏幕哪里（含相机平移，
//                   所以盒体永远包住相机）
//     viewDirWS  —— 从相机指向该顶点的单位方向，只保留旋转、丢掉平移，
//                   所以相机移动不会改变它
//
// 【片元怎么算】（顺序固定，后一步都在前一步结果上改）
//   输入：dir（归一化方向）、h = saturate(dir.y)（高度，0 地平线 / 1 天顶）
//
//   1. 三层基色
//      用 t = pow(h, _GradientExponent) 调整渐变曲线，
//      以 _MidPivot 为界分两段：
//        地平线色 → 中天色 → 天顶色
//      两段在中天共享 _MidColor，接缝连续。
//
//   2. 方向染色（本 shader 的核心）
//      d = dot(dir, sunDir)，范围 -1~1。
//      warmW = pow(saturate(d),  _DirectionPower)：向阳侧权重
//      coolW = pow(saturate(-d), _DirectionPower)：背光侧权重
//      两者互斥（d 不可能同时正负），保证一个像素只被一种方向色染。
//      再用 lerp 按权重混进基色。
//
//   3. 云层
//      把方向换算成等距柱状 UV（经度用 atan2，纬度用 asin），采样云层贴图。
//      贴图亮度决定“这里云有多厚”，超过阈值才算云，阈值到“阈值+软边”之间平滑过渡。
//      云的颜色直接取贴图再乘 _CloudTint，不重算光照——贴图里已经有受光面与背光面。
//      地平线附近按高度淡出，避免云与地面硬碰。
//
//   4. 太阳光晕
//      pow(saturate(d), 64) 得到很窄的亮斑，乘 _SunGlowStrength 后叠加，
//      让玩家能看出太阳在哪。设为 0 则看不出光源位置。
//
//   5. 天空内渐晕
//      用 dot(dir, camFwd) 判断像素靠不靠画面中心，
//      smoothstep 平滑成系数，按 _VignetteStrength 压暗边缘。
//      只作用于天空，不影响角色与 UI。
//
//   6. 曝光
//      col *= _Exposure，alpha 固定 1。
//
// 【调参入口】
//   BaseGradient     —— 底色三段与渐变形状
//   SunDirectionTint —— 方向染色与太阳光晕
//   SkyVignette      —— 天空内渐晕
//   CloudLayer       —— 云层贴图、云量阈值、软边、染色
//   Output           —— 整体曝光
//
// 【注意】
//   _SunDirection 是材质固定值，不会自动跟随场景方向光；
//   两者不一致时暖色会和建筑受光方向对不上（见头部“已知限制”第 1 条）。
// ---------------------------------------------------------------
Shader "Sky/GradientDirectional"
{
    Properties
    {
        [Header(BaseGradient)]
        // 地平线附近的颜色。调亮它能让远处的建筑轮廓更清楚地从天空里分出来。
        _HorizonColor ("地平线色", Color) =  (0.30, 0.35, 0.40, 1)
        // 中天（地平线与天顶之间）的颜色，通常是最能代表这个区域调性的那一层。
        _MidColor ("中天色", Color) =  (0.13, 0.19, 0.28, 1)
        // 天顶颜色。它占据画面最大面积，所以对整体明暗影响最大，一般压得最暗。
        _ZenithColor ("天顶色", Color) =  (0.04, 0.07, 0.14, 1)
        // 中天在渐变里的高度位置，0 表示贴着地平线，1 表示顶到天顶。
        // 调小它，冷色区域会向下压、亮带变窄；调大它，亮带变宽。
        _MidPivot ("中天位置(0地平线-1天顶)", Range(0.05, 0.9)) = 0.32
        // 渐变往哪边挤。大于 1 时颜色集中在地平线附近、天顶大片同色，更接近真实天空。
        _GradientExponent ("渐变收敛指数", Range(0.2, 4)) = 1.1

        [Header(SunDirectionTint)]
        // 太阳所在的世界空间方向（只取方向，长度会被归一化）。
        // 必须和场景方向光的朝向大致一致，否则暖色会出现在错误的一侧。
        _SunDirection ("太阳方向(世界空间)", Vector) =  (0.35, 0.45, 0.82, 0)
        // 朝向太阳那一侧染上的颜色，一般取偏暖的日光色。
        _SunsideColor ("向阳侧色", Color) =  (1.00, 0.84, 0.60, 1)
        // 背对太阳那一侧染上的颜色，一般取偏冷的天空散射色。
        _BacksideColor ("逆光侧色", Color) =  (0.42, 0.52, 0.72, 1)
        // 方向色的聚拢程度。指数越大，暖色越集中在太阳附近；越小，整半边天都偏暖。
        _DirectionPower ("方向权重指数", Range(0.5, 8)) = 2.2
        // 方向染色的总开关。0 表示完全不加方向色，1 表示完全替换成方向色。
        _DirectionStrength ("方向染色强度", Range(0, 1)) = 0.55
        // 太阳附近那块柔和亮部的强度。设为 0 时天空只有渐变和染色，没有明显的光源位置。
        _SunGlowStrength ("太阳光晕强度", Range(0, 2)) = 0.5

        [Header(SkyVignette)]
        // 渐晕的起始位置。值越小，被压暗的面积越大；1 表示完全不压暗。
        _VignetteStart ("渐晕起始(1=中心)", Range(0, 1)) = 0.55
        // 渐晕的压暗程度。注意这一段只压天空，不压角色和 UI，与 Volume 里的 Vignette 不同。
        _VignetteStrength ("渐晕强度", Range(0, 1)) = 0.22

        [Header(CloudLayer)]
        // 云层贴图，要求是等距柱状（2:1）的全景图。
        // 它的亮度用来判断“这里云有多厚”，颜色则直接作为云的颜色、再乘 _CloudTint。
        _CloudTex ("云层贴图(等距柱状)", 2D) = "black" {}
        // 云层的整体不透明度。0 表示完全没有云，退回纯渐变。
        _CloudAmount ("云层强度", Range(0, 1)) = 0.85
        // 亮度低于这个值的部分算作“晴空”，高于它的才算云。调高会减少云量。
        // 注意比较的是线性空间亮度：sRGB 贴图被采样时会自动转成线性，
        // 所以这里的数值明显小于在线性图里看到的灰度。深色天空图一般落在 0.1 附近。
        _CloudThreshold ("云层阈值(线性亮度)", Range(0, 1)) = 0.12
        // 云的边缘软硬。值小则云块边界锐利、空隙清楚；值大则过渡绵长，容易糊成一片雾。
        // 与阈值一起构成 smoothstep 的两端：亮度从阈值升到“阈值+软边”时，云从无到满。
        _CloudSoftness ("云层软边", Range(0.01, 0.5)) = 0.10
        // 云层的染色乘数。贴图本身已经画好了云的明暗与体积，这里只把它整体压冷或压暗，
        // 不再自己重算云的光照，避免把美术已经做好的层次丢掉。
        _CloudTint ("云层染色", Color) = (0.80, 0.90, 1.00, 1)
        // 贴图的横向重复次数。只影响云的疏密，不影响方向。
        _CloudUvScale ("云层横向缩放", Range(0.25, 4)) = 1.0

        [Header(Output)]
        // 整体曝光。HDR 管线里允许大于 1，超出 1 的部分会被 Bloom 当作亮部处理。
        _Exposure ("曝光", Range(0.1, 4)) = 1.0
    }

    SubShader
    {
        // 这四个标记共同决定“这块材质被当作天空盒处理”：
        // Queue=Background 让它排在所有不透明物体之前绘制；
        // RenderType=Background 让 Unity 把它识别为背景类型；
        // PreviewType=Skybox 只影响材质球的预览显示方式；
        // RenderPipeline 指定 URP，避免在有多个管线时走错分支。
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        // 相机位于盒体内部，看到的是盒子的背面，所以要关闭背面剔除。
        // 天空没有厚度，写深度会让它挡住后面的建筑和角色，所以关闭深度写入。
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 顶点输入。只取位置，因为天空的颜色完全由方向算出，用不到法线和 UV。
            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            // 顶点输出。
            // positionCS 交给光栅化决定像素落在屏幕的哪里；
            // viewDirWS 表示"这个像素对应的天空方向"，会被光栅化插值后送进片元。
            // 注意插值会改变长度，所以片元里使用前仍需再归一化一次。
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS : TEXCOORD0;
            };

            // 材质参数统一放进一个 CBUFFER。
            // URP 的 SRP Batcher 要求：Properties 里声明的每个参数都必须在这里出现，
            // 名字和类型要对上，并且全部在同一个 CBUFFER 内。
            // 漏掉任何一个、或把参数写在 CBUFFER 外，都会让这个材质退出合批。
            CBUFFER_START(UnityPerMaterial)
            /// <summary>地平线附近的天空颜色，与 Properties 里的“地平线色”对应；调亮它能让远处建筑的轮廓更清楚地从天空里分出来</summary>
            float4 _HorizonColor;
            /// <summary>中天（地平线与天顶之间）的颜色，通常最能代表这个区域的整体调性</summary>
            float4 _MidColor;
            /// <summary>天顶颜色；它占据画面最大面积，对整体明暗影响最大，一般压得最暗</summary>
            float4 _ZenithColor;
            /// <summary>朝向太阳那一侧染上的颜色，一般取偏暖的日光色</summary>
            float4 _SunsideColor;
            /// <summary>背对太阳那一侧染上的颜色，一般取偏冷的天空散射色</summary>
            float4 _BacksideColor;
            /// <summary>太阳所在的世界空间方向，只使用 xyz，长度会被归一化；必须与场景方向光的朝向大致一致，否则暖色会出现在错误的一侧</summary>
            float4 _SunDirection;
            /// <summary>中天在渐变里的高度位置，0 贴着地平线、1 顶到天顶；调小让冷色区域向下压、亮带变窄，调大让亮带变宽</summary>
            float _MidPivot;
            /// <summary>渐变收敛指数；大于 1 时颜色集中在地平线附近、天顶大片同色，更接近真实天空</summary>
            float _GradientExponent;
            /// <summary>方向色的聚拢程度；指数越大暖色越集中在太阳附近，越小整半边天都偏暖</summary>
            float _DirectionPower;
            /// <summary>方向染色的总强度；0 表示完全不加方向色，1 表示完全替换成方向色</summary>
            float _DirectionStrength;
            /// <summary>太阳附近那块柔和亮部的强度；设为 0 时天空只有渐变和染色，看不出光源位置</summary>
            float _SunGlowStrength;
            /// <summary>渐晕的起始位置；值越小被压暗的面积越大，1 表示完全不压暗</summary>
            float _VignetteStart;
            /// <summary>渐晕的压暗程度；这一项只压天空，不压角色与界面，与 Volume 里的 Vignette 不是一回事</summary>
            float _VignetteStrength;
            /// <summary>整体曝光；HDR 管线里允许大于 1，超出 1 的部分会被 Bloom 当作亮部处理</summary>
            float _Exposure;
            /// <summary>云层整体不透明度；0 表示完全没有云，退回纯渐变</summary>
            float _CloudAmount;
            /// <summary>云层阈值；贴图亮度低于它的部分算晴空，高于它的才算云，调高会减少云量</summary>
            float _CloudThreshold;
            /// <summary>云层软边；与阈值一起构成 smoothstep 的两端，值小则云块边界锐利、空隙清楚</summary>
            float _CloudSoftness;
            /// <summary>云层染色乘数；贴图已含云的明暗，这一项只做整体压冷或压暗</summary>
            float4 _CloudTint;
            /// <summary>云层横向缩放；只影响云的疏密，不改变方向</summary>
            float _CloudUvScale;
            CBUFFER_END

            // 纹理与采样器必须声明在 CBUFFER 外面，SRP Batcher 对纹理有单独的布局要求。
            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                // 把顶点送到裁剪空间，决定这块几何覆盖屏幕上的哪些像素。
                // 这里用的是完整 4x4 矩阵，所以盒体会跟着相机移动，始终把相机包在里面。
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);

                // 同一个 unity_ObjectToWorld，两种用法，区别在于用不用平移列：
                // 1. positionCS 走 TransformObjectToHClip（完整 MVP）：引擎把盒体摆在相机处，
                //    天空才会始终包围视线。真正起作用的是矩阵的平移列 = 相机世界坐标。
                // 2. viewDirWS 只取左上 3x3：丢掉平移，结果与相机位置无关。
                //
                // positionOS 是内置盒体的固定顶点坐标。立方体顶点在 (±1, ±1, ±1)，
                // 长度是 √3 而不是 1，所以归一化是必需的，不是保险措施。
                // 另外注意：viewDirWS 经光栅化插值后长度会变，片元里使用前还要再归一化一次。
                // 它乘出来的是“从天空盒中心（也就是相机位置）指向这个顶点”的方向向量。
                OUT.viewDirWS = normalize(mul((float3x3)unity_ObjectToWorld, IN.positionOS.xyz));
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                // 插值后的方向长度不一定为 1，这里重新归一化，后面所有点积才准确。
                float3 dir = normalize(IN.viewDirWS);

                // 竖直分量：抬头看天顶接近 1，平视地平线接近 0，向下看是负数。
                // saturate 把负数也压到 0，让地平线以下的处理与地平线一致。
                float h = saturate(dir.y);

                // ---- 1. 三层基色 ----------------------------------------------------
                // 先把高度压成 0-1 的渐变参数，再按中天位置分两段插值
                // pow 用来控制渐变往哪边挤：指数大于 1 时亮带集中在低处。
                float t = pow(h, _GradientExponent);

                // 地平线到中天这一段：t / _MidPivot 得到“在中天以下走了多少比例”。
                // max(_MidPivot, 1e-4) 是防止把中天位置调成 0 时除以零。
                float3 lower = lerp(_HorizonColor.rgb, _MidColor.rgb, saturate(t / max(_MidPivot, 1e-4)));
                // 中天到天顶这一段：同理，把超出中天的部分按剩余比例分摊。
                float3 upper = lerp(_MidColor.rgb, _ZenithColor.rgb, saturate((t - _MidPivot) / max(1.0 - _MidPivot, 1e-4)));
                // 按当前高度落在哪一段，取对应的结果。两段在中天位置取值相同，所以接缝不断开。
                float3 col = (t < _MidPivot) ? lower : upper;

                // ---- 2. 方向染色 ----------------------------------------------------
                // 与太阳方向点积：>0 偏向阳，<0 偏逆光。两侧各上一种颜色，互不干扰
                // _SunDirection 只取前三个分量当方向用，长度由 normalize 统一。
                float3 sunDir = normalize(_SunDirection.xyz);

                // 点积结果落在 -1 到 1 之间：1 表示正对太阳，0 表示与太阳成直角，-1 表示背对。
                float d = dot(dir, sunDir);

                // saturate(d) 只保留偏向阳的一半，saturate(-d) 只保留偏背阴的一半，
                // 两半互不重叠，所以同一个像素不会同时被两种方向色影响。
                // 外层 pow 决定方向色向太阳聚拢的程度。
                float warmW = pow(saturate(d), _DirectionPower);
                float coolW = pow(saturate(-d), _DirectionPower);

                // 用 lerp 把方向色混进基色，混多少由权重乘以总强度决定。
                col = lerp(col, _SunsideColor.rgb, warmW * _DirectionStrength);
                col = lerp(col, _BacksideColor.rgb, coolW * _DirectionStrength);

                // ---- 3. 云层 ------------------------------------------------------
                // 这一层只借用贴图的“形状”，颜色仍由本 Shader 的参数决定。
                // 等距柱状贴图：横向 u 由水平方向的夹角决定，纵向 v 由竖直分量决定。
                // 1/2π≈0.159155、1/π≈0.318310，把弧度换算成 0-1 的纹理坐标。
                float2 cloudUv;
                cloudUv.x = atan2(dir.z, dir.x) * 0.15915494 + 0.5;
                cloudUv.y = asin(clamp(dir.y, -1.0, 1.0)) * 0.31830989 + 0.5;
                // 只缩放横向，纵向保持 1，否则云会被压扁。
                cloudUv.x *= _CloudUvScale;

                // 用上一步算好的 cloudUv，去贴图上取这个位置的颜色，得到一个 rgb。
                float3 cloudSample = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cloudUv).rgb;
                // 这张全景图在 v≈0.5 处带着照片自己的水天交界，直接采样会在地平线上出现褐色横带；
                // 钳住 v 或取单行作参考，又会把那一行拉成竖条纹。所以地平线附近让贴图整体退出，
                // 交给底层渐变的纯色过渡——真实场景里地平线一带本来就有雾霭，正好收在这里。
                // 取亮度当"云有多厚"，不取颜色：贴图自带的色调会污染前面的方向染色。
                // Rec.709 权重，绿色最敏感、蓝色最不敏感。
                // 注意：sRGB 贴图采样时会自动转成线性，所以这里是线性亮度，
                // 与 _CloudThreshold 的比较也在同一空间；调参时不要按 sRGB 灰度去估。
                float cloudMask = dot(cloudSample, float3(0.2126, 0.7152, 0.0722));

                // 阈值 + 软边：把连续亮度切成"晴空 / 云边 / 实心云"三段。
                // 低于 _CloudThreshold 直接归零，避免大片低亮度区域都变成半透明云、
                // 铺满全天看起来像雾；高于 _CloudThreshold + _CloudSoftness 归为实心云。
                // 用 smoothstep 而不是线性：smoothstep 两端导数为 0，
                // 云块边界不会出现隐约的描边（线性映射的两端有折角）。
                cloudMask = smoothstep(_CloudThreshold, _CloudThreshold + _CloudSoftness, cloudMask);
                // 仰角 12 度以下贴图完全退出，25 度以上完全生效，中间平滑过渡。
                cloudMask *= smoothstep(0.12, 0.25, dir.y);

                // 地平线附近淡出，避免云与地面在一条线上硬碰。

                // 云的颜色直接取贴图本身：那张图已含云的受光面、背光面和体积，
                // 自己再算一遍光照只会把美术成果抹掉。_CloudTint 只做整体压冷或压暗。
                float3 cloudCol = cloudSample * _CloudTint.rgb;

                // 按"云量 × 总强度"把云混进天空。_CloudAmount = 0 时完全退回纯渐变。
                col = lerp(col, cloudCol, cloudMask * _CloudAmount);

                // ---- 4. 太阳光晕 ----------------------------------------------------
                // 太阳附近加一点柔和亮部，让玩家能看出太阳在哪个方向；不需要这块亮部时把强度设为 0
                // 指数取 64 是为了让亮部范围足够小，接近一个光斑而不是整片天。
                float sunGlow = pow(saturate(d), 64.0) * _SunGlowStrength;
                col += _SunsideColor.rgb * sunGlow;

                // ---- 5. 天空内渐晕 --------------------------------------------------
                // 用视线与相机前向的夹角压暗画面边缘。注意：这是"只压天空"，
                // 与 Volume 里那个会连角色一起压暗的 Vignette 不是一回事
                //
                // UNITY_MATRIX_V 是视图矩阵，它的第三列是相机自身在世界空间里的 Z 轴；
                // Unity 相机的 Z 轴指向后方，所以取负号才是相机的前向。
                float3 camFwd = -UNITY_MATRIX_V[2].xyz;

                // 这个像素的方向越接近相机前向，说明它越靠画面中心，值越接近 1。
                float facing = saturate(dot(dir, normalize(camFwd)));

                // smoothstep 把“朝向比例”变成平滑过渡，如果采用线性增长会出现一条硬边。
                // 中心附近 vig 接近 1，边缘接近 0。
                float vig = smoothstep(_VignetteStart, 1.0, facing);

                // 中心乘以 1 不受影响，边缘按 _VignetteStrength 的比例压暗。
                // lerp(a, b, t) = a + (b - a) * t
                col *= lerp(1.0, vig, _VignetteStrength);

                // 输出前统一乘曝光。alpha 固定为 1，天空不参与透明混合。
                return float4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}