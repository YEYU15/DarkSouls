// 《灰烬墓地》近景随风飘灰与高空风暴微尘程序化软粒子着色器：
// 无需外部粒子贴图，按UV程序化生成带不规则边缘的灰烬薄片或高空微碎石剪影，并结合深度图实现接触地面与墙面的软粒子消隐。
Shader "DarkSouls/Effects/CoAAshMoteParticle"
{
    Properties
    {
        _BaseColor ("微粒主颜色与透明度", Color) = (0.64, 0.68, 0.73, 0.42)
        _SoftFade ("近物接触软消隐距离(米)", Range(0.05, 4.0)) = 0.45
        _EdgeSharpness ("边缘锐度(灰烬低/碎石高)", Range(1.0, 8.0)) = 2.2
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AshMoteSoftParticle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _SoftFade;
                float _EdgeSharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 程序化生成不规则扁薄余烬/碎石轮廓，避免生硬圆点或方片
                float2 p = input.uv * 2.0 - 1.0;
                float ang = atan2(p.y, p.x);
                float flakeWarp = 1.0 + 0.18 * sin(ang * 3.0 + input.color.r * 6.28) + 0.10 * cos(ang * 5.0);
                float r = length(float2(p.x * 1.18, p.y * 0.86)) * flakeWarp;
                float shapeAlpha = pow(saturate(1.0 - r), 1.0 / max(_EdgeSharpness * 0.5, 0.35));
                shapeAlpha *= smoothstep(1.0, 0.62, r);
                if (shapeAlpha <= 0.004)
                {
                    discard;
                }

                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                bool isSky = rawDepth <= 1e-7;
                #else
                bool isSky = rawDepth >= 1.0 - 1e-7;
                #endif

                float softFade = 1.0;
                if (!isSky)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float partEye = input.screenPos.w;
                    softFade = saturate((sceneEye - partEye) / max(_SoftFade, 0.05));
                }

                half4 col = _BaseColor * input.color;
                col.a = saturate(col.a * shapeAlpha * softFade);
                return col;
            }
            ENDHLSL
        }
    }
}
