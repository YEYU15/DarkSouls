Shader "DarkSouls/Environment/AshWeatheredRuinMasonry"
{
    Properties
    {
        _BaseMap ("建筑主石材漫反射贴图", 2D) = "gray" {}
        _BumpMap ("建筑主石材法线贴图", 2D) = "bump" {}
        _DamagedMap ("世界空间剥落破损石砌贴图", 2D) = "gray" {}
        _DamagedNormalMap ("世界空间剥落破损法线贴图", 2D) = "bump" {}
        _CrackNormalMap ("高频风化裂纹细节法线贴图", 2D) = "bump" {}
        _MossMap ("墙根与崩塌断口荒苔贴图", 2D) = "white" {}

        _StoneShadowColor ("深砖缝与剥落凹槽炭灰色", Color) = (0.10, 0.11, 0.125, 1.0)
        _StoneMidColor ("风化冷灰条石主色调", Color) = (0.35, 0.37, 0.395, 1.0)
        _StoneHighlightColor ("受光风化浅冷灰石棱色调", Color) = (0.51, 0.525, 0.535, 1.0)
        _DampBaseColor ("墙根返潮黑苔水渍色调", Color) = (0.085, 0.105, 0.09, 1.0)
        _SootStainColor ("烟熏斑驳与雨水流挂乌垢色调", Color) = (0.115, 0.12, 0.128, 1.0)
        _LichenAshColor ("风蚀苍白灰烬地衣斑色调", Color) = (0.56, 0.57, 0.55, 1.0)

        _BaseUVScale ("主贴图UV缩放倍率", Float) = 1.0
        _WorldDamageScale ("世界空间破损石纹密度", Float) = 0.28
        _GroundRefY ("墙根返潮基准地面高程", Float) = 0.0
        _DampHeight ("墙根返潮向上渗透高度", Float) = 2.45
        _WeatheringIntensity ("整体风化做旧强度", Range(0.0, 2.0)) = 1.28
        _SpallBlend ("表皮剥落破损混合度", Range(0.0, 1.0)) = 0.46
        _BumpStrength ("石雕与裂纹法线强度", Range(0.2, 2.5)) = 1.35
        _Smoothness ("干燥风化石面光滑度", Range(0.0, 0.5)) = 0.11
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_DamagedMap);       SAMPLER(sampler_DamagedMap);
            TEXTURE2D(_DamagedNormalMap); SAMPLER(sampler_DamagedNormalMap);
            TEXTURE2D(_CrackNormalMap);   SAMPLER(sampler_CrackNormalMap);
            TEXTURE2D(_MossMap);          SAMPLER(sampler_MossMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _StoneShadowColor;
                float4 _StoneMidColor;
                float4 _StoneHighlightColor;
                float4 _DampBaseColor;
                float4 _SootStainColor;
                float4 _LichenAshColor;
                float _BaseUVScale;
                float _WorldDamageScale;
                float _GroundRefY;
                float _DampHeight;
                float _WeatheringIntensity;
                float _SpallBlend;
                float _BumpStrength;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
                float4 vertColor   : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
            };

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash12(i), Hash12(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash12(i + float2(0.0, 1.0)), Hash12(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            float Fbm2D(float2 p)
            {
                float v = 0.0;
                v += 0.55 * Noise2D(p);
                v += 0.30 * Noise2D(p * 2.13 + float2(3.7, 1.9));
                v += 0.15 * Noise2D(p * 4.41 + float2(8.3, 5.1));
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = nrmInputs.normalWS;
                real sign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = float4(nrmInputs.tangentWS.xyz, sign);
                output.uv = input.uv * _BaseUVScale;
                output.vertColor = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 posWS = input.positionWS;
                float3 geomN = normalize(input.normalWS);
                float tangLenSq = dot(input.tangentWS.xyz, input.tangentWS.xyz);
                float3 fallbackT = normalize(abs(geomN.y) < 0.9 ? cross(float3(0.0, 1.0, 0.0), geomN) : cross(float3(1.0, 0.0, 0.0), geomN));
                float3 tangWS = tangLenSq > 1e-6 ? (input.tangentWS.xyz * rsqrt(tangLenSq)) : fallbackT;
                float tSign = abs(input.tangentWS.w) > 0.1 ? input.tangentWS.w : 1.0;
                float3 bitangWS = cross(geomN, tangWS) * tSign;

                // 1. 提取原构件漫反射贴图的砖缝与浮雕结构，将过强的单砖黑白跳色温和收敛至统一石质灰阶，彻底消除黑白迷彩花砖与纯黑盲龛死影
                float3 rawBase = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                float rawLum = dot(rawBase, float3(0.299, 0.587, 0.114));
                float normBaseLum = lerp(0.24, 0.68, smoothstep(0.03, 0.72, rawLum));

                // 2. 世界空间三平面采样剥落破损砖石与高频风化裂纹，统一不同素材包的石质颗粒尺度
                float3 absN = pow(abs(geomN), 4.0);
                absN /= max(absN.x + absN.y + absN.z, 1e-4);

                float2 wuvX = float2(posWS.z, posWS.y) * _WorldDamageScale;
                float2 wuvY = posWS.xz * _WorldDamageScale;
                float2 wuvZ = float2(posWS.x, posWS.y) * _WorldDamageScale;

                float3 dmgCol = SAMPLE_TEXTURE2D(_DamagedMap, sampler_DamagedMap, wuvX).rgb * absN.x
                              + SAMPLE_TEXTURE2D(_DamagedMap, sampler_DamagedMap, wuvY).rgb * absN.y
                              + SAMPLE_TEXTURE2D(_DamagedMap, sampler_DamagedMap, wuvZ).rgb * absN.z;
                float dmgLum = lerp(0.22, 0.64, smoothstep(0.05, 0.75, dot(dmgCol, float3(0.299, 0.587, 0.114))));

                // 世界空间大尺度低频剥落过渡，让破损石纹自然融入砌体
                float horizCoord = posWS.x * 0.78 + posWS.z * 0.78;
                float spallNoise = Fbm2D(float2(horizCoord * 0.11, posWS.y * 0.13));
                float spallPatch = smoothstep(0.38, 0.76, spallNoise) * _SpallBlend;

                float unifiedLum = lerp(normBaseLum, lerp(normBaseLum, dmgLum, 0.52), spallPatch);
                float mortarCavity = smoothstep(0.32, 0.24, unifiedLum);

                // 三段冷灰风化石材色谱映射：砖缝冷炭灰 -> 冷中灰风化主体 -> 柔和风蚀受光面
                float3 stoneAlbedo = lerp(_StoneShadowColor.rgb, _StoneMidColor.rgb, smoothstep(0.24, 0.48, unifiedLum));
                stoneAlbedo = lerp(stoneAlbedo, _StoneHighlightColor.rgb, smoothstep(0.50, 0.68, unifiedLum));

                // 3. 真实古建筑结构化做旧风化层（逐块微色差 + 贯通竖向雨水流挂污痕 + 墙根潮湿黑苔 + 顶部崩塌断口腐殖黑垢）
                float wInt = _WeatheringIntensity;

                // (a) 错缝条石轻微自然年代色差（控制在±5%以内，杜绝黑白跳格）与大尺度沧桑烟熏云翳
                float rowIdx = floor(posWS.y * 2.85);
                float colIdx = floor(horizCoord * 1.32 + fmod(abs(rowIdx), 2.0) * 0.5);
                float blockVar = Hash12(float2(colIdx * 1.13, rowIdx * 0.89));
                stoneAlbedo *= lerp(0.95, 1.05, blockVar);

                float macroAge = Fbm2D(float2((posWS.x - posWS.z) * 0.075, posWS.y * 0.085 + 2.3));
                float sootMask = smoothstep(0.42, 0.82, macroAge) * saturate(0.48 * wInt);
                stoneAlbedo = lerp(stoneAlbedo, _SootStainColor.rgb, sootMask);

                // (b) 细长连续竖向雨水烟垢流挂痕（极低垂直频率0.045确保形成自上而下的真实竖条水渍，绝不结成圆斑！）
                float verticalWallMask = saturate(1.0 - abs(geomN.y) * 1.25);
                float dripColumns = Noise2D(float2(horizCoord * 2.65, posWS.y * 0.042))
                                  * Noise2D(float2(horizCoord * 6.20 + 2.1, posWS.y * 0.065));
                float dripZone = smoothstep(0.35, 0.75, Noise2D(float2(horizCoord * 0.18, 1.7)));
                float rainStreak = smoothstep(0.24, 0.58, dripColumns) * dripZone * verticalWallMask * saturate(0.62 * wInt);
                stoneAlbedo = lerp(stoneAlbedo, _SootStainColor.rgb * 0.78, rainStreak);

                // (c) 墙根强烈返潮水渍与深暗青苔（底部0..2.3m明显压暗泛潮，体现古老废墟长年浸泡雨水与泥苔的做旧层次）
                float dampWave = (Noise2D(float2(horizCoord * 0.28, 6.1)) - 0.5) * 0.95;
                float hAboveFloor = (posWS.y - _GroundRefY) + dampWave;
                float dampMask = (1.0 - smoothstep(0.05, max(0.5, _DampHeight), hAboveFloor)) * saturate(0.95 * wInt);
                float lowMossBand = (1.0 - smoothstep(0.0, max(0.4, _DampHeight * 0.58), hAboveFloor));
                float3 mossTex = SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, posWS.xz * 0.55 + float2(posWS.y * 0.35, 0.0)).rgb;
                float mossPatch = smoothstep(0.36, 0.68, Fbm2D(float2(horizCoord * 0.55, posWS.y * 0.55))) * lowMossBand;
                stoneAlbedo = lerp(stoneAlbedo, _DampBaseColor.rgb, dampMask * 0.76);
                stoneAlbedo = lerp(stoneAlbedo, mossTex * float3(0.21, 0.27, 0.18), mossPatch * 0.68);

                // (d) 顶部崩塌断口、残墙阶梯顶面与拱背的腐殖黑垢及暗苔（凸显参差废墟断口轮廓）
                float upFaceMask = smoothstep(0.42, 0.85, geomN.y);
                float topHumusNoise = Fbm2D(posWS.xz * 0.38 + float2(posWS.y * 0.16, 3.4));
                float topMossMask = upFaceMask * smoothstep(0.28, 0.70, topHumusNoise) * saturate(0.82 * wInt);
                stoneAlbedo = lerp(stoneAlbedo, lerp(_DampBaseColor.rgb * 0.92, mossTex * float3(0.22, 0.28, 0.19), 0.48), topMossMask);

                // (e) 深砖缝与剥落凹坑积垢压暗
                stoneAlbedo = lerp(stoneAlbedo, _StoneShadowColor.rgb * 0.68, mortarCavity * saturate(0.66 * wInt));

                // 4. 融合原构件切线法线、世界空间剥落破损法线与微裂纹细节法线
                float3 baseNrmTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                baseNrmTS.xy *= _BumpStrength;

                float3 dmgNx = UnpackNormal(SAMPLE_TEXTURE2D(_DamagedNormalMap, sampler_DamagedNormalMap, wuvX));
                float3 dmgNy = UnpackNormal(SAMPLE_TEXTURE2D(_DamagedNormalMap, sampler_DamagedNormalMap, wuvY));
                float3 dmgNz = UnpackNormal(SAMPLE_TEXTURE2D(_DamagedNormalMap, sampler_DamagedNormalMap, wuvZ));

                float3 crkNx = UnpackNormal(SAMPLE_TEXTURE2D(_CrackNormalMap, sampler_CrackNormalMap, wuvX * 2.6));
                float3 crkNy = UnpackNormal(SAMPLE_TEXTURE2D(_CrackNormalMap, sampler_CrackNormalMap, wuvY * 2.6));
                float3 crkNz = UnpackNormal(SAMPLE_TEXTURE2D(_CrackNormalMap, sampler_CrackNormalMap, wuvZ * 2.6));

                float dmgWeight = lerp(0.28, 0.85, spallPatch);
                float3 worldTriOffset =
                    float3(0.0, dmgNx.y * dmgWeight + crkNx.y * 0.36, dmgNx.x * dmgWeight + crkNx.x * 0.36) * absN.x +
                    float3(dmgNy.x * dmgWeight + crkNy.x * 0.36, 0.0, dmgNy.y * dmgWeight + crkNy.y * 0.36) * absN.y +
                    float3(dmgNz.x * dmgWeight + crkNz.x * 0.36, dmgNz.y * dmgWeight + crkNz.y * 0.36, 0.0) * absN.z;

                float3 mappedN = TransformTangentToWorld(normalize(baseNrmTS), half3x3(tangWS, bitangWS, geomN));
                float3 N = normalize(mappedN + worldTriOffset * 0.58);

                // 5. 与全图山崖一致的阴云天穹环境光 + 主光阴影 + 额外点光源 + SSAO + 潮湿墙根微反光
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(N, mainLight.direction));
                float shadowAtten = lerp(0.38, 1.0, mainLight.shadowAttenuation);
                float3 directLight = mainLight.color * (ndotl * shadowAtten);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float localSmoothness = lerp(_Smoothness, 0.32, max(dampMask * 0.85, rainStreak * 0.55));
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(N, halfDir)), 24.0) * localSmoothness * shadowAtten * 0.26;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, posWS);
                    directLight += addLight.color * (saturate(dot(N, addLight.direction)) * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                float ao = lerp(1.0, 0.58, mortarCavity) * lerp(1.0, 0.80, dampMask * 0.5);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                float2 ssUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ssUV);
                ao *= lerp(0.55, 1.0, aoFactor.indirectAmbientOcclusion);
                #endif

                float skyHemisphere = 0.86 + 0.36 * saturate(N.y * 0.65 + 0.35)
                                    + 0.16 * abs(dot(N.xz, float2(-0.62, 0.78)))
                                    + 0.16 * saturate(dot(N, viewDirWS));
                float3 minOvercastSky = lerp(float3(0.38, 0.42, 0.47), float3(0.55, 0.59, 0.65), saturate(N.y * 0.60 + 0.40));
                float3 ambient = max(SampleSH(N), minOvercastSky) * skyHemisphere * ao;

                float3 finalColor = stoneAlbedo * (ambient + directLight) + spec * mainLight.color;
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
