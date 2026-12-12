Shader "EnemyEffects/Boss Left Eye Fire"
{
    Properties
    {
        [HDR] _CoreColor ("眼芯", Color) = (1.52, .35, .145, 1)
        [HDR] _GlowColor ("红色外焰", Color) = (.62, .014, .022, 1)
        [HideInInspector] _Eye ("绘制眼芯", Float) = 0
        [HideInInspector] _Fade ("死亡熄灭系数", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            Blend One One
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _CoreColor, _GlowColor;
            half _Eye;
            half _Fade;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.uv = input.texcoord.xy;
                float3 viewPosition = UnityObjectToViewPos(input.vertex);
                if (_Eye > .5)
                {
                    // 光晕朝向镜头，中心仍在兜帽内的左眼挂点。
                    viewPosition = UnityObjectToViewPos(float3(0,0,0));
                    viewPosition.xy += input.vertex.xy;
                }

                output.position = mul(UNITY_MATRIX_P, float4(viewPosition, 1));
                // 只前移比较用的深度。眼芯和尾根可以透过近处的帽布，屏幕位置仍来自真实挂点。
                float throughHood = _Eye > .5 ? 1 : 1 - smoothstep(.30, .90, output.uv.x);
                viewPosition.z = min(viewPosition.z + .23 * throughHood, -_ProjectionParams.y);
                float4 depth = mul(UNITY_MATRIX_P, float4(viewPosition, 1));
                output.position.z = depth.z * output.position.w / depth.w;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                if (_Eye > .5)
                {
                    float2 p = (uv * 2 - 1) * float2(1, 1.42);
                    float radius = dot(p, p);
                    half core = exp(-78 * radius);
                    half halo = exp(-8.5 * radius) * (1 - smoothstep(.47, 1, radius));
                    half intensity = .91 + .052 * sin(_Time.y * 6.1) + .038 * sin(_Time.y * 8.9 + .8);
                    return half4((_CoreColor.rgb * core + _GlowColor.rgb * halo * .63) * intensity * _Fade, 1);
                }

                // 细亮丝在暗红外焰里游动。边缘和末梢都淡到透明。
                float age = uv.x;
                float phase = age * 17 - _Time.y * 9;
                float bend = .19 * sin(phase) + .11 * sin(phase * 1.63 + .9);
                float across = uv.y * 2 - 1 - bend * age;
                half rim = 1 - smoothstep(.10, .81, abs(across));
                half thread = exp(-17 * across * across);
                half wisps = .65 + .23 * sin(phase) + .12 * sin(phase * 1.83);
                half fade = (1 - age) * (1 - smoothstep(.40, 1, age));
                half3 color = _GlowColor.rgb * rim * wisps + _CoreColor.rgb * thread * (1 - age) * .34;
                return half4(color * fade * _Fade, 1);
            }
            ENDCG
        }
    }
}
