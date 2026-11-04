// 屏幕空间高度雾：HeightFogFeature提供真实相机深度与逆GPU视图投影矩阵。
// 密度ρ(h)=base*exp(-(h-groundY)/falloff)，沿相机到不透明表面的视线做解析积分。
// 光学厚度τ=base*falloff/dirY*(exp(-camHeight/falloff)-exp(-(camHeight+dirY*D)/falloff))。
// 水平视线的极限为τ=base*D*exp(-camHeight/falloff)，雾量为1-exp(-τ)。
// 屏幕空间高度雾：HeightFogFeature 提供真实相机深度与逆 GPU 视图投影矩阵。
//
// 【物理模型】
//   密度随高度指数衰减：ρ(h) = base * exp(-(h - groundY) / falloff)
//     base     = 参考高度处（h = groundY）的密度，单位：每米
//     falloff  = 衰减高度，密度降到 1/e 所升高的米数
//     groundY  = 雾层参考高度，一般取地面 y
//
// 【解析积分】
//   沿"相机 → 不透明表面"的视线对密度做积分，得到光学厚度 τ。
//   这段直线路径的 ρ(h) 积分有闭式解（不需要光线步进）：
//     τ = base * falloff / dirY * (exp(-camHeight/falloff) - exp(-(camHeight+dirY*D)/falloff))
//   其中 camHeight = 相机相对雾层的高度，dirY = 视线方向的归一化 y 分量，D = 视线长度。
//
// 【水平视线极限】
//   dirY → 0 时上面的公式会出现 0/0，取极限得：
//     τ = base * D * exp(-camHeight / falloff)
//   代码里通过 (1 - exp(-q)) / q 的级数展开处理这个极限。
//
// 【最终雾量】
//   fogAmount = 1 - exp(-τ)，即"光线被雾遮挡的比例"。
//   0 = 完全清晰，1 = 完全被雾吞没。
Shader "Hidden/HeightFog/HeightFog"
{
    Properties
    {
        _FogColor ("雾色", Color) =  (0.30, 0.36, 0.42, 1) // 远处最终趋近的颜色
        _BaseDensity ("参考高度处密度(每米)", Range(0, 0.5)) = 0.05 // groundY 处的密度
        _Falloff ("衰减高度(米)", Range(0.1, 20)) = 4 // 密度衰减尺度，越大雾越"高"
        _GroundY ("雾层参考世界高度", Float) = 0 // 雾层起始高度
        _MaxDistance ("几何与天空最大积分距离(米)", Float) = 60 // 视线最远积分距离，防止无限远
        _SunScatteringStrength ("太阳散射强度（由场景控制）", Range(0, 2)) = 0
        [Enum(Fog, 0, Red, 1, Amount, 2, Parameters, 3)]
        _DebugMode ("诊断模式", Float) = 0
        // DebugMode 说明：
        //   0 = 正常雾
        //   1 = 纯红（确认全屏 Pass 是否执行）
        //   2 = 雾量灰度图（看 fogAmount 分布）
        //   3 = 参数可视化（调参时快速看三个参数当前取值）
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }        // 只给 URP 用，内置管线忽略

        // ── 渲染状态 ──────────────────────────────────────────────
        ZWrite Off        // 不写深度：这是后处理，深度已由几何阶段写好
        ZTest Always        // 不做深度测试：全屏三角覆盖每个像素，都该跑
        Cull Off        // 不剔除背面：全屏三角只有一面，剔除会画不出来

        Pass
        {
            Name "HeightFog"

            // ── 混合方式 ─────────────────────────────────────────────
            // 输出的是 (fogColor.rgb, fogAmount)，按 alpha 混合到底图上：
            //   RGB：结果 = 雾色 * fogAmount + 原色 * (1 - fogAmount)  ← 就是 lerp
            //   A  ：Zero One → 保留目标原有的 alpha，不被雾覆盖
            // 好处：不需要采样颜色纹理，直接让固定功能混合读取目标原色，
            //       省一次全屏采样，也不需要中间拷贝。
            // 只输出雾色与雾量，由固定功能混合读取目标原色，不采样或复制颜色纹理。
            // 独立保留目标alpha；纯红诊断的alpha为1，目标RGB贡献为零。
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ── 每相机由 Feature 通过 MaterialPropertyBlock 传入的数据 ──
            // 【为什么不能放进 CBUFFER UnityPerMaterial】每个相机都不同，放进去会打断 SRP Batcher。
            // 【名字必须和 C# 端完全一致】对不上不会报错，只会静默不生效。

            // 相机深度图。来源：C# 端 SetTexture(DepthId, depthTexture)，
            // depthTexture 是 resources.cameraDepthTexture 执行阶段兑现的真实纹理。
            // _X 后缀兼容 XR。
            TEXTURE2D_X_FLOAT(_HeightFogDepthTexture);

            // UV 翻转系数。来源：C# 端 SetVector(DepthScaleBiasId, flipUV ? (1,-1,0,1) : (1,1,0,0))。
            // 用法：uv' = uv * xy + zw，处理跨平台 Y 轴方向差异。
            float4 _HeightFogDepthScaleBias;

            // 相机世界位置。来源：C# 端 SetVector(CameraPositionId, pass.view.inverse.GetColumn(3))，
            // 即视图矩阵逆的第 4 列（平移列）。xyz 有用，w 忽略。
            float4 _HeightFogCameraPosition;

            // 逆视图投影矩阵。来源：C# 端 SetMatrix(InvViewProjectionId, (gpuProjection * pass.view).inverse)。
            // 作用：屏幕坐标 + 深度 → 世界坐标。
            float4x4 _HeightFogInvViewProjection;
            // R2太阳散射新增：Controller经当前Draw的属性块传入，颜色已乘光强。
            float4 _HeightFogSunDirection;
            float4 _HeightFogSunColor;

            // ── 每材质由 Inspector 配置的参数 ──
            // 下面 7 个就是 Properties 块里定义的 7 个：Properties 负责 Inspector 显示（默认值/范围/名字），
            // CBUFFER 负责告诉 GPU 怎么打包，shader 运行时读的是这里。
            // 这些值所有相机都一致，放进 UnityPerMaterial 让 SRP Batcher 能一直复用。
            // （上面的 _HeightFog* 是每相机变化的，不能放进来，否则每台相机都会打断批处理。）
            // 材质参数使用相同常量缓冲布局；每相机纹理和矩阵由Feature的属性块单独传入。
            CBUFFER_START(UnityPerMaterial)
            float4 _FogColor;
            float _BaseDensity;
            float _Falloff;
            float _GroundY;
            float _MaxDistance;
            float _DebugMode;
            float _SunScatteringStrength;
            CBUFFER_END

            // 顶点输入：只要顶点编号，不需要任何顶点数据
            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // ── 顶点着色器：生成覆盖全屏的大三角 ──────────────────────────────
            //
            // 【绘制流程】DrawProcedural 触发后 GPU 依次做：
            //   ① 决定用哪个 shader：从材质取出 Hidden/HeightFog/HeightFog，即本 Vert + Frag
            //   ② 看顶点数 3：Vert 被调用 3 次，每次自动传入 SV_VertexID = 0/1/2
            //      （★ 这是 C# 端"传"给 Vert 的唯一输入，顶点坐标不是 C# 给的）
            //   ③ 3 次 Vert 输出 → 图元装配成 1 个三角形
            //   ④ 光栅化 → 三角形覆盖屏幕的每个像素（屏幕外部分被裁掉）
            //   ⑤ 片元着色器对每个像素跑一次
            //   ⑥ Frag 返回值 → 写进颜色目标
            //
            // 【本函数做什么】根据顶点编号现算 NDC 位置和 UV：
            //   id=0 → (-1,-1) uv(0,0)  左下角
            //   id=1 → ( 3,-1) uv(2,0)  右边很远处
            //   id=2 → (-1, 3) uv(0,2)  上边很远处
            // 三个点连成的大三角盖满全屏，超出屏幕的部分由 GPU 自动裁剪。
            // 好处：不需要顶点缓冲、不需要索引缓冲。
            // 直接生成覆盖屏幕的三角形，不依赖Blit.hlsl的隐式缩放参数。
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // ═════════════════════════════════════════════════════════════════
            // 光学厚度 τ（Optical Depth）
            // ═════════════════════════════════════════════════════════════════
            //
            // 【物理模型】密度随高度指数衰减：
            //   ρ(h) = base · exp( -(h - groundY) / falloff )
            //
            // 【推导】沿视线走 s 米后高度 = camHeight + dirY·s，于是：
            //   τ = ∫₀^dist ρ(camHeight + dirY·s) ds
            //     = base · ∫₀^dist exp( -(camHeight + dirY·s)/falloff ) ds
            //
            //   记 E1 = -camHeight/falloff（起点），E2 = -(camHeight + dirY·dist)/falloff（终点），
            //   积分得：
            //     τ = base · falloff/dirY · ( exp(E1) - exp(E2) )
            //       = base · dist · exp(max(E1,E2)) · (1 - exp(-q)) / q
            //     其中 q = |E1 - E2|
            //
            // 【水平极限】dirY → 0 时 (1-exp(-q))/q → 1，故 τ → base · dist · exp(-camHeight/falloff)。
            //
            // 【数值稳定性：两个必须处理的问题】
            //   (a) 指数溢出
            //       相机深埋雾层下时 exp(E1)、exp(E2) 可能巨大，直接相减会溢出。
            //       解法：把较大的 exp 提为公因子，括号里变成 1 - exp(负) ∈ [0,1]，永不溢出。
            //       外面的大指数用 log 吸收：log τ = log(base) + log(dist) + max(E1,E2) + log(ratio)，
            //       最后统一 exp 一次并钳位到 log(80)（τ>80 视觉上已完全被雾吞没）。
            //   (b) 水平视线 0/0
            //       dirY → 0 时 (1-exp(-q))/q 是 0/0。
            //       解法：q < 0.01 时用泰勒展开 1 - q/2 + q²/6 代替。
            // ─────────────────────────────────────────────────────────────────
            // 保留原解析积分，用两个端点中较大的指数提取公因子，避免大指数相减。
            float OpticalDepth(float camHeight, float dirY, float dist)
            {
                if (_BaseDensity <= 0 || dist <= 0)
                    return 0;                // 密度为 0 或距离无效，无雾

                float falloff = max(_Falloff, 0.01);
                // 防止 falloff=0 导致除零

                // 视线起点/终点相对雾层的"归一化高度"的负值（取负是为了让 exp 的指数是负数，便于提取）
                float startExponent = -camHeight / falloff;
                float endExponent = -(camHeight + dirY * dist) / falloff;

                // q = |dirY * dist / falloff|，衡量"视线跨越了几个 falloff 高度"。
                // 若 q 很小，说明视线近似水平，需要走级数分支。
                float q = abs(dirY * dist / falloff);

                // (1 - exp(-q)) / q 的两种算法：
                //   - q 很小时用泰勒展开 1 - q/2 + q²/6，避免 0/0；
                //   - q 较大时直接用原式。
                // q接近零时使用(1-exp(-q))/q的级数极限，水平视线不会除零或丢失有效位。
                float ratio = q < 0.01 ? 1 - q * 0.5 + q * q / 6 : (1 - exp(-q)) / q;

                // 把整个 τ 拆成：
                //   τ = base * dist * exp(较大的那个指数) * ratio
                // 对 τ 取对数得到 logDepth（这样大指数不会直接 exp 溢出），
                // 最后再 exp 回来。max(startExponent, endExponent) 就是"较大的指数"。
                float logDepth = log(_BaseDensity) + log(dist) + max(startExponent, endExponent) + log(ratio);

                // 最后 exp 之前先钳位：
                //   log(80) ≈ 4.382，exp(80) 时透射率 exp(-80) 已远小于浮点颜色精度，
                //   再大也没视觉差异，索性截断，避免相机深埋雾层下方时指数溢出。
                // τ达到80时透射率已小于浮点颜色的有效精度；先限制对数，避免相机低于雾层时指数溢出。
                return exp(min(logDepth, 4.382026635));
            }

            // R2太阳散射新增：视线指向太阳时最亮；只增加雾色，不改变光学厚度和雾量。
            // 输入 viewDirection：从相机指向当前像素表面的归一化方向（对天空像素即相机视线方向）。
            // 输出：要额外叠加到雾色上的颜色量（未乘 fogAmount，乘 fogAmount 由 alpha 混合在 Frag 末尾自动完成）。
            float3 SunScattering(float3 viewDirection)
            {
                // mu = 视线方向与「指向太阳」方向的夹角余弦，范围 [-1, 1]。
                //   mu = 1  → 正对太阳看（前向散射最强）
                //   mu = 0  → 侧对太阳
                //   mu = -1 → 背对太阳（后向散射最弱）
                // clamp 是浮点误差保险：理论单位向量点积在 [-1,1]，但可能有 ±1 之外的微小溢出。
                // 固定g=0.6的Henyey-Greenstein形状，除以前向峰值后最大权重为1。
                // 两个方向分别是相机指向表面、雾中指向太阳，所以同向时mu=1。
                float mu = clamp(dot(viewDirection, _HeightFogSunDirection.xyz), -1.0, 1.0);

                // Henyey-Greenstein 相函数的核心部分，固定 g = 0.6（明显前向散射）。
                // 数学上 HG 的形状正比于 (1 + g² - 2gμ)^(-3/2)，
                // 代入 g = 0.6 得 (1.36 - 1.2μ)^(-3/2)。
                // 这里只算 (-1/2) 次方（rsqrt），后面再乘两次自己得到 (-3/2) 次方，
                // 因为 rsqrt 是硬件指令，比 pow(x, -1.5) 便宜很多。
                // max(..., 1e-4) 防止浮点误差让底数变成 0 或负数，rsqrt 会出 Inf/NaN。
                float inverseRoot = rsqrt(max(1.36 - 1.2 * mu, 1e-4));

                // 归一化后的相函数：把 rsqrt 的结果自乘两次 = (1.36 - 1.2μ)^(-3/2)，
                // 再乘固定常数 0.064，使 mu = 1（正对太阳）时 phase 恰好等于 1。
                // 各角度取值参考：
                // mu = 1  → (0.16)^(-3/2) = 15.625 → 0.064 * 15.625 = 1        （正对太阳，最强）
                // mu = 0  → (1.36)^(-3/2) ≈ 0.631 → 0.064 * 0.631 ≈ 0.040      （侧向，只剩约 4%）
                // mu = -1 → (2.56)^(-3/2) ≈ 0.244 → 0.064 * 0.244 ≈ 0.0156     （背对，只剩约 1.6%）
                // 所以 _SunScatteringStrength 的含义很直观：正对太阳方向时额外叠加多少倍太阳颜色。
                float phase = 0.064 * inverseRoot * inverseRoot * inverseRoot;

                // 最终散射色 = 太阳颜色(rgb，已含光强) × 总强度(_SunScatteringStrength) × 方向系数(phase)。
                // 没有可用太阳光时 C# 已经把 _HeightFogSunColor 和 _SunScatteringStrength 都清零，
                // 这里自然返回 0，不需要再做分支判断。
                // 注意：这里不乘 fogAmount —— 返回的只是「每单位雾贡献的散射颜色」，
                // Frag 末尾把它加进雾色后交给硬件 alpha 混合，混合时会自动乘 fogAmount，
                // 于是「雾越浓、散射进来的光越多」的物理直觉自然成立。
                return _HeightFogSunColor.rgb * (_SunScatteringStrength * phase);
            }

            // ── 片元着色器：对每个屏幕像素算雾 ──────────────────────
            half4 Frag(Varyings input) : SV_Target
            {
                int mode = (int)round(_DebugMode);

                // 诊断模式 1：纯红。用来确认这个 Pass 到底有没有在跑。
                if (mode == 1)
                    return half4(1, 0, 0, 1);

                // ── ① 采样深度 ─────────────────────────────────────
                // _HeightFogDepthScaleBias 处理"深度图与颜色图 UV 原点不一致"的情况，
                // 相当于 shader 版 flipUV：uv' = uv * (1,±1) + (0,0/1)。
                float2 uv = input.uv * _HeightFogDepthScaleBias.xy + _HeightFogDepthScaleBias.zw;
                float rawDepth = SAMPLE_TEXTURE2D_X(_HeightFogDepthTexture, sampler_PointClamp, uv).r;

                // 不同图形 API 的深度图约定不同，这里统一成 deviceDepth（NDC 深度），
                // 供后面的 ComputeWorldSpacePosition 正确重建世界坐标。
                //
                // UNITY_REVERSED_Z（D3D / Metal / Vulkan）：
                //   近处 = 1，远处 = 0，天空 = 0
                //   所以 rawDepth 本身就已经是 deviceDepth，直接使用即可。
                //
                // 否则（OpenGL）：
                //   近处 = 0，远处 = 1，天空 = 1
                //   但 OpenGL 的 NDC 深度范围是 [-1, 1]，
                //   而深度图采样值 rawDepth 是 [0, 1]，
                //   所以需要把 rawDepth 映射回 NDC：
                //   rawDepth=0 -> UNITY_NEAR_CLIP_VALUE(-1)
                //   rawDepth=1 -> 1
                #if UNITY_REVERSED_Z
                // 反转 Z 平台：深度接近 0 表示没有几何，即天空
                bool sky = rawDepth <= 1e-7;

                // 反转 Z 平台的 rawDepth 已经是 NDC 深度，直接用
                float deviceDepth = rawDepth;
                #else
                // 非反转 Z 平台（OpenGL）：深度接近 1 表示天空
                bool sky = rawDepth >= 1 - 1e-7;

                // 把 [0,1] 的 rawDepth 映射到 OpenGL 的 NDC 深度 [-1,1]
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif

                // ── ② 还原世界坐标 ─────────────────────────────────
                // cameraPosition：相机在世界里的位置（C# 从视图矩阵逆的第 4 列取出）
                // _HeightFogCameraPosition 是“每相机”的数据，不是“每帧”的数据。 一帧里多台相机各自用自己的位置，所以每次绘制前都要换成当前相机的值。相机移动只是“值会变”的一种情况，根本原因是相机不止一台。
                // surfacePosition：这个像素对应的表面在世界里的位置（用逆 VP 从 UV + 深度反算）
                // 有了这两个点，才能构成一条视线，才知道像素在世界里的高度。
                float3 cameraPosition = _HeightFogCameraPosition.xyz;
                float3 surfacePosition = ComputeWorldSpacePosition(uv, deviceDepth, _HeightFogInvViewProjection);

                // ── ③ 求视线方向和长度 ─────────────────────────────
                // delta           ：从相机指向表面的向量
                // surfaceDistance ：视线长度（米），max 防止后面除零
                // dirY            ：视线方向的 y 分量，归一化到 [-1,1]（上正下负，水平为 0）
                float3 delta = surfacePosition - cameraPosition;
                float surfaceDistance = max(length(delta), 1e-5);
                float dirY = delta.y / surfaceDistance;

                // ── ④ 决定积分距离 ─────────────────────────────────
                // 有几何体的像素：积到表面为止，但不超过 _MaxDistance；
                // 天空像素（sky=true）：深度是无穷远不可靠，改用 _MaxDistance 近似。
                // 没有几何的像素沿该世界方向积分有限距离；几何像素在表面或最大距离处停止。
                float maxDistance = max(_MaxDistance, 0);
                float dist = sky ? maxDistance : min(surfaceDistance, maxDistance);

                // ── ⑤ 算光学厚度和雾量 ─────────────────────────────
                // tau       ：沿视线累积的雾浓度（OpticalDepth 的解析积分结果）
                //             输入 = 相机相对雾层的高度、视线方向、积分距离
                // fogAmount ：把 tau 用 Beer-Lambert 转成 0~1 的遮蔽比例
                //             tau=0 清晰，tau 越大越浓，最终趋近 1
                float tau = OpticalDepth(cameraPosition.y - _GroundY, dirY, dist);
                float fogAmount = saturate(1 - exp(-tau));

                // 诊断模式 2：输出雾量灰度图，看雾在屏幕上哪里浓哪里淡
                if (mode == 2)
                    return half4(fogAmount.xxx, 1);

                // 诊断模式 3：把三个参数映射到 RGB，调参时确认值有没有传进来
                //   R = 衰减高度，G = 基础密度，B = 雾层高度
                if (mode == 3)
                    return half4(saturate(_Falloff / 10), saturate(_BaseDensity * 5), saturate((_GroundY + 10) / 20), 1);

                // ── ⑥ 正常输出 ────────────────────────────────────
                // 只返回「雾色 + 雾量」两样东西，不自己混合。
                // 硬件根据 Blend SrcAlpha OneMinusSrcAlpha 自动做：
                //   最终 = 雾色 × fogAmount + 原色 × (1 - fogAmount)
                // 原色由硬件直接从颜色目标里读，不需要 shader 自己采样。
                // R2太阳散射新增：继续使用同一个Pass及原有alpha混合。
                float3 fogColor = _FogColor.rgb + SunScattering(delta / surfaceDistance);
                return half4(fogColor, fogAmount);
            }
            ENDHLSL
        }
    }
}