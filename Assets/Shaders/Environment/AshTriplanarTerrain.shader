Shader "DarkSouls/Environment/AshTriplanarTerrain"
{
    Properties
    {
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _Normal3("Normal 3 (A)", 2D) = "bump" {}
        [HideInInspector] _Normal2("Normal 2 (B)", 2D) = "bump" {}
        [HideInInspector] _Normal1("Normal 1 (G)", 2D) = "bump" {}
        [HideInInspector] _Normal0("Normal 0 (R)", 2D) = "bump" {}
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainHolesTexture("Holes Map (RGB)", 2D) = "white" {}

        _CliffRockMap("Cliff Triplanar Albedo", 2D) = "grey" {}
        _CliffNormalMap("Cliff Triplanar Normal", 2D) = "bump" {}
        _CliffRockMap2("Cliff Secondary Albedo", 2D) = "grey" {}
        _CliffNormalMap2("Cliff Secondary Normal", 2D) = "bump" {}
        _CliffRockColor("Cliff Slate Color", Color) = (0.40, 0.43, 0.47, 1.0)
        _CliffWarmColor("Cliff Sunlit Warm Color", Color) = (0.48, 0.50, 0.54, 1.0)
        _CliffShadowTint("Cliff Crevice Color", Color) = (0.07, 0.085, 0.105, 1.0)
        _CliffMossColor("Cliff Ledge Moss Color", Color) = (0.19, 0.24, 0.16, 1.0)
        _CliffScaleH("Cliff Horizontal Scale", Float) = 0.17
        _CliffScaleV("Cliff Vertical Scale", Float) = 0.25
        _CliffStrataStrength("Cliff Strata Strength", Range(0.0, 2.0)) = 0.76
        _CliffSlopeStart("Cliff Blend Start NormalY", Range(0.50, 0.94)) = 0.88
        _CliffSlopeFull("Cliff Blend Full NormalY", Range(0.20, 0.72)) = 0.58
        _CliffSmoothness("Cliff Smoothness", Range(0.0, 0.5)) = 0.11
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry-100"
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "TerrainCompatible" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Control);             SAMPLER(sampler_Control);
            TEXTURE2D(_Splat0);              SAMPLER(sampler_Splat0);
            TEXTURE2D(_Splat1);
            TEXTURE2D(_Splat2);
            TEXTURE2D(_Splat3);
            TEXTURE2D(_Normal0);             SAMPLER(sampler_Normal0);
            TEXTURE2D(_Normal1);
            TEXTURE2D(_Normal2);
            TEXTURE2D(_Normal3);
            TEXTURE2D(_TerrainHolesTexture); SAMPLER(sampler_TerrainHolesTexture);
            TEXTURE2D(_CliffRockMap);        SAMPLER(sampler_CliffRockMap);
            TEXTURE2D(_CliffNormalMap);      SAMPLER(sampler_CliffNormalMap);
            TEXTURE2D(_CliffRockMap2);       SAMPLER(sampler_CliffRockMap2);
            TEXTURE2D(_CliffNormalMap2);     SAMPLER(sampler_CliffNormalMap2);

            float4 _Control_TexelSize;
            float4 _Splat0_ST;
            float4 _Splat1_ST;
            float4 _Splat2_ST;
            float4 _Splat3_ST;
            half4 _DiffuseRemapScale0;
            half4 _DiffuseRemapScale1;
            half4 _DiffuseRemapScale2;
            half4 _DiffuseRemapScale3;

            float4 _CliffRockColor;
            float4 _CliffWarmColor;
            float4 _CliffShadowTint;
            float4 _CliffMossColor;
            float _CliffScaleH;
            float _CliffScaleV;
            float _CliffStrataStrength;
            float _CliffSlopeStart;
            float _CliffSlopeFull;
            float _CliffSmoothness;

            #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture);
            TEXTURE2D(_TerrainNormalmapTexture);
            float4 _TerrainHeightmapRecipSize;
            float4 _TerrainHeightmapScale;
            UNITY_INSTANCING_BUFFER_START(Terrain)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
            UNITY_INSTANCING_BUFFER_END(Terrain)
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uvControl  : TEXCOORD2;
                float fogFactor   : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            void ApplyTerrainInstancing(inout float4 positionOS, inout float3 normalOS, inout float2 uv)
            {
                #ifdef UNITY_INSTANCING_ENABLED
                float2 patchVertex = positionOS.xy;
                float4 instanceData = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
                float2 sampleCoords = (patchVertex.xy + instanceData.xy) * instanceData.z;
                float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(sampleCoords, 0)));
                positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
                positionOS.y = height * _TerrainHeightmapScale.y;
                normalOS = _TerrainNormalmapTexture.Load(int3(sampleCoords, 0)).rgb * 2.0 - 1.0;
                uv = sampleCoords * _TerrainHeightmapRecipSize.zw;
                #endif
            }

            float CliffHash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float CliffNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(CliffHash12(i), CliffHash12(i + float2(1.0, 0.0)), f.x),
                    lerp(CliffHash12(i + float2(0.0, 1.0)), CliffHash12(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            // 按水平拉长板岩比例进行世界空间三平面混合采样，消除地形侧面拉伸并对齐程序化水平层岩石壁质感
            float3 SampleTriplanarCliffAlbedo(float3 posWS, float3 blendW, out float macroPatch, out float microGray)
            {
                float2 uvX1 = float2(posWS.z * _CliffScaleH, posWS.y * _CliffScaleV);
                float2 uvZ1 = float2(posWS.x * _CliffScaleH, posWS.y * _CliffScaleV);
                float2 uvY1 = posWS.xz * (_CliffScaleH * 1.45);

                float2 uvX2 = float2(posWS.z * (_CliffScaleH * 0.56) + 0.37, posWS.y * (_CliffScaleV * 0.58) + 0.19);
                float2 uvZ2 = float2(posWS.x * (_CliffScaleH * 0.56) + 0.71, posWS.y * (_CliffScaleV * 0.58) + 0.53);
                float2 uvY2 = posWS.xz * (_CliffScaleH * 0.85) + float2(0.29, 0.61);

                float3 c1 = SAMPLE_TEXTURE2D(_CliffRockMap, sampler_CliffRockMap, uvX1).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_CliffRockMap, sampler_CliffRockMap, uvY1).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_CliffRockMap, sampler_CliffRockMap, uvZ1).rgb * blendW.z;

                float3 c2 = SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvX2).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvY2).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvZ2).rgb * blendW.z;

                float2 uvXm = float2(posWS.z * (_CliffScaleH * 3.1), posWS.y * (_CliffScaleV * 2.4));
                float2 uvZm = float2(posWS.x * (_CliffScaleH * 3.1), posWS.y * (_CliffScaleV * 2.4));
                float2 uvYm = posWS.xz * (_CliffScaleH * 3.4);
                float3 cm = SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvXm).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvYm).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_CliffRockMap2, sampler_CliffRockMap2, uvZm).rgb * blendW.z;

                macroPatch = saturate(CliffNoise2D(float2((posWS.x + posWS.z) * 0.045, posWS.y * 0.09)) * 0.70 + CliffNoise2D(float2((posWS.x - posWS.z) * 0.09, posWS.y * 0.18)) * 0.30);
                microGray = dot(cm, float3(0.299, 0.587, 0.114));
                float3 midRock = lerp(c1, c2, smoothstep(0.30, 0.70, macroPatch));
                float midLum = dot(midRock, float3(0.299, 0.587, 0.114));
                float contrastLum = saturate((midLum - 0.15) * 1.55);
                float microContrast = lerp(0.74, 1.26, saturate((microGray - 0.12) * 1.48));
                float cleanVal = lerp(0.34, 1.32, contrastLum) * microContrast;
                float3 neutralRock = float3(cleanVal * 0.98, cleanVal * 1.00, cleanVal * 1.04);
                return neutralRock * lerp(0.78, 1.20, CliffNoise2D(float2((posWS.x + posWS.z) * 0.032, posWS.y * 0.065)));
            }

            // 按水平拉长板岩比例采样双组扫描岩石法线与高频水平劈理法线
            float3 SampleTriplanarCliffNormalOffset(float3 posWS, float3 blendW, float macroPatch)
            {
                float2 uvX1 = float2(posWS.z * _CliffScaleH, posWS.y * _CliffScaleV);
                float2 uvZ1 = float2(posWS.x * _CliffScaleH, posWS.y * _CliffScaleV);
                float2 uvY1 = posWS.xz * (_CliffScaleH * 1.45);

                float2 uvX2 = float2(posWS.z * (_CliffScaleH * 0.56) + 0.37, posWS.y * (_CliffScaleV * 0.58) + 0.19);
                float2 uvZ2 = float2(posWS.x * (_CliffScaleH * 0.56) + 0.71, posWS.y * (_CliffScaleV * 0.58) + 0.53);

                float3 nx = lerp(
                    UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvX1)),
                    UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap2, sampler_CliffNormalMap2, uvX2)),
                    smoothstep(0.30, 0.70, macroPatch));
                float3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvY1));
                float3 nz = lerp(
                    UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvZ1)),
                    UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap2, sampler_CliffNormalMap2, uvZ2)),
                    smoothstep(0.30, 0.70, macroPatch));

                float2 uvXd = float2(posWS.z * (_CliffScaleH * 3.1) + 0.19, posWS.y * (_CliffScaleV * 2.4) + 0.13);
                float2 uvZd = float2(posWS.x * (_CliffScaleH * 3.1) + 0.63, posWS.y * (_CliffScaleV * 2.4) + 0.47);
                float3 nxDetail = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvXd));
                float3 nzDetail = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvZd));
                float3 nxMicro = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap2, sampler_CliffNormalMap2, uvXd * 2.5 + 0.41));
                float3 nzMicro = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap2, sampler_CliffNormalMap2, uvZd * 2.5 + 0.83));

                float3 worldOffX = float3(0.0, nx.y * 0.90 + nxDetail.y * 0.46 + nxMicro.y * 0.18, nx.x * 0.84 + nxDetail.x * 0.42 + nxMicro.x * 0.16);
                float3 worldOffY = float3(ny.x * 0.82, 0.0, ny.y * 0.82);
                float3 worldOffZ = float3(nz.x * 0.84 + nzDetail.x * 0.42 + nzMicro.x * 0.16, nz.y * 0.90 + nzDetail.y * 0.46 + nzMicro.y * 0.18, 0.0);
                return (worldOffX * blendW.x + worldOffY * blendW.y + worldOffZ * blendW.z);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                ApplyTerrainInstancing(v.positionOS, v.normalOS, v.texcoord);

                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uvControl = v.texcoord;
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // 原生地下墓门Terrain开孔裁剪
                float hole = SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, input.uvControl).r;
                clip(hole - 0.5);

                float3 posWS = input.positionWS;
                float3 geomN = normalize(input.normalWS);

                // 采样四通道地表控制权重
                float2 splatUV = (_Control_TexelSize.z > 2.0)
                    ? ((input.uvControl * (_Control_TexelSize.zw - 1.0) + 0.5) * _Control_TexelSize.xy)
                    : input.uvControl;
                float4 ctrl = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                ctrl /= max(dot(ctrl, float4(1.0, 1.0, 1.0, 1.0)), 1e-4);

                // 按世界米制尺度采样平地四层漫反射与法线（同时消除拉伸与UV未初始化风险）
                float2 uv0 = posWS.xz / 8.5;
                float2 uv1 = posWS.xz / 7.5;
                float2 uv2 = posWS.xz / 7.0;
                float2 uv3 = posWS.xz / 12.0;

                float3 tint0 = (dot(_DiffuseRemapScale0.rgb, float3(1, 1, 1)) > 0.02) ? _DiffuseRemapScale0.rgb : float3(0.30, 0.42, 0.24);
                float3 tint1 = (dot(_DiffuseRemapScale1.rgb, float3(1, 1, 1)) > 0.02) ? _DiffuseRemapScale1.rgb : float3(0.24, 0.34, 0.19);
                float3 tint2 = (dot(_DiffuseRemapScale2.rgb, float3(1, 1, 1)) > 0.02) ? _DiffuseRemapScale2.rgb : float3(0.48, 0.39, 0.29);
                float3 tint3 = (dot(_DiffuseRemapScale3.rgb, float3(1, 1, 1)) > 0.02) ? _DiffuseRemapScale3.rgb : float3(0.38, 0.42, 0.46);

                float3 c0 = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, uv0).rgb * tint0;
                float3 c1 = SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, uv1).rgb * tint1;
                float3 c2 = SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, uv2).rgb * tint2;
                float3 rawC3 = SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, uv3).rgb;
                float lum3 = dot(rawC3, float3(0.30, 0.35, 0.35));
                float3 c3 = float3(lum3, lum3, lum3) * tint3;

                float macroVar = SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, posWS.xz * 0.041 + float2(0.31, 0.67)).g;
                float3 flatAlbedo = (c0 * ctrl.r + c1 * ctrl.g + c2 * ctrl.b + c3 * ctrl.a) * lerp(0.84, 1.16, saturate(macroVar * 1.45));

                float3 n0 = UnpackNormal(SAMPLE_TEXTURE2D(_Normal0, sampler_Normal0, uv0));
                float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_Normal1, sampler_Normal0, uv1));
                float3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_Normal2, sampler_Normal0, uv2));
                float3 n3 = UnpackNormal(SAMPLE_TEXTURE2D(_Normal3, sampler_Normal0, uv3));
                float3 flatNrmTS = normalize(n0 * ctrl.r + n1 * ctrl.g + n2 * ctrl.b + n3 * ctrl.a);
                float3 flatNormalWS = normalize(geomN + float3(flatNrmTS.x, 0.0, flatNrmTS.y) * 0.65);

                // 根据真实几何法线Y分量平滑切换至世界空间三平面层岩，使所有侧面悬崖100%无拉伸！
                float cliffMask = smoothstep(_CliffSlopeStart, _CliffSlopeFull, abs(geomN.y));
                float3 albedo = flatAlbedo;
                float3 N = flatNormalWS;
                float ao = 1.0;
                float smoothness = lerp(0.09, 0.25, ctrl.a);

                if (cliffMask > 0.001)
                {
                    float3 rawAbsN = abs(geomN);
                    rawAbsN.y *= 0.68;
                    float3 blendW = pow(rawAbsN, 5.0);
                    blendW /= max(blendW.x + blendW.y + blendW.z, 1e-4);

                    float macroPatch;
                    float microGray;
                    float3 rockTex = SampleTriplanarCliffAlbedo(posWS, blendW, macroPatch, microGray);

                    // 自然楔形尖灭的水平沉积板岩层理（彻底消除等距笔记本横线与周期竖向刻度线！）
                    float rockGray = dot(rockTex, float3(0.299, 0.587, 0.114));
                    float macroCell = floor((posWS.x + posWS.z) * 0.038 + (CliffNoise2D(posWS.xz * 0.024) - 0.5) * 0.75);
                    float cellFaultY = (CliffHash12(float2(macroCell, 17.3)) - 0.5) * 1.65;
                    float cellFreq = lerp(0.28, 0.46, CliffHash12(float2(macroCell, 63.9)));
                    float sideMask = saturate(1.0 - smoothstep(0.68, 0.92, abs(geomN.y)));

                    float naturalUndul = (CliffNoise2D(float2((posWS.x - posWS.z) * 0.095, posWS.y * 0.08)) - 0.5) * 1.15 + (rockGray - 0.92) * 0.65;
                    float faultedY = posWS.y + cellFaultY + naturalUndul;
                    float bedCoord = faultedY * cellFreq;
                    float bedIdx = floor(bedCoord);
                    float bedFrac = frac(bedCoord);

                    float seamPresence = smoothstep(0.38, 0.78, CliffNoise2D(float2((posWS.x - posWS.z) * 0.11 + bedIdx * 3.1, bedIdx * 1.7)));
                    float majorSeam = smoothstep(0.085, 0.0, bedFrac) * seamPresence * 0.68;
                    float ledgeTopHighlight = smoothstep(0.88, 0.99, bedFrac) * seamPresence * 0.18;

                    float texCrack = smoothstep(0.62, 0.28, rockGray) * 0.30 + smoothstep(0.28, 0.08, microGray) * 0.32;
                    float crevice = saturate((majorSeam + texCrack) * sideMask * _CliffStrataStrength);

                    float strataNormalY = (ledgeTopHighlight * 0.85 - majorSeam * 0.48) * sideMask * _CliffStrataStrength;
                    float3 nrmOffset = SampleTriplanarCliffNormalOffset(posWS, blendW, macroPatch) * 1.18;
                    float3 cliffNormalWS = normalize(geomN + nrmOffset + float3(0.0, strataNormalY, 0.0));

                    float3 rockTint = lerp(_CliffRockColor.rgb, _CliffWarmColor.rgb, macroPatch * 0.45);
                    float bedToneVar = lerp(0.90, 1.10, CliffHash12(float2(macroCell, bedIdx)));
                    float3 cliffAlbedo = rockTint * rockTex * bedToneVar;
                    cliffAlbedo *= (1.0 + ledgeTopHighlight * sideMask);
                    cliffAlbedo = lerp(cliffAlbedo, _CliffShadowTint.rgb, crevice * 0.88);

                    albedo = lerp(flatAlbedo, cliffAlbedo, cliffMask);
                    N = normalize(lerp(flatNormalWS, cliffNormalWS, cliffMask));
                    ao = lerp(1.0, lerp(1.0, 0.24, crevice), cliffMask);
                    smoothness = lerp(0.09, _CliffSmoothness, cliffMask);
                }

                #if defined(_SCREEN_SPACE_OCCLUSION)
                float2 normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
                ao *= aoFactor.indirectAmbientOcclusion;
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(N, mainLight.direction));
                float shadowAtten = lerp(0.36, 1.0, mainLight.shadowAttenuation);
                float3 directLight = mainLight.color * (ndotl * shadowAtten);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                float spec = pow(saturate(dot(N, halfDir)), 22.0) * smoothness * shadowAtten * 0.22;

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, posWS);
                    directLight += addLight.color * (saturate(dot(N, addLight.direction)) * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                float3 ambient = SampleSH(N) * ao;
                float3 finalColor = albedo * (ambient + directLight) + spec * mainLight.color;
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
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_TerrainHolesTexture);
            SAMPLER(sampler_TerrainHolesTexture);
            float3 _LightDirection;

            #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture);
            TEXTURE2D(_TerrainNormalmapTexture);
            float4 _TerrainHeightmapRecipSize;
            float4 _TerrainHeightmapScale;
            UNITY_INSTANCING_BUFFER_START(Terrain)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
            UNITY_INSTANCING_BUFFER_END(Terrain)
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef UNITY_INSTANCING_ENABLED
                float2 sampleCoords = (v.positionOS.xy + UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).xy) * UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).z;
                float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(sampleCoords, 0)));
                v.positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
                v.positionOS.y = height * _TerrainHeightmapScale.y;
                v.normalOS = _TerrainNormalmapTexture.Load(int3(sampleCoords, 0)).rgb * 2.0 - 1.0;
                v.texcoord = sampleCoords * _TerrainHeightmapRecipSize.zw;
                #endif

                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, o.positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = v.texcoord;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                float hole = SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, i.uv).r;
                clip(hole - 0.5);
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TerrainHolesTexture);
            SAMPLER(sampler_TerrainHolesTexture);

            #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture);
            float4 _TerrainHeightmapRecipSize;
            float4 _TerrainHeightmapScale;
            UNITY_INSTANCING_BUFFER_START(Terrain)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
            UNITY_INSTANCING_BUFFER_END(Terrain)
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings DepthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef UNITY_INSTANCING_ENABLED
                float2 sampleCoords = (v.positionOS.xy + UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).xy) * UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).z;
                float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(sampleCoords, 0)));
                v.positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
                v.positionOS.y = height * _TerrainHeightmapScale.y;
                v.texcoord = sampleCoords * _TerrainHeightmapRecipSize.zw;
                #endif
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.texcoord;
                return o;
            }

            half4 DepthFrag(Varyings i) : SV_Target
            {
                float hole = SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, i.uv).r;
                clip(hole - 0.5);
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
            #pragma target 3.5
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TerrainHolesTexture);
            SAMPLER(sampler_TerrainHolesTexture);
            TEXTURE2D(_CliffNormalMap);
            SAMPLER(sampler_CliffNormalMap);

            float _CliffScaleH;
            float _CliffScaleV;
            float _CliffSlopeStart;
            float _CliffSlopeFull;

            #ifdef UNITY_INSTANCING_ENABLED
            TEXTURE2D(_TerrainHeightmapTexture);
            TEXTURE2D(_TerrainNormalmapTexture);
            float4 _TerrainHeightmapRecipSize;
            float4 _TerrainHeightmapScale;
            UNITY_INSTANCING_BUFFER_START(Terrain)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
            UNITY_INSTANCING_BUFFER_END(Terrain)
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 texcoord   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings DepthNormalsVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                #ifdef UNITY_INSTANCING_ENABLED
                float2 sampleCoords = (v.positionOS.xy + UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).xy) * UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData).z;
                float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(sampleCoords, 0)));
                v.positionOS.xz = sampleCoords * _TerrainHeightmapScale.xz;
                v.positionOS.y = height * _TerrainHeightmapScale.y;
                v.normalOS = _TerrainNormalmapTexture.Load(int3(sampleCoords, 0)).rgb * 2.0 - 1.0;
                v.texcoord = sampleCoords * _TerrainHeightmapRecipSize.zw;
                #endif
                VertexPositionInputs posInputs = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.texcoord;
                return o;
            }

            half4 DepthNormalsFrag(Varyings i) : SV_Target
            {
                float hole = SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, i.uv).r;
                clip(hole - 0.5);

                float3 geomN = normalize(i.normalWS);
                float cliffMask = smoothstep(_CliffSlopeStart, _CliffSlopeFull, abs(geomN.y));
                float3 N = geomN;
                if (cliffMask > 0.01)
                {
                    float3 blendW = pow(abs(geomN), 4.0);
                    blendW /= max(blendW.x + blendW.y + blendW.z, 1e-4);
                    float2 uvX = float2(i.positionWS.z * _CliffScaleH, i.positionWS.y * _CliffScaleV);
                    float2 uvZ = float2(i.positionWS.x * _CliffScaleH, i.positionWS.y * _CliffScaleV);
                    float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvX));
                    float3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormalMap, sampler_CliffNormalMap, uvZ));
                    float3 worldOff = float3(0.0, nx.y, nx.x) * blendW.x + float3(nz.x, nz.y, 0.0) * blendW.z;
                    N = normalize(lerp(geomN, normalize(geomN + worldOff * 1.10), cliffMask));
                }
                return half4(N, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Terrain/Lit"
}
