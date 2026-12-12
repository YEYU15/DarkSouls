Shader "Boss/HaloFire"
{
    Properties
    {
        _FlowMap ("剑焰流动贴图", 2D) = "white" {}
        _OuterFlames ("可见外焰", Range(0,1)) = 1
        _EmberIgnition ("强化点亮程度", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _FlowMap;
            float _EmberIgnition, _OuterFlames;
            struct v2f { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION, float3 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = uv.z < 1.5 ? UnityObjectToClipPos(vertex) : float4(0,0,0,-1);
                o.uv = uv;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float time = _Time.y;
                float height = i.uv.y;
                // 周向只取整数圈。内沿和外沿都先降到透明，短火舌之间露出铁环。
                float2 uv = float2(i.uv.x * 5 - time * .21 + i.uv.z * .27, height * .61 - time * .46 + i.uv.z*.63);
                half3 noise = tex2D(_FlowMap, uv).rgb;
                half curl = tex2D(_FlowMap, uv * 2 + noise.bg * .17).g;
                half fuel = noise.r * .65 + noise.g * .22 + curl * .13;
                half edge = fuel * 1.17 + .17 - height;
                half sector = .5 + .5*sin(i.uv.x*31.41593 + i.uv.z*5.4 + .72*sin(i.uv.x*18.84956 + time*.21));
                half alpha = lerp(.40,1,smoothstep(.12,.78,sector)) * smoothstep(.00,.27,edge) * smoothstep(.015,.19,height) *
                    smoothstep(.17,.49,fuel) * (1 - smoothstep(.86,1,height));
                // 绿色通道中少量较亮的纹理随火舌流动。前后层错相取样，环上同一时刻只有几处火芯最亮。
                half pocket = .50 * noise.r + .33 * noise.g + .17 * curl;
                half depth = smoothstep(.025,.39,edge);
                half heat = pocket + .12 * sector + .10 * depth - .22 * height;
                half core = smoothstep(.56,.80,heat) * depth;
                half body = smoothstep(.18,.55,heat);
                half3 color = lerp(half3(.24,.020,.012), half3(.98,.225,.039), body);
                color = lerp(color, half3(1.78,1.02,.29), core);
                // 将临近消失的火尖先压暗再淡出，亮芯保留较高的不透明度。
                alpha *= lerp(.39,1,depth) * lerp(.60,1,saturate(body + core));
                return half4(color, alpha * _OuterFlames * _EmberIgnition * lerp(.96,.77,i.uv.z));
            }
            ENDCG
        }
        // 只在原金属通过深度测试的像素上增加热色。保留铁环的镂空、原高光和尖刺纹理。
        Pass
        {
            Cull Back ZWrite Off ZTest Equal Blend One One
            CGPROGRAM
            #pragma vertex metalVert
            #pragma fragment metalFrag
            #include "UnityCG.cginc"
            sampler2D _FlowMap;
            float _EmberIgnition;
            struct MetalVaryings { float4 pos : SV_POSITION; float3 band : TEXCOORD0; };
            MetalVaryings metalVert(float4 vertex : POSITION, float3 uv : TEXCOORD0)
            {
                MetalVaryings o;
                o.pos = uv.z >= 2 ? UnityObjectToClipPos(vertex) : float4(0,0,0,-1);
                o.band = uv;
                return o;
            }
            half4 metalFrag(MetalVaryings i) : SV_Target
            {
                float a=atan2(i.band.y,i.band.x);
                float t=_Time.y;
                float sector=.5+.5*sin(5*a+.72*sin(3*a+t*.21));
                float d=i.band.z-2;
                half3 fuel=tex2D(_FlowMap,float2(a*.795775-t*.21,.16+d*1.6-t*.46)).rgb;
                float body=(1-smoothstep(.08,.60,d))*smoothstep(.26,.95,sector);
                float heat=body*(.54+.30*fuel.r+.16*fuel.g)*(.84+.16*cos(2*a-.38));
                half3 color=lerp(half3(.34,.019,.006),half3(.98,.13,.018),smoothstep(.12,.70,heat));
                color=lerp(color,half3(1.36,.43,.061),smoothstep(.65,.98,heat));
                return half4(color*heat*_EmberIgnition,0);
            }
            ENDCG
        }
    }
}
