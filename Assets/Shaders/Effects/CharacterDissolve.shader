// 颜色、投影与相机深度法线三个Pass共用消融裁剪。
Shader "DarkSouls/Effects/CharacterDissolve"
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

        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2

        // 运行时转换首领PBR盔甲、披风与武器时启用：保留原金属度、法线、环境遮蔽与二阶段披风烧损缺口，防止高金属黑铁甲退化为纯漫反射白膜。
        [HideInInspector] _UsePBRSurface ("Use PBR Surface", Float) = 0
        [HideInInspector] _HasNormalMap ("Has Normal Map", Float) = 0
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        [HideInInspector] _HasMetallicMap ("Has Metallic Map", Float) = 0
        [HideInInspector] _UseWeaponORM ("Use Weapon ORM", Float) = 0
        _MetallicGlossMap ("Metallic Smoothness Map", 2D) = "white" {}
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        [HideInInspector] _HasOcclusionMap ("Has Occlusion Map", Float) = 0
        _OcclusionMap ("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 1
        [HideInInspector] _UseClothBurn ("Use Cloth Burn", Float) = 0
        [NoScaleOffset] _ClothWearMap ("Cloth Wear Map", 2D) = "black" {}
        [NoScaleOffset] _EmberGrain ("Ember Grain", 2D) = "gray" {}
        [HideInInspector] _ClothBurnProgress ("Cloth Burn Progress", Float) = 0
    }

    // ============================================================
    // 坐标系与矩阵导读（三个 Pass 共用）
    //
    // 顶点变换链（和你图里一致）：
    //   Object Space  → 模型自身局部坐标
    //     ↓ UNITY_MATRIX_M（模型矩阵）
    //   World Space   → 场景公共坐标
    //     ↓ UNITY_MATRIX_V（视图矩阵）
    //   View Space    → 相机/光源在原点
    //     ↓ UNITY_MATRIX_P（投影矩阵）
    //   Clip Space    → 裁剪空间，GPU 拿去光栅化、自动写深度
    //
    // 函数是这条链的"合并写法"：
    //   TransformObjectToWorld   = M
    //   TransformWorldToHClip    = V × P   （即 UNITY_MATRIX_VP）
    //   TransformObjectToHClip   = P × V × M（列向量写法，实际先M、再V、最后P）
    //
    // 关键：UNITY_MATRIX_VP 里的 V、P 是"谁的"？
    //   由 URP 在 CPU 端按 LightMode 调度决定，执行前设好：
    //     UniversalForwardOnly → 相机 VP  → 画颜色
    //     DepthNormalsOnly     → 相机 VP  → 填相机深度/法线
    //     ShadowCaster         → 光源 VP  → 填阴影贴图
    //   着色器里看不到任何 if 判断，因为矩阵在 Pass 外就换好了。
    //   同一个 TransformWorldToHClip，在不同 Pass 下结果不同，
    //   区别不在函数，而在执行时绑的是相机 VP 还是光源 VP。
    // ============================================================
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NoiseMap);
        SAMPLER(sampler_NoiseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap);
        SAMPLER(sampler_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);
        SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_ClothWearMap);
        TEXTURE2D(_EmberGrain);
        SAMPLER(sampler_EmberGrain);

        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        float4 _BaseMap_ST;
        float4 _NoiseMap_ST;
        float _DissolveAmount;

        float _EdgeWidth;
        half4 _HotColor;
        half4 _EdgeColor;
        float _EdgeIntensity;

        float _CharWidth;
        float _CharStrength;
        float _FlickerStrength;
        float _FlickerSpeed;
        float _Cutoff;

        float _UsePBRSurface;
        float _HasNormalMap;
        float _BumpScale;
        float _HasMetallicMap;
        float _UseWeaponORM;
        float _Metallic;
        float _Smoothness;
        float _HasOcclusionMap;
        float _OcclusionStrength;
        float _UseClothBurn;
        float _ClothBurnProgress;
        CBUFFER_END

        float ApplyDissolveClip(float2 baseUV, float2 noiseUV)
        {
            // 开启镂空阈值时先裁掉披风破边与锁甲空隙的透明像素，默认_Cutoff为0时不影响普通不透明角色。
            if (_Cutoff > 0.001)
            {
                half baseAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV).a * _BaseColor.a;
                clip(baseAlpha - _Cutoff);
            }
            // 二阶段披风与肩部斗篷已烧出的破孔在切换至消融材质时继续按同一遮罩裁剪，避免消融前破洞突然闭合。
            if (_UseClothBurn > 0.5)
            {
                half wear = SAMPLE_TEXTURE2D(_ClothWearMap, sampler_BaseMap, baseUV).r;
                half wearDetail = SAMPLE_TEXTURE2D(_EmberGrain, sampler_EmberGrain, baseUV * 14.0).g;
                clip(lerp(1.13, 0.59, _ClothBurnProgress) - wear * (0.78 + 0.31 * wearDetail));
            }
            float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV).r;
            float threshold = lerp(-0.01, 1.01, _DissolveAmount);
            float dissolveDistance = noise - threshold;
            clip(dissolveDistance);
            return dissolveDistance;
        }
        ENDHLSL

        // ============================================================
        // Pass 1：主渲染（Forward）
        // 从相机视角画最终颜色：消融裁剪、余烬边缘、受光与阴影。
        //
        // 这个 Pass 干什么：
        //   唯一真正"画颜色"的 Pass。屏幕上最终看到的明暗、消融缺口、
        //   缺口边缘的余烬发光，都是它算出来的。
        //
        // 为什么叫 ForwardOnly：
        //   走 URP 的前向渲染路径，当前主光照和阴影在这里计算。
        //   不做 Deferred，避免和后面的深度/法线 Pass 混淆。
        //
        // 消融的三件事都在这里定：
        //   ① ApplyDissolveClip 决定哪里消失（和后面两个 Pass 共用同一套规则）
        //   ② dissolveDistance 决定边缘余烬的宽度和渐变
        //   ③ burnActive 决定"还没开始烧时"不出现任何发光
        //   后面 ShadowCaster 和 DepthNormalsOnly 只负责"同步消失"，
        //   不参与颜色，所以视觉规则只此一份。
        // ============================================================
        Pass
        {
            Name "ShadowDissolveForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 baseUV : TEXCOORD0;
                float2 noiseUV : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 positionWSAndFog : TEXCOORD3;
                half4 tangentWS : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWSAndFog = float4(positionWS, ComputeFogFactor(output.positionHCS.z));
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float dissolveDistance = ApplyDissolveClip(input.baseUV, input.noiseUV);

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

                float3 positionWS = input.positionWSAndFog.xyz;
                float3 normalWS = normalize(input.normalWS);

                // 运行时转换PBR盔甲、披风与武器时走URP标准PBR金属反射与高光计算，使高金属度黑铁盔甲保持深沉黑铁质感而非漫反射白膜。
                if (_UsePBRSurface > 0.5)
                {
                    if (_HasNormalMap > 0.5)
                    {
                        float3 tangentWS = SafeNormalize(float3(input.tangentWS.xyz));
                        float3 bitangentWS = cross(normalWS, tangentWS) * input.tangentWS.w;
                        half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.baseUV), _BumpScale);
                        normalWS = SafeNormalize(float3(TransformTangentToWorld(normalTS, half3x3(tangentWS, bitangentWS, normalWS))));
                    }
                    normalWS = IS_FRONT_VFACE(facing, normalWS, -normalWS);

                    half metallic = _Metallic;
                    half smoothness = _Smoothness;
                    half occlusion = 1.0;

                    if (_UseWeaponORM > 0.5)
                    {
                        half4 orm = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.baseUV);
                        occlusion = lerp(1.0, orm.r, _OcclusionStrength);
                        smoothness = saturate(1.0 - orm.g);
                        metallic = _Metallic > 0.5 ? 1.0 : orm.b;
                    }
                    else
                    {
                        if (_HasMetallicMap > 0.5)
                        {
                            half4 metalGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.baseUV);
                            metallic = metalGloss.r;
                            smoothness = metalGloss.a * _Smoothness;
                        }
                        if (_HasOcclusionMap > 0.5)
                        {
                            half ao = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.baseUV).g;
                            occlusion = lerp(1.0, ao, _OcclusionStrength);
                        }
                    }

                    smoothness *= (1.0 - 0.65 * charMask);

                    InputData pbrInput = (InputData)0;
                    pbrInput.positionWS = positionWS;
                    pbrInput.positionCS = input.positionHCS;
                    pbrInput.normalWS = normalWS;
                    pbrInput.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
                    pbrInput.shadowCoord = TransformWorldToShadowCoord(positionWS);
                    pbrInput.bakedGI = SampleSH(normalWS);
                    pbrInput.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionHCS);
                    pbrInput.shadowMask = half4(1.0, 1.0, 1.0, 1.0);

                    SurfaceData pbrSurface = (SurfaceData)0;
                    pbrSurface.albedo = charredBase;
                    pbrSurface.metallic = metallic;
                    pbrSurface.specular = half3(0.0, 0.0, 0.0);
                    pbrSurface.smoothness = smoothness;
                    pbrSurface.normalTS = half3(0.0, 0.0, 1.0);
                    pbrSurface.emission = emission;
                    pbrSurface.occlusion = occlusion;
                    pbrSurface.alpha = 1.0;

                    half4 pbrColor = UniversalFragmentPBR(pbrInput, pbrSurface);
                    pbrColor.rgb = MixFog(pbrColor.rgb, input.positionWSAndFog.w);
                    return half4(pbrColor.rgb, 1.0);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);

                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));

                // 同时计入球谐环境光与室内点光源（如主教堂烛台暖光），避免角色在屋顶阴影下切换到消融材质时底色骤暗。
                half3 totalLight = SampleSH(normalWS) +
                    mainLight.color * (NdotL * mainLight.distanceAttenuation * mainLight.shadowAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalWS = normalWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionHCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, positionWS);
                    half addNdotL = saturate(dot(normalWS, addLight.direction));
                    totalLight += addLight.color * (addNdotL * addLight.distanceAttenuation * addLight.shadowAttenuation);
                LIGHT_LOOP_END
                #endif

                half3 litBase = charredBase * totalLight;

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
        // 矩阵来源：本 Pass 由 URP 在画阴影贴图时调度。
        //   ShadowVert 里用的是 TransformWorldToHClip（World → Clip），
        //   它内部只乘 UNITY_MATRIX_VP，而这个 VP 被 URP 换成了【光源】的。
        //   所以输出的是"光源裁剪空间"，不是相机裁剪空间。
        //   （注意：本函数不含 UNITY_MATRIX_M，因为输入已经是 positionWS）
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask  0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            float3 _LightDirection;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct ShadowVaryings
            {
                float4 positionHCS : SV_POSITION;
                float2 baseUV : TEXCOORD0;
                float2 noiseUV : TEXCOORD1;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                float3 biasedPositionWS = ApplyShadowBias(positionWS, normalWS, _LightDirection);

                output.positionHCS = TransformWorldToHClip(biasedPositionWS);

                output.positionHCS = ApplyShadowClamping(output.positionHCS);

                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                ApplyDissolveClip(input.baseUV, input.noiseUV);

                return 0;
            }
            ENDHLSL
        }

        // ============================================================
        // 当前SSAO需要相机深度和法线，URP在颜色绘制前选择这个Pass。
        //
        // 本 Pass 干什么：站在【相机】的位置，把每个像素的深度和法线填进两张共享表。
        //   - 深度 → 深度缓冲（雾、软粒子、景深、SSR 等都读它）
        //   - 法线 → 法线纹理（SSAO、Decal 等读它）
        //
        // 和 ShadowCaster 的区别：
        //   - ShadowCaster 站在【灯】的位置，用光源矩阵，填阴影贴图。
        //   - 本 Pass 站在【相机】的位置，用相机矩阵，填相机深度/法线。
        //     所以这里绝不能出现 ApplyShadowBias、_LightDirection 等光源侧的东西。
        //
        // 为什么要复用消融：主画面 clip 掉的像素，本 Pass 也必须 clip 掉，
        //   否则深度/法线里会留下"幽灵"，SSAO 等效果会在空气里画脏东西。
        //   消融用的噪声图、平铺偏移、阈值必须和主 Pass 完全一致，否则边界会闪。
        //
        // 关于深度为什么不用 return（最容易误解的一点）：
        //   - 顶点输出 positionHCS 带 SV_POSITION（System Value，系统语义）。
        //   - GPU 光栅化时根据它【自动】算深度并写进深度缓冲，不经过片元着色器的 return。
        //   - 片元着色器的 return 只走"颜色/法线"这一条通道，所以这里只返回法线。
        //   - 深度不走 return 不是漏了，是这条通道本来就不存在。
        // ============================================================
        // 矩阵来源：本 Pass 由 URP 在颜色绘制前调度。
        //   DepthNormalsVert 里用的是 TransformObjectToHClip（Object → Clip），
        //   它内部先用 UNITY_MATRIX_M，再用 UNITY_MATRIX_VP（矩阵乘积为VP × M）：
        //     - UNITY_MATRIX_M   = 普通模型矩阵（和主 Pass 一致）
        //     - UNITY_MATRIX_VP  = 被 URP 换成了【相机】的 VP
        //   所以输出的是"相机裁剪空间"。
        //   和 ShadowCaster 相反：那边是 World→Clip 只用光源 VP，
        //   这边是 Object→Clip，除了相机 VP 还要乘模型矩阵 M。
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            struct DepthNormalsAttributes
            {
                /// <summary>网格的模型空间顶点位置，用于生成相机深度。</summary>
                float4 positionOS : POSITION;
                /// <summary>网格的模型空间法线，用于写入世界空间法线。</summary>
                float3 normalOS : NORMAL;
                /// <summary>网格第一组UV，继续使用原有消融噪声坐标。</summary>
                float2 uv : TEXCOORD0;
            };

            struct DepthNormalsVaryings
            {
                /// <summary>相机裁剪空间位置，GPU据此完成光栅化和深度写入。</summary>
                float4 positionHCS : SV_POSITION;
                /// <summary>主贴图UV，用于在开启镂空时同步裁剪深度法线。</summary>
                float2 baseUV : TEXCOORD0;
                /// <summary>使用相同材质平铺和偏移的噪声UV。</summary>
                float2 noiseUV : TEXCOORD1;
                /// <summary>插值到片元阶段后重新归一化的世界空间法线。</summary>
                float3 normalWS : TEXCOORD2;
            };

            DepthNormalsVaryings DepthNormalsVert(DepthNormalsAttributes input)
            {
                DepthNormalsVaryings output;
                // 用相机矩阵算位置（不是光源矩阵，别混入ShadowBias）
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
                // 噪声UV，参数必须和主Pass一致，否则消融边界对不上
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                // 法线转世界空间，供SSAO判断面朝向
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(DepthNormalsVaryings input) : SV_Target
            {
                // 先裁剪，消失的像素不写深度也不写法线，和主画面保持同步
                ApplyDissolveClip(input.baseUV, input.noiseUV);
                // 返回法线（Forward+存带符号值，不映射0~1）；深度由GPU自动写，不用返回
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}