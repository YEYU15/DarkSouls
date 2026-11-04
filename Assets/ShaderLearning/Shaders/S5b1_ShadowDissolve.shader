// S5b1练习：在S5a主光照上接收阴影，并让投射阴影与表面使用相同的消融裁剪。
//
// ============================================================
// 两个 Pass 的调用顺序（一帧内）：
//
// 【第1阶段】渲染阴影贴图（先）
//     遍历场景里所有需要投影的物体
//     对每个物体，调用它的 ShadowCaster Pass
//         → 从光源视角写深度进阴影贴图
//     整个场景跑完，阴影贴图准备好
//
// 【第2阶段】渲染相机颜色（后）
//     遍历相机能看到的物体
//     对每个物体，调用它的 Forward Pass
//         → 查阴影贴图，算 shadowAttenuation，画颜色到屏幕
//
// 注意：
//     不是"一个物体两个 Pass 连续跑"，
//     而是"整个场景先过 ShadowCaster 阶段，再过 Forward 阶段"。
//
//     顺序不能反：Forward 要读阴影贴图，必须等 ShadowCaster 先画完。
//
// URP 靠 LightMode 标签选择每个阶段用哪个 Pass：
//     LightMode = ShadowCaster          → 画阴影贴图时用
//     LightMode = UniversalForwardOnly  → 画相机颜色时用
//
// 两个 Pass 都调用同一个 ApplyDissolveClip，
// 所以表面缺口和地面影子同步消失。
// ============================================================
Shader "DarkSouls/Learning/S5b1_ShadowDissolve"
{
    Properties
    {
        [MainTexture]
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) =  (1, 1, 1, 1)
        _NoiseMap ("Noise Map", 2D) = "gray" {}
        _DissolveAmount ("Dissolve Amount", Range(0, 1)) = 0

        _EdgeWidth ("Edge Width", Range(0.001, 0.2)) = 0.06

        _HotColor ("Hot Color", Color) =  (1, 0.8, 0.3, 1)

        _EdgeColor ("Ember Color", Color) =  (1, 0.12, 0.015, 1)

        _EdgeIntensity ("Edge Intensity", Range(0, 8)) = 3

        _CharWidth ("Char Width", Range(0.001, 0.2)) = 0.08

        _CharStrength ("Char Strength", Range(0, 1)) = 0.85

        _FlickerStrength ("Flicker Strength", Range(0, 1)) = 0.25

        _FlickerSpeed ("Flicker Speed", Range(0, 10)) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        // ============================================================
        // S5b1新增：HLSLINCLUDE = 两个 Pass 共用的声明和函数。
        // 注意：它不是运行时先执行一次，而是编译时把这里的内容复制到下面每个 Pass 里。
        // 为什么需要：现在有两个 Pass（颜色 + 阴影），它们必须用同一套噪声、同一套 clip 规则。
        // 写一遍在这里，两个 Pass 自动都有，改参数只改一处，不会漏。
        // ============================================================
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NoiseMap);
        SAMPLER(sampler_NoiseMap);

        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        float4 _BaseMap_ST;
        /// <summary>两个Pass共用的噪声贴图平铺与偏移。</summary>
        float4 _NoiseMap_ST;
        /// <summary>两个Pass共用的消融进度，0保留完整表面，1完全裁掉。</summary>
        float _DissolveAmount;

        float _EdgeWidth;
        half4 _HotColor;
        half4 _EdgeColor;
        float _EdgeIntensity;

        float _CharWidth;
        float _CharStrength;
        float _FlickerStrength;
        float _FlickerSpeed;
        CBUFFER_END

        // ============================================================
        // S5b1新增：消融裁剪的共用函数。
        //
        // 做的事：
        //   1. 按 noiseUV 采样噪声
        //   2. 用 _DissolveAmount 算阈值
        //   3. dissolveDistance = 噪声 - 阈值
        //   4. clip：dissolveDistance < 0 → 丢弃这个片元
        //   5. 返回差值，给颜色 Pass 继续算焦化和余烬
        //
        // 为什么抽成函数：
        //   颜色 Pass 和阴影 Pass 都要用完全相同的噪声和裁剪规则。
        //   如果各写各的，改一个参数要改两处，容易漏，导致"表面缺了影子没缺"。
        //   写成一个函数，两个 Pass 都调它，规则天然一致。
        //
        // 颜色 Pass：被 clip 掉的片元不画颜色
        // 阴影 Pass：被 clip 掉的片元不写阴影深度
        //   → 表面缺一块，影子也缺同一块 → 同步消失
        // ============================================================
        float ApplyDissolveClip(float2 noiseUV)
        {
            float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV).r;
            float threshold = lerp(-0.01, 1.01, _DissolveAmount);
            float dissolveDistance = noise - threshold;
            clip(dissolveDistance);
            return dissolveDistance;
        }
        ENDHLSL

        // ============================================================
        // Pass 1：颜色 Pass（相机看到的画面）
        // 从相机视角画，输出颜色到屏幕。
        // ============================================================
        Pass
        {
            Name "ShadowDissolveForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            // S5b1新增：颜色Pass需要阴影变体。
            // 这些 #pragma 不是"接收参数"，而是让Shader编译出多个阴影配置的版本：
            //   _MAIN_LIGHT_SHADOWS          → 普通阴影
            //   _MAIN_LIGHT_SHADOWS_CASCADE  → 级联阴影（当前PC管线用的是这个）
            //   _SHADOWS_SOFT_*              → 软阴影的低/中/高质量
            // 运行时 URP 根据项目设置挑一个已经编译好的变体来用。
            // 如果去掉这些，项目用对应阴影配置时会找不到变体，阴影不生效。
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 baseUV : TEXCOORD0;
                float2 noiseUV : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                /// <summary>S5b1新增：世界空间位置。片元阶段用它去阴影贴图里查"这个点有没有被挡住"。</summary>
                float3 positionWS : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // S5b1新增：把顶点位置变到世界空间。
                // 阴影贴图是从光源视角拍的，要查它，必须知道这个点在世界的哪里。
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // S5b1新增：调共用裁剪函数，返回dissolveDistance给后面算焦化和余烬。
                float dissolveDistance = ApplyDissolveClip(input.noiseUV);

                float t = saturate(dissolveDistance / _EdgeWidth);

                float burnActive = smoothstep(0.0, 0.04, _DissolveAmount);

                float heat = 1.0 - smoothstep(0.0, 1.0, t);

                half3 heatColor = lerp(_HotColor.rgb, _EdgeColor.rgb, smoothstep(0.0, 0.7, t));

                float charMask = (1.0 - smoothstep(_EdgeWidth, _EdgeWidth + _CharWidth, dissolveDistance)) * burnActive;

                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV).rgb * _BaseColor.rgb;
                half3 charredBase = baseColor * (1.0 - _CharStrength * charMask);

                float detail = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV * 3.0).r;

                float pulse = 0.5 + 0.5 * sin(_Time.y * _FlickerSpeed + detail * 6.2831853);

                float flicker = lerp(1.0, lerp(0.55, 1.0, pulse), _FlickerStrength);

                half3 emission = heatColor * (_EdgeIntensity * heat * flicker * burnActive);

                float3 normalWS = normalize(input.normalWS);

                // S5b1新增：接收阴影的第一步——算"这个点在阴影贴图上的哪个像素、离光源多远"。
                // TransformWorldToShadowCoord 用光源的视图投影矩阵，把世界位置换算成阴影贴图坐标。
                // 如果是级联阴影，URP会按当前位置自动选择合适的级联。
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);

                // S5b1新增：GetMainLight 传了 shadowCoord 后，内部会去阴影贴图里比对深度：
                //   照片上的深度 ≈ 我的深度 → 没被挡 → shadowAttenuation = 1
                //   照片上的深度 <  我的深度 → 前面有东西挡着 → shadowAttenuation = 0
                // 不传 shadowCoord 时 shadowAttenuation 默认是 1，等于没查阴影。
                Light mainLight = GetMainLight(shadowCoord);

                // ponytail: 本练习固定在阴影距离内，暂不计算距离淡出；适配正式角色时再接入。
                half NdotL = saturate(dot(normalWS, mainLight.direction));

                // S5b1新增：多乘了一个 shadowAttenuation。
                // 现在受光底色 = 焦化原图 × 灯光 × 朝向 × 距离 × 阴影
                // 被挡住时 shadowAttenuation = 0 → litBase = 0 → 表面变暗。
                half3 litBase = charredBase * mainLight.color * (NdotL * mainLight.distanceAttenuation * mainLight.shadowAttenuation);

                // S5b1新增：emission 不乘 shadowAttenuation。
                // 余烬是自发光，影子挡的是外部光，挡不住它自己烧红的光。
                // 所以球体进入阴影时：表面暗了，但缺口处的余烬照样亮。
                return half4(litBase + emission, 1.0);
            }
            ENDHLSL
        }

        // ============================================================
        // Pass 2：ShadowCaster（投射阴影）
        // 从光源视角画，只写深度，不写颜色。
        // URP 画阴影贴图时选这个 Pass，不会调用上面的 vert/frag。
        //
        // 为什么需要这个 Pass：
        //   阴影不是主 Pass 画的，是另一个 Pass 从光源视角拍一张"深度照片"（阴影贴图）。
        //   没有这个 Pass，球体在阴影贴图里不存在，地面上就没有它的影子。
        //
        // 为什么这里也要 clip：
        //   如果这里不裁剪，表面缺了一块，影子还是完整的球 → 一眼假。
        //   所以这里调同一个 ApplyDissolveClip，保证缺口和影子同步消失。
        // ============================================================
        Pass
        {
            Name "ShadowCaster"
            // URP 画阴影贴图时，会去找带 LightMode = ShadowCaster 标签的 Pass。
            Tags { "LightMode" = "ShadowCaster" }
            // 把深度写入深度缓冲区。
            ZWrite On
            // 深度测试规则，当前片元深度 <= 深度缓冲区已有值 → 通过，写入
            ZTest LEqual
            // 不写颜色，阴影贴图只需要深度
            ColorMask  0
            // 剔除背面，只画朝向观察者的面，背对观察者的面不画
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            /// <summary>URP绘制阴影前提供的、从表面指向投影光源的世界空间方向。</summary>
            float3 _LightDirection;

            // ponytail: 本课只投射方向光阴影；支持点光和聚光时再加入_LightPosition与对应变体。
            struct ShadowAttributes
            {
                /// <summary>网格中的模型空间顶点位置。</summary>
                float4 positionOS : POSITION;
                /// <summary>网格中的模型空间法线，用来计算阴影偏移。</summary>
                float3 normalOS : NORMAL;
                /// <summary>网格第一组UV，和颜色Pass读取同一组数据。</summary>
                float2 uv : TEXCOORD0;
            };

            struct ShadowVaryings
            {
                /// <summary>从当前光源观察的裁剪空间位置，用于写入阴影深度。</summary>
                float4 positionHCS : SV_POSITION;
                /// <summary>按相同材质平铺和偏移计算的噪声UV。</summary>
                float2 noiseUV : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // S5b1新增：沿光照方向和法线做小偏移。
                // 目的：防止表面自己挡自己产生条纹（shadow acne，阴影贴图精度不够时常见）。
                float3 biasedPositionWS = ApplyShadowBias(positionWS, normalWS, _LightDirection);

                // S5b1新增：注意这里 TransformWorldToHClip 用的是"光源的视图投影矩阵"，不是相机的。
                // 阴影绘制期间，URP临时把矩阵切到光源视角，所以同一个函数在这里表示"从光源看"。
                output.positionHCS = TransformWorldToHClip(biasedPositionWS);

                // S5b1：与 URP 原生 ShadowCaster 保持一致，对裁剪空间深度做近裁剪钳制，
                // 避免 ShadowBias 推顶点越过近裁剪面时产生的阴影闪烁/丢失。
                output.positionHCS = ApplyShadowClamping(output.positionHCS);

                // 噪声UV和颜色Pass用同样的 TRANSFORM_TEX，保证两个Pass采样位置一致。
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                // S5b1新增：调同一个裁剪函数。
                // 被 clip 掉的片元不写深度 → 阴影贴图里这个位置是空的 → 地面影子缺一块。
                ApplyDissolveClip(input.noiseUV);

                // ColorMask 0 已关闭颜色写入，返回值无所谓。
                // 没被 clip 的片元会继续走深度写入，写进阴影贴图。
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback Off
}