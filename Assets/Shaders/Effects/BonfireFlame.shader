Shader "DarkSouls/Effects/BonfireFlame"
{
    Properties
    {
        [HDR] _CoreColor ("内焰亮金颜色", Color) = (2.55, 1.52, 0.46, 1)
        [HDR] _MidColor ("中焰金橙颜色", Color) = (1.68, 0.58, 0.10, 1)
        [HDR] _OuterColor ("外焰暗红琥珀颜色", Color) = (0.78, 0.14, 0.02, 1)
        _IgniteProgress ("点燃进度", Range(0, 1)) = 1
        _FlameTime ("不受暂停影响的时间", Float) = 0
        _TurbulenceSpeed ("火焰翻腾速度", Float) = 2.65
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
        }

        Pass
        {
            Name "BonfireFlame"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                // x: 当前火舌面片的随机相位偏移，y: 当前火舌面片的宽度与高度扰动系数
                float2 sheetData : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 sheetData : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
            half4 _CoreColor;
            half4 _MidColor;
            half4 _OuterColor;
            half _IgniteProgress;
            float _FlameTime;
            half _TurbulenceSpeed;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FlameFbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.54;
                sum += ValueNoise(p) * amp;
                p = p * 2.07 + float2(13.7, -7.3);
                amp *= 0.5;
                sum += ValueNoise(p) * amp;
                p = p * 2.11 + float2(-5.1, 19.4);
                amp *= 0.5;
                sum += ValueNoise(p) * amp;
                return sum;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 pos = input.positionOS.xyz;
                float h = saturate(input.uv.y);
                float t = _FlameTime * _TurbulenceSpeed + input.sheetData.x * 6.28318;

                // 顶部火舌随上升热气流左右轻微摇曳，底部锚定在炭木中心不漂移
                float swayX = sin(t * 1.45 + h * 4.2) * 0.045 * (h * h);
                float swayZ = cos(t * 1.28 + h * 3.7 + input.sheetData.x * 3.1) * 0.045 * (h * h);
                pos.x += swayX;
                pos.z += swayZ;

                output.positionHCS = TransformObjectToHClip(pos);
                output.uv = input.uv;
                output.sheetData = input.sheetData;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half ignite = saturate(_IgniteProgress);
                if (ignite <= 0.001h)
                {
                    return half4(0, 0, 0, 0);
                }

                float2 uv = input.uv;
                float h = saturate(uv.y);
                float centeredX = uv.x * 2.0 - 1.0;
                float phase = input.sheetData.x * 19.3;
                float t = _FlameTime * _TurbulenceSpeed;

                // 向上滚动的双层湍流噪声，塑造分叉舔舐螺旋残剑的火舌轮廓
                float2 flowUv1 = float2(centeredX * 2.1 + phase, h * 3.2 - t * 1.55);
                float2 flowUv2 = float2(centeredX * 3.8 - phase * 0.7, h * 5.4 - t * 2.35);
                float n1 = FlameFbm(flowUv1);
                float n2 = ValueNoise(flowUv2);
                float turb = n1 * 0.72 + n2 * 0.28;

                // 火焰宽度从炭堆底部圆润聚拢，向上逐渐收尖并被湍流撕裂出火舌分叉
                float lateralWarp = (turb - 0.5) * (0.42 + 0.55 * h);
                float distFromAxis = abs(centeredX + lateralWarp);
                float halfWidth = lerp(0.58, 0.06, pow(h, 0.82)) * input.sheetData.y;

                // 点燃瞬间火焰自下而上窜起
                float activeHeight = lerp(0.12, 1.02, ignite);
                float verticalMask = smoothstep(0.0, 0.11, h) * (1.0 - smoothstep(activeHeight * 0.45, activeHeight, h));
                float tongueMask = smoothstep(halfWidth, halfWidth * 0.16, distFromAxis);
                float breakup = smoothstep(0.24 + h * 0.42, 0.72, turb + (1.0 - h) * 0.36);

                half shape = saturate(verticalMask * tongueMask * breakup) * ignite;
                if (shape <= 0.002h)
                {
                    return half4(0, 0, 0, 0);
                }

                // 内核高温亮金白，中层金橙，外缘与火舌尖端过渡为琥珀暗红
                half coreFactor = saturate(smoothstep(halfWidth * 0.62, 0.0, distFromAxis) * (1.0 - h * 0.72) * (0.65 + 0.55 * turb));
                half midFactor = saturate(shape * 1.35);

                half3 flameRgb = lerp(_OuterColor.rgb, _MidColor.rgb, midFactor);
                flameRgb = lerp(flameRgb, _CoreColor.rgb, coreFactor);

                // 预乘Alpha输出：外焰柔和半透明，内焰高亮度突破1.0触发场景Bloom辉光
                half outAlpha = saturate(shape * 0.78);
                return half4(flameRgb * shape, outAlpha);
            }
            ENDHLSL
        }
    }
}
