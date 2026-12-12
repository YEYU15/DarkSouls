Shader "DarkSouls/Environment/AshStrataCliff"
{
    Properties
    {
        _RockMap ("主无缝扫描山岩漫反射贴图", 2D) = "gray" {}
        _RockNormalMap ("主无缝扫描山岩法线贴图", 2D) = "bump" {}
        _RockMap2 ("次无缝扫描山岩漫反射贴图", 2D) = "gray" {}
        _RockNormalMap2 ("次无缝扫描山岩法线贴图", 2D) = "bump" {}
        _MicroRockMap ("近景高频微裂纹漫反射贴图", 2D) = "gray" {}
        _DetailNormalMap ("近景高频微裂纹细节法线", 2D) = "bump" {}
        _MossMap ("崖顶与挑台青苔漫反射贴图", 2D) = "white" {}
        _MossNormalMap ("崖顶与挑台青苔法线贴图", 2D) = "bump" {}
        _RockColor ("冷炭灰板岩主色调", Color) = (0.30, 0.33, 0.37, 1.0)
        _WarmRockColor ("受光冷银灰板岩色调", Color) = (0.41, 0.44, 0.48, 1.0)
        _RockShadowTint ("深岩缝暗部色调", Color) = (0.025, 0.032, 0.042, 1.0)
        _MossColor ("崖顶深暗荒苔色调", Color) = (0.17, 0.22, 0.14, 1.0)
        _RockScaleH ("板岩水平纹理密度", Float) = 0.18
        _RockScaleV ("板岩垂直层理密度", Float) = 0.26
        _StrataStrength ("水平层理裂隙强度", Range(0.0, 2.0)) = 0.78
        _MossThreshold ("崖顶苔藓法线阈值", Range(0.2, 0.95)) = 0.86
        _Smoothness ("岩石微表面光滑度", Range(0.0, 0.6)) = 0.12
        _WetSheen ("潮湿岩面微反光强度", Range(0.0, 1.0)) = 0.06
        _CreviceMossStrength ("潮湿峡谷挑台与岩缝青苔强度", Range(0.0, 1.0)) = 0.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("面剔除模式（2=Back单面，0=Off双面）", Float) = 2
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
            Cull [_Cull]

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

            TEXTURE2D(_RockMap);          SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormalMap);    SAMPLER(sampler_RockNormalMap);
            TEXTURE2D(_RockMap2);         SAMPLER(sampler_RockMap2);
            TEXTURE2D(_RockNormalMap2);   SAMPLER(sampler_RockNormalMap2);
            TEXTURE2D(_MicroRockMap);     SAMPLER(sampler_MicroRockMap);
            TEXTURE2D(_DetailNormalMap);  SAMPLER(sampler_DetailNormalMap);
            TEXTURE2D(_MossMap);          SAMPLER(sampler_MossMap);
            TEXTURE2D(_MossNormalMap);    SAMPLER(sampler_MossNormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _RockColor;
                float4 _WarmRockColor;
                float4 _RockShadowTint;
                float4 _MossColor;
                float _RockScaleH;
                float _RockScaleV;
                float _StrataStrength;
                float _MossThreshold;
                float _Smoothness;
                float _WetSheen;
                float _CreviceMossStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 strataData : TEXCOORD1;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 vertColor  : TEXCOORD2;
                float fogFactor   : TEXCOORD3;
                float4 strataData : TEXCOORD4;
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

            // 按水平拉长的沉积板岩比例进行三尺度无缝扫描贴图混合采样，使天然石纹顺应水平岩层舒展并保持块面干净硬朗
            float3 SampleMultiScalePhotoscannedRock(float3 posWS, float3 blendW, out float macroPatch, out float microLum)
            {
                // 主沉积岩层尺度（水平约9.1m、垂直约2.8m，天然裂理呈水平长条状分布）
                float2 uvX1 = float2(posWS.z * _RockScaleH, posWS.y * _RockScaleV);
                float2 uvZ1 = float2(posWS.x * _RockScaleH, posWS.y * _RockScaleV);
                float2 uvY1 = posWS.xz * (_RockScaleH * 1.45);

                // 次级错频尺度（打散大面积远景重复感，同时维持约1:3的水平拉长沉积比例）
                float2 uvX2 = float2(posWS.z * (_RockScaleH * 0.56) + 0.31, posWS.y * (_RockScaleV * 0.58) + 0.17);
                float2 uvZ2 = float2(posWS.x * (_RockScaleH * 0.56) + 0.67, posWS.y * (_RockScaleV * 0.58) + 0.49);
                float2 uvY2 = posWS.xz * (_RockScaleH * 0.85) + float2(0.23, 0.59);

                // 近景锐利岩石节理与晶粒尺度（保留扫描岩石贴图天然锐利折面，杜绝横向拉丝模糊）
                float microH = _RockScaleH * 2.85;
                float microV = _RockScaleV * 2.35;
                float2 uvXm = float2(posWS.z * microH, posWS.y * microV);
                float2 uvZm = float2(posWS.x * microH, posWS.y * microV);
                float2 uvYm = posWS.xz * (microH * 1.05);

                float3 c1 = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvX1).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvY1).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvZ1).rgb * blendW.z;

                float3 c2 = SAMPLE_TEXTURE2D(_RockMap2, sampler_RockMap2, uvX2).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_RockMap2, sampler_RockMap2, uvY2).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_RockMap2, sampler_RockMap2, uvZ2).rgb * blendW.z;

                float3 cm = SAMPLE_TEXTURE2D(_MicroRockMap, sampler_MicroRockMap, uvXm).rgb * blendW.x
                          + SAMPLE_TEXTURE2D(_MicroRockMap, sampler_MicroRockMap, uvYm).rgb * blendW.y
                          + SAMPLE_TEXTURE2D(_MicroRockMap, sampler_MicroRockMap, uvZm).rgb * blendW.z;

                float nA = Noise2D(float2((posWS.x + posWS.z) * 0.045, posWS.y * 0.09));
                float nB = Noise2D(float2((posWS.x - posWS.z) * 0.095, posWS.y * 0.18 + 4.1));
                macroPatch = saturate(nA * 0.68 + nB * 0.32);

                float3 midRock = lerp(c1, c2, smoothstep(0.28, 0.72, macroPatch));
                microLum = dot(cm, float3(0.299, 0.587, 0.114));

                // 完整保留2K照片扫描岩石贴图的天然深裂隙与锐利受光折面对比（彻底消除0.78下限造成的石膏发白感！）
                float midLum = dot(midRock, float3(0.299, 0.587, 0.114));
                float contrastLum = saturate((midLum - 0.15) * 1.55);
                float microContrast = lerp(0.74, 1.26, saturate((microLum - 0.12) * 1.48));
                float cleanSlabVal = lerp(0.34, 1.32, contrastLum) * microContrast;
                float3 neutralSlate = float3(cleanSlabVal * 0.98, cleanSlabVal * 1.00, cleanSlabVal * 1.04);
                float macroContrast = lerp(0.78, 1.20, Noise2D(float2((posWS.x + posWS.z) * 0.034, posWS.y * 0.068)));
                return neutralSlate * macroContrast;
            }

            float3 SampleMultiScalePhotoscannedNormal(float3 posWS, float3 blendW, float macroPatch)
            {
                float2 uvX1 = float2(posWS.z * _RockScaleH, posWS.y * _RockScaleV);
                float2 uvZ1 = float2(posWS.x * _RockScaleH, posWS.y * _RockScaleV);
                float2 uvY1 = posWS.xz * (_RockScaleH * 1.25);

                float2 uvX2 = float2(posWS.z * (_RockScaleH * 0.56) + 0.31, posWS.y * (_RockScaleV * 0.58) + 0.17);
                float2 uvZ2 = float2(posWS.x * (_RockScaleH * 0.56) + 0.67, posWS.y * (_RockScaleV * 0.58) + 0.49);

                float microH = _RockScaleH * 2.85;
                float microV = _RockScaleV * 2.35;
                float2 uvXm = float2(posWS.z * microH, posWS.y * microV);
                float2 uvZm = float2(posWS.x * microH, posWS.y * microV);
                float2 uvYm = posWS.xz * (microH * 1.05);

                float b12 = smoothstep(0.28, 0.72, macroPatch);
                float3 nx = lerp(
                    UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalMap, sampler_RockNormalMap, uvX1)),
                    UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalMap2, sampler_RockNormalMap2, uvX2)),
                    b12);
                float3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalMap, sampler_RockNormalMap, uvY1));
                float3 nz = lerp(
                    UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalMap, sampler_RockNormalMap, uvZ1)),
                    UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalMap2, sampler_RockNormalMap2, uvZ2)),
                    b12);

                float3 dnx = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvXm));
                float3 dny = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvYm));
                float3 dnz = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvZm));

                float3 fnx = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvXm * 2.7 + 0.37));
                float3 fnz = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uvZm * 2.7 + 0.73));

                // 释放2K扫描岩石法线与裂隙细节法线的真实凿切立体感，使岩面在侧光下呈现硬朗块状折面！
                float3 worldOffX = float3(0.0, nx.y * 0.92 + dnx.y * 0.48 + fnx.y * 0.20, nx.x * 0.86 + dnx.x * 0.45 + fnx.x * 0.18);
                float3 worldOffY = float3(ny.x * 0.85 + dny.x * 0.45, 0.0, ny.y * 0.85 + dny.y * 0.45);
                float3 worldOffZ = float3(nz.x * 0.86 + dnz.x * 0.45 + fnz.x * 0.18, nz.y * 0.92 + dnz.y * 0.48 + fnz.y * 0.20, 0.0);
                return (worldOffX * blendW.x + worldOffY * blendW.y + worldOffZ * blendW.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = nrmInputs.normalWS;
                output.vertColor = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.strataData = input.strataData;
                return output;
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 posWS = input.positionWS;
                bool isFrontFace = IS_FRONT_VFACE(facing, true, false);
                float3 geomN = normalize(input.normalWS);
                geomN = isFrontFace ? geomN : -geomN;
                bool isSculptedRidgeMesh = (input.strataData.w > 1.10 && input.strataData.w < 1.40);
                // 在潮湿窄峡谷模式或一体竖向棱柱山壁模式下混入屏幕空间三角面真实几何折面法线，使岩面呈现硬朗凿切折面而非圆滑泥塑感
                if (_CreviceMossStrength > 0.1 || isSculptedRidgeMesh)
                {
                    float3 dpdx = ddx(posWS);
                    float3 dpdy = ddy(posWS);
                    float3 rawFaceN = cross(dpdy, dpdx);
                    float faceLenSq = dot(rawFaceN, rawFaceN);
                    if (faceLenSq > 1e-10)
                    {
                        float3 faceN = rawFaceN * rsqrt(faceLenSq);
                        if (dot(faceN, geomN) < 0.0)
                        {
                            faceN = -faceN;
                        }
                        geomN = normalize(lerp(geomN, faceN, isSculptedRidgeMesh ? 0.64 : 0.56));
                    }
                }
                // 压低立面微倾斜处的Y平面混合权重，防止水平挑台边缘混入俯视鹅卵石纹理破坏水平板岩边缘
                float3 rawAbsN = abs(geomN);
                rawAbsN.y *= 0.68;
                float3 blendW = pow(rawAbsN, 5.0);
                blendW /= max(blendW.x + blendW.y + blendW.z, 1e-4);

                float macroPatch;
                float microLum;
                float3 rockTex = SampleMultiScalePhotoscannedRock(posWS, blendW, macroPatch, microLum);
                float rockGray = dot(rockTex, float3(0.299, 0.587, 0.114));

                bool hasProcStrata = (input.strataData.w >= 1.95);
                bool isBakedSculptedFacade = (input.strataData.w > 0.35 && input.strataData.w < 0.75);
                float vertCavityAO = hasProcStrata
                    ? clamp(input.vertColor.r, 0.18, 1.0)
                    : (isBakedSculptedFacade
                        ? clamp(input.vertColor.r, 0.34, 1.0)
                        : (isSculptedRidgeMesh ? clamp(input.vertColor.r, 0.74, 1.0) : 1.0));
                float vertBlockTone = (hasProcStrata || isSculptedRidgeMesh) ? input.vertColor.g : 0.5;
                float sideMask = saturate(1.0 - smoothstep(0.68, 0.92, abs(geomN.y)));

                float majorSeam = 0.0;
                float subCleavageSeam = 0.0;
                float ledgeHighlight = 0.0;
                float vertBlockJoint = 0.0;
                float slabTone = 1.0;
                float horizArcCoord = posWS.x * 0.12 + posWS.z * 0.11;

                if (hasProcStrata)
                {
                    // 读取三维天然层岩物理距离（w>=2.0避开FBX双通道UV2硬件补1.0），大幅引入三维裂理起伏与断续尖灭，彻底根除人工砌砖网格感！
                    horizArcCoord = input.strataData.x;
                    float yInBedMeters = max(0.0, input.strataData.y);
                    float yToTopMeters = max(0.0, input.strataData.z);
                    float jointDistMeters = max(0.0, input.strataData.w - 2.0);

                    float organicWave = (Noise2D(float2(horizArcCoord * 0.18, posWS.y * 0.14 + 3.1)) - 0.5) * lerp(0.46, 0.20, _CreviceMossStrength);
                    float rockWarp = (rockGray - 0.76) * 0.24 + (microLum - 0.5) * 0.14 + organicWave;
                    float basePinch = smoothstep(0.42, 0.84, Noise2D(float2(horizArcCoord * 0.11, posWS.y * 0.19)));
                    float seamPinch = lerp(basePinch, lerp(0.78, 1.0, basePinch), saturate(_CreviceMossStrength * 1.25));
                    float botCrevice = smoothstep(0.16, 0.0, yInBedMeters + rockWarp * 0.65) * seamPinch;
                    float topCrevice = smoothstep(0.09, 0.0, yToTopMeters - rockWarp * 0.65) * seamPinch;
                    majorSeam = max(botCrevice * 0.92, topCrevice * 0.62);

                    ledgeHighlight = smoothstep(0.32, 0.03, yToTopMeters) * smoothstep(0.005, 0.045, yToTopMeters) * seamPinch * lerp(0.28, 0.44, _CreviceMossStrength);

                    // 厚岩盘内部断续不规则水平劈理层纹
                    float subWarp = (Noise2D(float2(horizArcCoord * 0.26, posWS.y * 0.42)) - 0.5) * 0.32 + rockWarp * 0.85;
                    float subCoord = (yInBedMeters + subWarp) * lerp(0.88, 1.85, _CreviceMossStrength);
                    float subIdx = floor(subCoord);
                    float subFrac = frac(subCoord);
                    float subMask = smoothstep(lerp(0.48, 0.26, _CreviceMossStrength), 0.78, Noise2D(float2(horizArcCoord * 0.22 + subIdx * 3.7, subIdx * 2.3)))
                                  * smoothstep(0.14, 0.34, yInBedMeters)
                                  * smoothstep(0.14, 0.34, yToTopMeters);
                    subCleavageSeam = smoothstep(0.07, 0.0, min(subFrac, 1.0 - subFrac)) * subMask * lerp(0.52, 0.72, _CreviceMossStrength);

                    // 斜向与竖向块间断裂缝
                    float jointPresence = smoothstep(lerp(0.52, 0.28, _CreviceMossStrength), 0.82, Noise2D(float2(horizArcCoord * 0.18, posWS.y * 0.22 + 7.3)));
                    float jointMask = smoothstep(0.04, 0.18, yInBedMeters) * smoothstep(0.04, 0.18, yToTopMeters) * jointPresence;
                    vertBlockJoint = smoothstep(0.12, 0.0, jointDistMeters + rockWarp * 0.55) * jointMask * lerp(0.32, 0.68, _CreviceMossStrength);

                    slabTone = lerp(lerp(0.91, 0.84, _CreviceMossStrength), lerp(1.09, 1.18, _CreviceMossStrength), vertBlockTone);
                }
                else
                {
                    float macroCell = floor((posWS.x + posWS.z) * 0.042 + (Noise2D(posWS.xz * 0.025) - 0.5) * 0.6);
                    float faultShift = (Hash12(float2(macroCell, 17.3)) - 0.5) * 1.35;
                    float naturalUndul = (Noise2D(float2((posWS.x - posWS.z) * 0.11, posWS.y * 0.09)) - 0.5) * 0.85 + (rockGray - 0.82) * 0.65;
                    float bedCoord = (posWS.y + faultShift + naturalUndul) * 0.38;
                    float bedIdx = floor(bedCoord);
                    float bedFrac = frac(bedCoord);

                    float seamPresence = smoothstep(0.36, 0.78, Noise2D(float2(horizArcCoord * 0.65 + bedIdx * 3.1, bedIdx * 1.7)));
                    majorSeam = smoothstep(0.10, 0.0, bedFrac) * seamPresence * 0.78;
                    ledgeHighlight = smoothstep(0.86, 0.98, bedFrac) * seamPresence * 0.24;

                    float stagCoord = (posWS.x * 0.075 - posWS.z * 0.070) + posWS.y * 0.025 + Hash12(float2(bedIdx, 53.7)) * 7.3 + naturalUndul * 0.28;
                    float stagCell = floor(stagCoord);
                    float stagFrac = frac(stagCoord);
                    float jPres = smoothstep(0.38, 0.76, Hash12(float2(stagCell, bedIdx * 3.1)));
                    vertBlockJoint = smoothstep(0.05, 0.0, min(stagFrac, 1.0 - stagFrac)) * jPres * 0.65;
                    float baseSlabHash = Hash12(float2(stagCell, bedIdx));
                    slabTone = lerp(0.84, 1.16, isSculptedRidgeMesh ? lerp(baseSlabHash, vertBlockTone, 0.36) : baseSlabHash);
                }

                // 强化扫描贴图深裂隙暗部与块间节理阴影，使远近岩石均具备概念图级别的深邃体积感
                float texCrack = smoothstep(0.68, 0.24, rockGray) * 0.48 + smoothstep(0.36, 0.08, microLum) * 0.42;
                float crevice = saturate((majorSeam + subCleavageSeam + vertBlockJoint + texCrack) * sideMask * _StrataStrength + (1.0 - vertCavityAO) * 0.56);

                // 强化水平岩层上沿受光斜面与层缝下切阴影法线，使漫射阴天下倾斜板岩阶依然棱角分明
                float strataNormalY = (ledgeHighlight * 1.85 - majorSeam * 0.72 - subCleavageSeam * 0.34) * sideMask * _StrataStrength;
                float3 nrmOffset = SampleMultiScalePhotoscannedNormal(posWS, blendW, macroPatch);
                float3 N = normalize(geomN + nrmOffset + float3(0.0, strataNormalY, 0.0));

                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(N, mainLight.direction));
                float shadowAtten = lerp(0.38, 1.0, mainLight.shadowAttenuation);

                float sunFactor = saturate(ndotl * shadowAtten * 1.15);
                float preMossAllow = isFrontFace
                    ? ((hasProcStrata || isSculptedRidgeMesh) ? input.vertColor.a : smoothstep(0.93, 0.98, geomN.y))
                    : 0.0;
                float upShelfMask = smoothstep(0.32, 0.86, N.y) * saturate(1.0 - preMossAllow);
                float3 rockTint = lerp(_RockColor.rgb, _WarmRockColor.rgb, max(sunFactor * 0.56, upShelfMask * 0.34));

                float3 baseRock = rockTint * rockTex * slabTone;
                baseRock *= (1.0 + ledgeHighlight * sideMask * 0.95 + upShelfMask * 0.08);
                baseRock = lerp(baseRock, _RockShadowTint.rgb, crevice * 0.94);

                // 默认仅高海拔封顶台面允许青苔；当_CreviceMossStrength>0（幽暗潮湿窄峡谷模式）时，允许沿水平岩层挑台、裂缝与中下部湿润石壁滋生深暗潮苔！
                float2 mossUV = posWS.xz * 0.45 + float2(0.0, posWS.y * 0.22);
                float3 mossTex = SAMPLE_TEXTURE2D(_MossMap, sampler_MossMap, mossUV).rgb;
                float3 mossNrmTS = UnpackNormal(SAMPLE_TEXTURE2D(_MossNormalMap, sampler_MossNormalMap, mossUV));
                float plateauAllow = preMossAllow;
                float crownMoss = plateauAllow * smoothstep(_MossThreshold, min(0.99, _MossThreshold + 0.08), geomN.y + (microLum - 0.5) * 0.06);

                float gorgeMossPatch = Noise2D(float2(horizArcCoord * 0.48, posWS.y * 0.42 + 2.7)) * 0.65
                                     + Noise2D(float2(horizArcCoord * 1.35 + 1.3, posWS.y * 1.15)) * 0.35;
                float gorgeHeightMask = 1.0 - smoothstep(2.5, 16.5, posWS.y);
                float shelfOrCrevice = max(smoothstep(0.24, 0.72, N.y), saturate(majorSeam * 0.95));
                float gorgeWallMoss = _CreviceMossStrength * shelfOrCrevice * smoothstep(0.46, 0.78, gorgeMossPatch) * lerp(0.45, 1.0, gorgeHeightMask);
                float mossMask = saturate(max(crownMoss, gorgeWallMoss));

                float3 albedo = lerp(baseRock, mossTex * _MossColor.rgb * 1.22, mossMask);
                N = normalize(lerp(N, normalize(geomN + float3(mossNrmTS.x, 0.0, mossNrmTS.y) * 0.75), mossMask * 0.60));

                float3 directLight = mainLight.color * (ndotl * shadowAtten);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 halfDir = normalize(mainLight.direction + viewDirWS);

                // 垂直岩壁顺雨水浸润的深暗湿痕与严格受岩石折面法线调制的真实一线天天光水膜高光（杜绝脱离法线的白色竖条纹！）
                float seepPatch = Noise2D(float2(horizArcCoord * 0.38, posWS.y * 0.16)) * 0.65
                                + Noise2D(float2(horizArcCoord * 1.15 + 3.4, posWS.y * 0.45)) * 0.35;
                float seepStreak = smoothstep(0.46, 0.82, seepPatch) * sideMask * (1.0 - mossMask);
                float baseWetRise = (1.0 - smoothstep(0.2, 3.0, posWS.y)) * smoothstep(0.12, 0.35, _WetSheen);

                float effSmooth = saturate(_Smoothness + seepStreak * _WetSheen * 0.45 + baseWetRise * 0.20);
                float spec = pow(saturate(dot(N, halfDir)), 28.0) * effSmooth * (1.0 - mossMask * 0.85) * shadowAtten * 0.32;

                // 仅当湿润岩石折面法线N实际朝向头顶一线天天光半角方向时才产生清冷镜面反光，呈现概念图2碎裂湿板岩折面水光！
                float3 topSlitDir = normalize(float3(0.0, 0.92, 0.0) - viewDirWS * 0.25);
                float3 topSlitHalf = normalize(topSlitDir + viewDirWS);
                float slitSpec = pow(saturate(dot(N, topSlitHalf)), 18.0) * (0.28 + 0.72 * seepStreak) * (1.0 - mossMask * 0.85) * (1.0 - crevice * 0.75);
                float shelfSkyGlaze = smoothstep(0.18, 0.72, N.y) * (1.0 - mossMask * 0.70) * (1.0 - crevice * 0.65) * 0.24;
                float fresnel = pow(1.0 - saturate(dot(N, viewDirWS)), 3.6) * saturate(0.25 + 0.75 * N.y);
                float3 wetSkySheen = float3(0.72, 0.79, 0.87) * (_WetSheen * (0.14 * fresnel + shelfSkyGlaze + 0.85 * slitSpec));
                albedo *= lerp(1.0, 0.68, saturate(seepStreak * _WetSheen * 1.85 + baseWetRise * 0.42));

                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, posWS);
                    directLight += addLight.color * (saturate(dot(N, addLight.direction)) * addLight.distanceAttenuation * addLight.shadowAttenuation);
                }
                #endif

                float ao = vertCavityAO * lerp(1.0, 0.52, crevice);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                float2 ssUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ssUV);
                ao *= aoFactor.indirectAmbientOcclusion;
                #endif

                // 阴云天穹全向漫射与倾斜板岩挑台天光勾边：确保背光峭壁仍清晰呈现冷蓝灰阶梯岩层与深岩缝立体明暗对比，绝不死黑成一团煤影
                float skyHemisphere = 0.78 + 0.36 * saturate(N.y * 0.65 + 0.35)
                                    + 0.18 * abs(dot(N.xz, float2(-0.62, 0.78)))
                                    + 0.15 * saturate(dot(N, viewDirWS));
                float backlitMask = 1.0 - smoothstep(-0.05, 0.28, dot(geomN, mainLight.direction));
                float3 baseOvercast = lerp(float3(0.31, 0.34, 0.39), float3(0.47, 0.51, 0.57), saturate(N.y * 0.60 + 0.40));
                float3 brightShadedOvercast = lerp(float3(0.47, 0.51, 0.58), float3(0.71, 0.76, 0.83), saturate(N.y * 0.56 + 0.44));
                float3 minOvercastSky = isSculptedRidgeMesh
                    ? lerp(float3(0.54, 0.58, 0.65), float3(0.74, 0.79, 0.86), saturate(N.y * 0.55 + 0.45))
                    : ((isBakedSculptedFacade || hasProcStrata)
                        ? lerp(baseOvercast, brightShadedOvercast, isBakedSculptedFacade ? 1.0 : backlitMask)
                        : baseOvercast);
                float3 ambient = max(SampleSH(N), minOvercastSky) * skyHemisphere * ao;
                if (isBakedSculptedFacade || (hasProcStrata && backlitMask > 0.01))
                {
                    // 为背光朝北或朝西的凹凸块状石壁补充高斜向阴云天穹侧光，并受深凹槽环境光遮蔽调制，使外凸岩柱亮面与内凹深缝形成鲜明立体对比
                    float3 skySideKeyA = normalize(float3(-0.62, 0.52, -0.59));
                    float3 skySideKeyB = normalize(float3(0.54, 0.56, 0.63));
                    float sideCatch = max(saturate(dot(N, skySideKeyA)), saturate(dot(N, skySideKeyB)) * 0.88);
                    float reliefGate = pow(saturate(vertCavityAO), 1.45);
                    float fillWeight = isBakedSculptedFacade ? 0.48 : (0.44 * backlitMask);
                    directLight = max(directLight, mainLight.color * (sideCatch * reliefGate * fillWeight));
                }
                else if (isSculptedRidgeMesh)
                {
                    // 阴云峡谷半向漫射天光补光：使背阳北向与西向绝壁同样呈现参考图5清晰明快的冷银灰块状折面对比，不陷入死黑背影
                    float wrapSun = saturate(dot(N, mainLight.direction) * 0.45 + 0.55);
                    directLight = max(directLight, mainLight.color * (wrapSun * 0.34));
                }
                float3 finalColor = albedo * (ambient + directLight * lerp(0.54, 1.0, vertCavityAO)) + spec * mainLight.color + wetSkySheen * lerp(0.45, 1.0, ao);
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull [_Cull]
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
            Cull [_Cull]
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
            Cull [_Cull]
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

            half4 DepthNormalsFrag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 nws = IS_FRONT_VFACE(facing, input.normalWS, -input.normalWS);
                return half4(NormalizeNormalPerPixel(nws), 0.0);
            }
            ENDHLSL
        }
    }
}
