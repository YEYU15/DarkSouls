// 武器选型展示使用原色贴图，配以固定的柔和照明，便于在不同场景光照下比较纹样。
Shader "EnemyPreview/Weapon ORM"
{
    Properties
    {
        Texture2D_F892CEB7 ("Color", 2D) = "white" {}
        [Normal] Texture2D_BD29A88 ("Normal", 2D) = "bump" {}
        Texture2D_42B296A ("ORM", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
        _MetalOnly ("Separate metallic map", Float) = 0
        [Toggle(_W16_BLADE_HEAT)] _BladeHeatEnabled ("启用剑刃发光", Float) = 0
        [NoScaleOffset] _BladeHeatMask ("剑刃发光遮罩", 2D) = "black" {}
        [HDR] _BladeHeatColor ("剑刃高温颜色", Color) = (2.25, 0.72, 0.12, 1)
        [PerRendererData] _Ignition ("点燃进度", Range(0,1)) = 0
        [PerRendererData] _BladeHeatAxis ("刃根与刃长倒数", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _W16_BLADE_HEAT
            #include "UnityCG.cginc"

            sampler2D Texture2D_F892CEB7;
            float4 Texture2D_F892CEB7_ST;
            sampler2D Texture2D_BD29A88;
            float4 Texture2D_BD29A88_ST;
            sampler2D Texture2D_42B296A;
            float4 Texture2D_42B296A_ST;
            half _Cutoff;
            half _MetalOnly;
            #if defined(_W16_BLADE_HEAT)
            sampler2D _BladeHeatMask;
            half4 _BladeHeatColor;
            float _Ignition;
            float4 _BladeHeatAxis;
            #endif

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 tangent : TEXCOORD2;
                half3 bitangent : TEXCOORD3;
                #if defined(_W16_BLADE_HEAT)
                float alongBlade : TEXCOORD4;
                float acrossBlade : TEXCOORD5;
                #endif
            };

            Varyings Vert(appdata_full vertex)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex.vertex);
                // 直接使用模型的第一套 UV，以便保留素材包原属性名和各贴图自己的缩放。
                output.uv = vertex.texcoord.xy;
                output.normal = UnityObjectToWorldNormal(vertex.normal);
                output.tangent = UnityObjectToWorldDir(vertex.tangent.xyz);
                output.bitangent = cross(output.normal, output.tangent) * (vertex.tangent.w * unity_WorldTransformParams.w);
                #if defined(_W16_BLADE_HEAT)
                // 将剑身坐标换成与薄火相同的方向：刃根为 0，剑尖为 1。
                output.acrossBlade = (vertex.vertex.x - _BladeHeatAxis.z) * _BladeHeatAxis.w;
                output.alongBlade = saturate((_BladeHeatAxis.x - vertex.vertex.y) * _BladeHeatAxis.y);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                fixed4 color = tex2D(Texture2D_F892CEB7, TRANSFORM_TEX(input.uv, Texture2D_F892CEB7));
                clip(color.a - _Cutoff);

                half3 detailNormal = UnpackNormal(tex2D(Texture2D_BD29A88, TRANSFORM_TEX(input.uv, Texture2D_BD29A88)));
                half3 normal = normalize(detailNormal.x * input.tangent + detailNormal.y * input.bitangent +
                    detailNormal.z * input.normal);
                half facing = saturate(dot(normal, half3(-0.30, 0.67, 0.68)));
                // 保留少量法线与遮蔽的明暗，方便看形状。独立金属图不参与遮蔽。
                half occlusion = tex2D(Texture2D_42B296A, TRANSFORM_TEX(input.uv, Texture2D_42B296A)).r;
                half shade = lerp(0.85, 1.12, facing) * lerp(0.94, 1, max(occlusion, _MetalOnly));
                half3 result = color.rgb * shade;
                #if defined(_W16_BLADE_HEAT)
                // 遮罩贴在刃面原有的 UV 上，按剑火的进度从刃根向剑尖点亮。
                half mask = tex2D(_BladeHeatMask, input.uv).r;
                float behindFront = _Ignition * 1.10 - input.alongBlade;
                half lit = smoothstep(0.0, 0.09, behindFront);
                half crest = lit * (1.0 - smoothstep(0.08, 0.22, behindFront));
                crest *= 1.0 - smoothstep(0.80, 1.0, _Ignition);

                // 让高温铺过刃根附近的刃面。往剑尖退成暗红，遮罩仍保留左右刃口的冷热差。
                half hotSpan = smoothstep(.022,.14,input.alongBlade) * (1.0 - .76*smoothstep(.34,.91,input.alongBlade)) *
                    (1.0 - smoothstep(.96,1.0,input.alongBlade));
                // 两道错开的亮纹沿刃向剑尖移动。最暗时仍保留热底，避免剑的中段突然熄灭。
                float phase = input.alongBlade * 21.0 - _Time.y * 5.4;
                half current = .5 + .5*sin(phase + .85*sin(phase*.57 + mask*2.1));
                // 遮罩最白处紧贴钢刃外边。把亮芯收向内侧，边缘保留较暗的红热。
                float width = .0332 * (1 - exp2(-4.4 * (1 - input.alongBlade))) + .0022 * (1 - input.alongBlade);
                float x = input.acrossBlade / max(width,.0001);
                float along = input.alongBlade;
                // 宽面上的热斑随钢材纹样缓慢明暗变化。两侧错开，剑脊和暗槽之间能看见底色。
                float wobble = .50 + .50*sin(along*13.7 + x*1.74 + .48*sin(along*27 - x*2.8) - _Time.y*.58);
                float streak = .50 + .50*sin(along*22.1 - x*2.42 + mask*1.9 + _Time.y*.34);
                float patch = smoothstep(.31,.85,.62*wobble+.38*streak);
                float faceMask = smoothstep(.008,.082,along)*(1-smoothstep(.90,1,along))*(1-smoothstep(.85,1.12,abs(x)));
                float heat = saturate((.12+.62*patch+.19*mask+.11*hotSpan*current)*faceMask);
                half3 heatColor = lerp(half3(.45,.028,.012),half3(1.18,.18,.032),smoothstep(.15,.62,heat));
                heatColor = lerp(heatColor,_BladeHeatColor.rgb,smoothstep(.73,.98,heat)*.72);
                half metalDetail = .30 + .60 * saturate(Luminance(color.rgb)*2.15) + .20*facing;
                result += heatColor * heat * lit * metalDetail * (.96+.30*crest);
                #endif
                return half4(result, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
