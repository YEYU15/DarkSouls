Shader "DarkSouls/Learning/S6e_Ember"
{
    Properties
    {
        // S6e新增：图集RGB保存焦黑表面和亮裂纹，Alpha保存不规则轮廓。
        [MainTexture]
        _BaseMap ("Ember Atlas", 2D) = "white" {}
        // 整体色调，与粒子顶点色相乘。
        _BaseColor ("Tint", Color) =  (1, 1, 1, 1)
        // 亮度倍率，把亮裂纹推到 HDR 范围，好让原生 Bloom 抓到。
        _Intensity ("Intensity", Range(0, 8)) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Ember"
            // 粒子不参与常规光照，URP 用 SRPDefaultUnlit 调度。
            Tags { "LightMode" = "SRPDefaultUnlit" }

            // S6e新增：预乘Alpha混合保留深色炭屑的遮挡，HDR亮裂纹仍能触发原生Bloom。
            // 公式：最终 = 源色×1 + 背景×(1-源Alpha)。
            // 和 S6a 的 SrcAlpha One（纯加法）不同：加法叠深色不会变黑，炭屑的焦黑部分会消失；
            // 这里深色会正常压暗背景（遮挡），亮色仍能超出1.0触发Bloom。
            Blend One OneMinusSrcAlpha
            // 不写深度，避免粒子之间互相遮挡。
            ZWrite Off
            // 关背面剔除：Stretch/Billboard 面片朝向任意，避免特定角度消失。
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                // 粒子系统传来的当前颜色/alpha（出生随机色 × 冷却渐变）。
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            // 所有材质属性放进 UnityPerMaterial，SRP Batcher 才能正确合批。
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Intensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                // 相机视角绘制，用相机矩阵送到裁剪空间。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                // S6e新增：原生Texture Sheet Animation已选好图集UV，此处直接传给片元入口。
                // 每颗粒子出生时随机选了一格，UV 已经映射到对应格，这里不用再处理。
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // S6e新增：input.uv 不是本 Shader 算的，由粒子系统决定后经顶点流传入。
                //   来源：S6e_EmberAppearance.cs 里配的 textureSheetAnimation：
                //     numTilesX/Y = 2×2        → 把图集切成 4 格，每格占 0.5×0.5 的 UV 范围
                //     startFrame 随机 0~4      → 每颗粒子出生时随机选中一格
                //     frameOverTime = 0        → 选完锁定，寿命期间不切格
                //   粒子系统内部把方形面片的 [0,1] UV 映射到选中那格的范围，
                //   所以这里拿到的 input.uv 已经是"某一格范围内"的 UV，不是全图 [0,1]。
                //   例：随机到格2 → 方形UV(0,0)~(1,1) 被映射到格2的UV范围(0,0)~(0.5,0.5)。
                // 结论：直接采样即可，Shader 不用自己算图集 UV，也不用再乘 tile 的缩放偏移。
                // 采样图集：RGB 是焦黑表面/亮裂纹，A 是不规则轮廓。
                half4 ember = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                // alpha = 图集轮廓 × 粒子alpha（冷却淡出）× 材质alpha。
                half alpha = ember.a * input.color.a * _BaseColor.a;

                // 颜色 = 图集RGB × 粒子色（出生随机色×冷却色）× 材质Tint × 亮度。
                half3 color = ember.rgb * input.color.rgb * _BaseColor.rgb * _Intensity;

                // S6e新增：RGB在这里乘一次Alpha；Blend的源倍率是One，不会重复相乘。
                // 这是预乘Alpha（premultiplied）写法：源色已经乘过alpha，Blend 只加不再乘。
                // 和 S6a 的 SrcAlpha One 相反——那边源倍率是 SrcAlpha 会帮你乘，这边是 One 不帮你乘，所以手动乘。
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}