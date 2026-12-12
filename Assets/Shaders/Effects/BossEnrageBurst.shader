Shader "EnemyEffects/Boss Enrage Burst"
{
    Properties
    {
        // HDR 颜色：强度可超过 1，配合 Bloom 后处理产生泛光。
        // 火芯取暖白偏橙（远高于 1），外焰取深红橙，两者拉开冷暖/明暗层次。
        [HDR]
        _CoreColor ("火芯颜色", Color) =  (2.4, 1.35, 0.32, 1)
        [HDR]
        _EdgeColor ("外焰颜色", Color) =  (1.5, 0.16, 0.025, 1)
    }

    SubShader
    {
        // 透明队列，在所有不透明物体之后绘制。
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            // 火焰是面片，双面都要可见，关闭背面剔除。
            Cull Off
            // 透明混合不写深度，避免遮挡后面的物体；但仍做深度测试，
            // 让火焰能被场景中更近的不透明物正确遮挡。
            ZWrite Off
            ZTest LEqual
            // 预乘 Alpha 混合：最终颜色 = SrcColor + DstColor * (1 - SrcAlpha)。
            // 对应片段里返回的 half4(color * opacity, opacity) 的预乘写法。
            // 好处是发光部分叠加更亮，同时 alpha 依然能正确压暗背后的东西。
            Blend One OneMinusSrcAlpha 5
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            half4 _CoreColor;
            half4 _EdgeColor;

            struct Attributes
            {
                float4 position : POSITION;
                float4 color : COLOR;                // 粒子系统顶点色：rgb 作色调，a 作寿命透明度
                float2 uv : TEXCOORD0;                // 粒子面片 UV，用于程序化生成火舌形状
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 标准顶点变换：模型空间 → 裁剪空间。
            // 形状完全由片元里的 UV 数学生成，所以顶点着色器不需要额外数据。
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // uv.y 作为"从根到梢"的高度：0 为火焰根部，1 为火舌顶端。
                float height = input.uv.y;

                // ── 火舌摆动 ──────────────────────────────────────────
                // 用 sin 波沿高度方向推进并随时间滚动，产生火舌飘动感。
                // 振幅乘以 height：根部几乎不摆、越靠上摆得越厉害，符合火焰形态。
                // 系数 11.0 控制沿高度的波动频率，19.0 控制摆动速度。
                float bend = sin(height * 11.0 - _Time.y * 19.0) * height * 0.09;

                // ── 锥形宽度 ──────────────────────────────────────────
                // 底部半宽 0.44、顶部半宽 0.09，线性收窄成上尖下宽的火焰轮廓。
                float halfWidth = lerp(0.44, 0.09, height);

                // ── 到中线的归一化距离 ────────────────────────────────
                // 中线因 bend 摆动；abs(...) 为到中线的距离，除以局部半宽后，
                // 1 = 正处于中线（最亮），0 = 已到边缘（透明）。
                // saturate 把负值（超出轮廓的部分）钳到 0。
                float inside = saturate(1.0 - abs(input.uv.x - 0.5 - bend) / halfWidth);

                // ── 高度包络 ──────────────────────────────────────────
                // 下段 smoothstep(0, 0.14)：根部 0~0.14 内淡入，避免生硬的平底切口。
                // 上段 (1 - smoothstep(0.58, 1.0))：0.58 以上逐渐淡出，形成火尖。
                // 两段相乘得到"中间实、两头虚"的竖直遮罩。
                float tips = smoothstep(0.0, 0.14, height) * (1.0 - smoothstep(0.58, 1.0, height));

                // ── 最终透明度 ────────────────────────────────────────
                // smoothstep(0,0.70,inside) 把 inside 压成软边（外沿柔和过渡），
                // 再乘高度包络和顶点色 alpha（粒子寿命淡出）。
                half opacity = smoothstep(0.0, 0.70, inside) * tips * input.color.a;

                // ── 颜色渐变 ──────────────────────────────────────────
                // core 在中线最强、向两侧衰减；再乘 (1 - height) 让底部更亮更热，
                // 顶部靠近火尖则偏冷偏暗。
                half core = inside * inside * (1.0 - height);
                // 用 core 在"外焰 → 火芯"之间插值，得到内热外冷的火焰色。
                // 再乘顶点色 rgb，让粒子系统可以整体染色/变暗。
                half3 color = lerp(_EdgeColor.rgb, _CoreColor.rgb, core) * input.color.rgb;

                // 预乘 Alpha 输出：rgb 乘 opacity，配合 Blend One OneMinusSrcAlpha，
                // 粒子寿命同时压低颜色和透明度，火焰随亮度一同消失，避免黑边残留。
                return half4(color * opacity, opacity);
            }
            ENDCG
        }
    }
    // 不提供回退，确保在没有能力的情况下也走同一套渲染路径。
    Fallback Off
}