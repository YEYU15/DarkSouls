Shader "EnemyEffects/Boss Blade Ember"
{
    Properties
    {
        _Brightness ("火星亮度", Range(0, 4)) = 2
        [Toggle(_SMOLDER_SHEET)] _UseSheet ("使用火舌序列图", Float) = 0
        [NoScaleOffset] _FlameSheet ("火舌灰度图", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _SMOLDER_SHEET
            #include "UnityCG.cginc"

            half _Brightness;
            sampler2D _FlameSheet;

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 粒子系统按寿命更新顶点色，并把面片沿飞行方向拉长。
            Varyings Vert(appdata_full vertex)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex.vertex);
                output.color = vertex.color;
                output.uv = vertex.texcoord.xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(_SMOLDER_SHEET)
                half mask = tex2D(_FlameSheet, input.uv).r;
                half haze = smoothstep(.012,.38,mask);
                half opacity = (mask*.74 + haze*.23) * input.color.a;
                half3 fire = lerp(half3(.71,.035,.011),half3(1.50,.48,.10), smoothstep(.23,.98,mask));
                return half4(fire * input.color.rgb * opacity * _Brightness, opacity);
                #else
                // 中间是小而亮的火星，两端和四周都淡到透明。
                float2 offset = input.uv * 2.0 - 1.0;
                float radius = dot(offset, offset);
                half halo = 1.0 - smoothstep(.035, .98, radius);
                half core = 1.0 - smoothstep(.0009, .013, radius);
                // 灰度图打散周围的红雾，火星随速度拉长，外缘淡到完全透明。
                half grains = tex2D(_FlameSheet, (input.uv + float2(2,1)) * .25).r;
                half ash = halo * (.045 + .25*grains) * input.color.a;
                half glow = (1.0-smoothstep(.002,.11,radius))*.14 + core*.94;
                return half4(half3(.86,.11,.023)*ash + input.color.rgb * (glow*input.color.a*_Brightness), ash);
                #endif
            }
            ENDCG
        }
    }
    Fallback Off
}
