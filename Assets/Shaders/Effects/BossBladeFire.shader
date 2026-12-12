Shader "EnemyEffects/Boss Blade Fire"
{
    Properties
    {
        // HDR 颜色：强度可超过 1，配合 Bloom 后处理产生泛光。
        // 火芯用偏黄的橙色，薄的外焰压暗成红橙色。
        [HDR]
        _CoreColor ("火芯颜色", Color) =  (2.10, 1.03, 0.20, 1)
        [NoScaleOffset] _FlowMap ("卷焰纹理", 2D) = "gray" {}
        [HDR]
        _EdgeColor ("外焰颜色", Color) =  (0.87, 0.11, 0.016, 1)

        // PerRendererData：不进材质球，由外部（如 MaterialPropertyBlock / 动画驱动脚本）
        // 按渲染器逐个设置，同一材质可驱动多把剑、各自独立的点火进度。
        [PerRendererData]
        _Ignition ("点燃进度", Range(0, 1)) = 0
    }

    SubShader
    {
        // 透明队列，在所有不透明物体之后绘制。
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            // 正反刃面各自朝外，同一侧只混合一次。
            Cull Back
            // 透明混合不写深度，避免遮挡后面的物体；但仍做深度测试，
            // 让火焰能被场景中更近的不透明物正确遮挡。
            ZWrite Off
            ZTest LEqual
            // 预乘 Alpha 混合：最终颜色 = SrcColor + DstColor * (1 - SrcAlpha)。
            // 对应片段里返回的 half4(color * opacity, opacity) 的预乘写法。
            // 好处是发光部分叠加更亮，同时 alpha 依然能正确压暗背后的东西。
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _FlowMap;
            half4 _CoreColor;
            half4 _EdgeColor;
            float _Ignition;
            float _AttackHeat;

            struct Attributes
            {
                float4 position : POSITION;
                float3 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 uv : TEXCOORD0;
                half lift : TEXCOORD1;
                half sideView : TEXCOORD2;
            };

            // 沿用剑身局部 UV，转身或挥剑时火焰纹路跟随面片。
            Varyings Vert(Attributes input)
            {
                Varyings output;
                // 刃面上的火根固定，刃外火舌向正反两侧卷起，流向仍从护手到剑尖。
                float4 tip = input.position;
                float reach = saturate(abs(input.uv.x)-1.30);
                float pulse = .5+.5*sin(input.uv.y*21.7-_Time.y*3.4+sign(input.uv.x)*1.8);
                float crest = reach*reach*smoothstep(.37,.91,pulse)*_Ignition*(1-input.uv.z);
                tip.z += sign(tip.z)*abs(tip.x)*crest*.64;
                tip.x += sign(input.uv.x)*abs(tip.x)*crest*.20;
                output.position = UnityObjectToClipPos(tip);
                output.uv = input.uv;
                float3 acrossBlade = UnityObjectToWorldDir(float3(1,0,0));
                float3 eye = unity_OrthoParams.w > .5 ? UNITY_MATRIX_V[2].xyz : normalize(WorldSpaceViewDir(input.position));
                output.sideView = smoothstep(.22,.88,abs(dot(acrossBlade,eye)));
                // 刃口朝上时，流经这一侧的火可以升得更高。
                output.lift = .5 + .5 * UnityObjectToWorldDir(float3(sign(input.uv.x),0,0)).y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float alongBlade = input.uv.y;
                float sideLayer = input.uv.z;
                float depth = abs(input.uv.x) - 2;
                float across = lerp(abs(input.uv.x) - 1, abs(depth), sideLayer);
                // ── 点火前沿 ───────────────────────────────────────
                // 点火沿刃根向剑尖推进，最前面的一段更亮、更宽。
                // _Ignition 驱动"已点燃到哪"，乘 1.10 让前端略微越过当前进度，
                // 使得推进过程中火焰有一点"探头"的余量，不至于卡在刚好到达的位置。
                float distanceBehindFront = _Ignition * 1.10 - alongBlade;

                // lit：已经点燃的区域（distanceBehindFront > 0 的部分）。
                // 用 smoothstep(0, 0.09) 让点火前沿有 0.09 的软边，
                // 否则会出现一条刀切般的硬线。
                float lit = smoothstep(0.0, 0.09, distanceBehindFront);

                // flare：只在点火前沿附近（0.08~0.22 的一条带）最亮，
                // 表现火势刚扫过时的爆燃高光。
                float flare = lit * (1.0 - smoothstep(0.08, 0.22, distanceBehindFront));
                // 当进度接近满（0.80 以上），flare 逐步压掉，
                // 避免剑全部点燃后火尖还在顶部一直"爆"，看起来发虚。
                flare *= 1.0 - smoothstep(0.80, 1.0, _Ignition);

                // 先取大块卷动，再用细纹打散火尖。两侧刃口从纹理的不同位置取样。
                float t = _Time.y;
                float2 uv = float2(alongBlade * 1.86 - t * .46, across * .83 + sign(input.uv.x) * .31);
                uv += sideLayer * float2(.27 + depth * .15, depth * .31);
                float twist = tex2D(_FlowMap, uv * .56 + float2(0, t * .09)).b;
                uv += float2((twist - .5) * .30 - across * .13, .19 * twist - t * .11);
                // 近看时让大块燃料来自柔和的低分辨率纹理，原图只添少量卷边。
                float3 body = tex2Dbias(_FlowMap, float4(uv, 0, 1.55)).rgb;
                float fine = tex2D(_FlowMap, uv * 1.63 + body.bg * .12).g;
                float fuel = saturate(.12 + body.r * .59 + body.g * .22 + fine * .15);
                float swell = .5 + .5 * sin(alongBlade * 15 - t * 2.1 + twist * 3.4 + sign(input.uv.x));
                // 侧面火芯绕刃口略微摆动，暗缝随燃料流动，正面的原有采样保持在原位。
                across = lerp(across, abs(depth + .20*(twist-.5) + .09*(2*swell-1)), sideLayer);
                float reach = .30 + .29 * fuel + (.07 + .29 * input.lift) * swell + .08 * _AttackHeat + .05 * flare;
                float tongue = 1 - smoothstep(reach - .30, reach + .055, across);
                float root = smoothstep(.015, .32, across + (body.b - .5) * .07);
                root = lerp(root, (.20 + .66 * smoothstep(.26,.74,fuel + .09*(swell-.5))) * input.sideView, sideLayer);
                float ends = smoothstep(0,.075,alongBlade) * (1-smoothstep(.92,1,alongBlade));
                float hot = smoothstep(.29,.91,fuel + .10 * swell + .12 * flare);
                hot *= 1-smoothstep(.30,.79,across);
                float opacity = lit * ends * root * tongue * (.25 + .58 * fuel) * (.74 + .22 * input.lift + .15 * _AttackHeat);
                hot *= lerp(1, .66 + .29*swell, sideLayer);
                half3 color = lerp(_EdgeColor.rgb, _CoreColor.rgb, hot);
                return half4(color*opacity,opacity);
            }
            ENDCG
        }
    }
    // 不提供回退，确保在没有能力的情况下也走同一套渲染路径。
    Fallback Off
}
