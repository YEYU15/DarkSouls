// 《灰烬墓地》主岛深渊3D软边流动云海着色器：
// 在HeightFog均匀雾底之上绘制缓慢起伏流淌的立体深渊云浪层，接触悬崖岩壁处通过相机深度图自动柔和消隐（零硬切白边），
// 并在远端平滑衰减归零以无缝汇入HeightFogController银灰雾海。
Shader "DarkSouls/Environment/CoAAbyssFlowingCloudSea"
{
    Properties
    {
        _CloudNoiseTex ("四通道无缝分形流云噪声贴图", 2D) = "gray" {}
        _PeakColor ("受光云峰银白色调", Color) = (0.80, 0.84, 0.88, 1.0)
        _ValleyColor ("背光云谷冷蓝灰色调", Color) = (0.57, 0.62, 0.68, 1.0)
        _FogMergeColor ("远端汇入雾海颜色", Color) = (0.73, 0.77, 0.82, 1.0)
        _CloudScale ("世界空间云团纹理尺度", Float) = 0.0058
        _FlowVelocity1 ("主云层世界流动速度(XZ)", Vector) = (0.016, 0.006, 0.0, 0.0)
        _FlowVelocity2 ("次云层翻涌错动速度(XZ)", Vector) = (0.010, -0.009, 0.0, 0.0)
        _WaveHeight ("云浪三维起伏波高(米)", Range(0.0, 4.0)) = 1.65
        _Opacity ("云层最大不透明度", Range(0.0, 1.0)) = 0.38
        _SoftDepthDistance ("接触悬崖岩壁软消隐距离(米)", Range(0.5, 25.0)) = 9.5
        _FadeStartDist ("远端汇入雾海起始距离(米)", Float) = 155.0
        _FadeEndDist ("远端完全消隐距离(米)", Float) = 375.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-20"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AbyssFlowingCloudSea"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CloudNoiseTex);
            SAMPLER(sampler_CloudNoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _PeakColor;
                float4 _ValleyColor;
                float4 _FogMergeColor;
                float4 _FlowVelocity1;
                float4 _FlowVelocity2;
                float _CloudScale;
                float _WaveHeight;
                float _Opacity;
                float _SoftDepthDistance;
                float _FadeStartDist;
                float _FadeEndDist;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos   : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                half4 vertexColor : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 wp = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y;

                // 缓慢移动的三维云浪起伏，使深渊云海具有立体涌动体积感
                float wave1 = sin(wp.x * 0.042 + t * 0.32) * cos(wp.z * 0.036 + t * 0.24);
                float wave2 = sin((wp.x - wp.z) * 0.025 - t * 0.19);
                wp.y += (wave1 * 0.65 + wave2 * 0.35) * _WaveHeight;

                output.worldPos = wp;
                output.positionCS = TransformWorldToHClip(wp);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.vertexColor = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float edgeMask = input.vertexColor.a;
                if (edgeMask <= 0.002)
                {
                    discard;
                }

                float3 camVec = input.worldPos - _WorldSpaceCameraPos.xyz;
                float dist = length(camVec);
                float distFade = 1.0 - smoothstep(_FadeStartDist, _FadeEndDist, dist);
                if (distFade <= 0.002)
                {
                    return half4(_FogMergeColor.rgb, 0.0);
                }

                // 视线接近水平掠射时平滑消隐，防止薄云层在极低俯角露出平面感
                float3 viewDir = camVec / max(dist, 1e-4);
                float grazingFade = smoothstep(0.02, 0.14, abs(viewDir.y));

                // 采样相机深度图，在接触悬崖山石表面9.5米内丝滑淡出为零，彻底根除岩壁切边白线
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                bool isSky = rawDepth <= 1e-7;
                #else
                bool isSky = rawDepth >= 1.0 - 1e-7;
                #endif

                float softDepthFade = 1.0;
                if (!isSky)
                {
                    float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEyeDepth = input.screenPos.w;
                    float depthDiff = sceneEyeDepth - fragEyeDepth;
                    if (depthDiff <= 0.0)
                    {
                        return half4(_FogMergeColor.rgb, 0.0);
                    }
                    softDepthFade = smoothstep(0.0, _SoftDepthDistance, depthDiff);
                }

                float t = _Time.y;
                float2 baseXZ = input.worldPos.xz * _CloudScale;
                float2 uv1 = baseXZ - _FlowVelocity1.xy * t;
                float2 uv2 = baseXZ * 1.73 - _FlowVelocity2.xy * t + float2(0.29, 0.47);
                float2 uv3 = baseXZ * 0.62 - (_FlowVelocity1.xy * 0.65) * t;

                half4 n1 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, uv1);
                half4 n2 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, uv2);
                half4 n3 = SAMPLE_TEXTURE2D(_CloudNoiseTex, sampler_CloudNoiseTex, uv3);

                // 双层差速云团交织翻涌 + 丝缕边缘消融，消除单图刚性平移感
                float density = n1.r * 0.48 + n2.g * 0.34 + n3.b * 0.18;
                density = smoothstep(0.26, 0.80, density - (1.0 - n2.a) * 0.10);

                // 模拟来自西南上方主太阳光的云顶漫射明暗层次，并在远端渐融于HeightFog银灰雾色
                float ridgeLight = saturate(n1.r * 0.55 + n2.g * 0.45);
                half3 cloudCol = lerp(_ValleyColor.rgb, _PeakColor.rgb, smoothstep(0.22, 0.82, ridgeLight));
                cloudCol = lerp(cloudCol, _FogMergeColor.rgb, smoothstep(_FadeStartDist * 0.65, _FadeEndDist, dist) * 0.72);

                float alpha = saturate(density * _Opacity * edgeMask * distFade * grazingFade * softDepthFade);
                return half4(cloudCol, alpha);
            }
            ENDHLSL
        }
    }
}
