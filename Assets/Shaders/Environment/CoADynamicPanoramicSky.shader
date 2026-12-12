// 《灰烬墓地》分层动态等距柱状全景天空盒着色器：
// 1. 通过 _MaskFlowTex.r 静态保护遮罩将法姆·亚兹拉崩裂石殿、洛斯里克王城尖塔、断拱桥与360度远山锁定在原位，杜绝流场拉伸建筑；
// 2. 通过 _MaskFlowTex.gb 椭圆透视涡流场执行双相位循环流场映射（Dual-Phase FlowMap），驱动风暴气旋围绕神殿持续缓慢盘旋；
// 3. 在三维球面穹顶无奇点空间叠加双层差速平流阴云（零天顶极点褶皱），并沿 _MaskFlowTex.a 在神殿腰部与远山王城山谷拂过动态流雾薄纱。
Shader "DarkSouls/Environment/CoADynamicPanoramicSky"
{
    Properties
    {
        _MainTex ("全景天空盒底图", 2D) = "gray" {}
        _MaskFlowTex ("建筑保护遮罩与风暴流场贴图(R锁定/GB流向/A前景流雾)", 2D) = "black" {}
        _CloudNoiseTex ("四通道无缝分形流云噪声贴图", 2D) = "gray" {}
        _Tint ("天空色调(Linear空间0.5为原色)", Color) = (0.50, 0.50, 0.50, 1.0)
        _Exposure ("曝光系数", Range(0.2, 3.0)) = 1.017
        _Rotation ("水平旋转角度", Range(0.0, 360.0)) = 0.0

        [Header(Storm Vortex Flow)]
        _VortexFlowSpeed ("风暴气旋双相位循环频率", Range(0.0, 0.25)) = 0.042
        _VortexFlowAmplitude ("风暴气旋UV卷动幅度", Range(0.0, 0.12)) = 0.046

        [Header(Overcast Sky Dome Drift)]
        _DomeCloudSpeed1 ("主层漫天阴云平流速度(XY)", Vector) = (0.0045, 0.0016, 0.0, 0.0)
        _DomeCloudSpeed2 ("次层翻涌云絮差速(XY)", Vector) = (0.0072, -0.0021, 0.0, 0.0)
        _DomeCloudStrength ("天顶动态阴云翻涌混合强度", Range(0.0, 1.0)) = 0.42

        [Header(Horizon and Temple Mist Veil)]
        _MistDriftSpeed ("山谷与残殿前景流雾速度", Float) = 0.011
        _MistStrength ("前景流雾拂过浓度", Range(0.0, 1.0)) = 0.52
        _MistColor ("前景流雾银灰色调", Color) = (0.71, 0.75, 0.80, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "DynamicPanoramicSkybox"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);        SAMPLER(sampler_MainTex);
            TEXTURE2D(_MaskFlowTex);    SAMPLER(sampler_MaskFlowTex);
            TEXTURE2D(_CloudNoiseTex);  SAMPLER(sampler_CloudNoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _DomeCloudSpeed1;
                float4 _DomeCloudSpeed2;
                float4 _MistColor;
                float _Exposure;
                float _Rotation;
                float _VortexFlowSpeed;
                float _VortexFlowAmplitude;
                float _DomeCloudStrength;
                float _MistDriftSpeed;
                float _MistStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
            };

            // 绕世界Y轴旋转天空盒方向，与Unity内置Skybox/Panoramic保持完全一致的方位角定义。
            float3 RotateAroundYInDegrees(float3 dir, float degrees)
            {
                float alpha = degrees * PI / 180.0;
                float sina, cosa;
                sincos(alpha, sina, cosa);
                float2x2 m = float2x2(cosa, -sina, sina, cosa);
                return float3(mul(m, dir.xz), dir.y).xzy;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 rotated = RotateAroundYInDegrees(input.positionOS.xyz, _Rotation);
                output.positionCS = TransformObjectToHClip(rotated);
                output.viewDirWS = input.positionOS.xyz;
                return output;
            }

            // 将三维单位视线方向映射为等距柱状全景UV（u=0.5为+X正东，u=0/1为-X正西，v=0.5为地平线，v=1为天顶）。
            float2 DirectionToPanoramicUV(float3 dir)
            {
                float latitude = acos(clamp(dir.y, -1.0, 1.0));
                float longitude = atan2(dir.z, dir.x);
                return float2(0.5 - longitude / (2.0 * PI), 1.0 - latitude / PI);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirWS);
                float2 uv = DirectionToPanoramicUV(dir);
                float timeSec = _Time.y;

                // 使用LOD 0显式采样，彻底消除atan2在u=0/1(-X正西方)跳变引发的硬件偏导数Mipmap灰线接缝。
                half4 maskFlow = SAMPLE_TEXTURE2D_LOD(_MaskFlowTex, sampler_MaskFlowTex, uv, 0);
                float staticHold = maskFlow.r;
                float2 flowVec = (maskFlow.gb * 2.0 - 1.0) * (1.0 - staticHold);
                float mistMask = maskFlow.a;

                half3 staticSky = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;

                // 1. 风暴气旋与中空云层：双相位循环流场映射（加入空间低频相位偏移消除全屏同步呼吸脉动）
                float phaseJitter = SAMPLE_TEXTURE2D_LOD(_CloudNoiseTex, sampler_CloudNoiseTex, float2(uv.x * 3.0, uv.y * 1.5), 0).a * 0.28;
                float cycle = timeSec * _VortexFlowSpeed + phaseJitter;
                float phase0 = frac(cycle);
                float phase1 = frac(cycle + 0.5);
                float triWeight = smoothstep(0.05, 0.95, abs(phase0 * 2.0 - 1.0));

                float2 velUV = float2(flowVec.x * _VortexFlowAmplitude, flowVec.y * _VortexFlowAmplitude * 0.52);
                float2 uv0 = float2(frac(uv.x - velUV.x * (phase0 - 0.25) + 1.0), clamp(uv.y - velUV.y * (phase0 - 0.25), 0.002, 0.998));
                float2 uv1 = float2(frac(uv.x - velUV.x * (phase1 - 0.25) + 1.0), clamp(uv.y - velUV.y * (phase1 - 0.25), 0.002, 0.998));

                // 若回溯采样点误入静态建筑核内部，自动回退至当前静态采样以防建筑边缘出现重影鬼影
                float hold0 = SAMPLE_TEXTURE2D_LOD(_MaskFlowTex, sampler_MaskFlowTex, uv0, 0).r;
                float hold1 = SAMPLE_TEXTURE2D_LOD(_MaskFlowTex, sampler_MaskFlowTex, uv1, 0).r;
                uv0 = lerp(uv0, uv, hold0);
                uv1 = lerp(uv1, uv, hold1);

                half3 flowCol0 = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv0, 0).rgb;
                half3 flowCol1 = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv1, 0).rgb;
                half3 flowedSky = lerp(flowCol0, flowCol1, triWeight);

                // 静态保护区（神殿石柱、王城尖塔、断拱桥、远山山体）100%锁定原始锐利像素
                half3 skyCol = lerp(flowedSky, staticSky, staticHold);

                // 2. 高空至天顶三维球面穹顶动态平流阴云（无极点奇点投影，抬头看90度天顶完全平滑连续流动）
                float elevDeg = asin(clamp(dir.y, -1.0, 1.0)) * (180.0 / PI);
                float domeMask = smoothstep(13.0, 36.0, elevDeg) * (1.0 - staticHold);
                if (domeMask > 0.002 && _DomeCloudStrength > 0.001)
                {
                    float2 domePos = dir.xz / max(dir.y + 0.40, 0.22);
                    float2 dUV1 = domePos * 0.26 + _DomeCloudSpeed1.xy * timeSec;
                    float2 dUV2 = domePos * 0.54 + _DomeCloudSpeed2.xy * timeSec;

                    half4 n1 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, dUV1);
                    half4 n2 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, dUV2);

                    float dynamicCloud = n1.r * 0.62 + n2.g * 0.38;
                    // 以柔和明暗调制与银灰云层叠合，既赋予漫天阴云真实平流翻涌感，又不破坏底图风暴大光影结构
                    float cloudDelta = (dynamicCloud - 0.50) * 0.30;
                    half3 cloudTint = lerp(half3(0.45, 0.49, 0.54), half3(0.68, 0.72, 0.76), saturate(dynamicCloud));
                    skyCol = lerp(skyCol, skyCol * (1.0 + cloudDelta) * 0.65 + cloudTint * 0.35, domeMask * _DomeCloudStrength);
                }

                // 3. 远山山谷、王城断拱桥与法姆·亚兹拉残殿下半身的前景飘拂流雾薄纱
                if (mistMask > 0.003 && _MistStrength > 0.001)
                {
                    // 在风暴区顺着漩涡切向流动，在远山王城带顺着海风水平缓缓飘移
                    float2 localDrift = float2(_MistDriftSpeed, 0.0012) + flowVec * 0.014;
                    float2 mUV1 = float2(uv.x * 5.0 - timeSec * localDrift.x, uv.y * 6.5 - timeSec * localDrift.y);
                    float2 mUV2 = float2(uv.x * 8.0 - timeSec * localDrift.x * 1.42 + 0.37, uv.y * 9.0 + timeSec * 0.0018);

                    float wisp1 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, mUV1).b;
                    float wisp2 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, mUV2).a;
                    float mistWave = smoothstep(0.28, 0.84, wisp1 * 0.68 + wisp2 * 0.32);

                    float mistAlpha = saturate(mistMask * mistWave * _MistStrength);
                    skyCol = lerp(skyCol, _MistColor.rgb, mistAlpha);
                }

                #ifdef UNITY_COLORSPACE_GAMMA
                half3 colorSpaceDouble = half3(2.0, 2.0, 2.0);
                #else
                half3 colorSpaceDouble = half3(4.59479380, 4.59479380, 4.59479380);
                #endif
                half3 finalCol = skyCol * _Tint.rgb * colorSpaceDouble * _Exposure;
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Skybox/Panoramic"
}
