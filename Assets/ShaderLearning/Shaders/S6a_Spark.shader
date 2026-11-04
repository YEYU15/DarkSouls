Shader "DarkSouls/Learning/S6a_Spark"
{
    Properties
    {
        // S6a新增：整体色调，与粒子系统传来的每颗火星颜色相乘。
        _BaseColor ("Tint", Color) =  (1, 1, 1, 1)
        // S6a新增：整体亮度倍率，用来把火星"烧"得更亮，超过1就是过曝发光。
        _Intensity ("Intensity", Range(0, 8)) = 4
    }

    SubShader
    {
        // S6a新增：火星在不透明物体之后绘制，使用透明队列。
        // RenderType=Transparent 让 URP 把它归到透明组；Queue=Transparent 保证在不透明画完之后才画。
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "Spark"
            // S6a新增：粒子系统不参与常规光照，URP 用 SRPDefaultUnlit 来调度它。
            // 不用 UniversalForward，因为这个 Pass 里不做光照计算，只算自发光颜色。
            Tags { "LightMode" = "SRPDefaultUnlit" }

            // S6a新增：火星颜色乘自身Alpha后加到背景，不会把背景压暗。
            // 这是加法混合（SrcAlpha × 源 + 1 × 目标），发光物体常用，叠加越多越亮。
            Blend SrcAlpha One
            // S6a新增：保留默认深度测试，但不写深度，避免透明面片挡住后来绘制的火星。
            ZWrite Off
            // S6a新增：关掉背面剔除。Billboard 面片朝向由粒子系统决定，某些角度会被当成背面，
            // 关掉后不管朝哪都画，避免火星在特定视角突然消失。
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                // S6a新增：粒子系统把每颗粒子当前的颜色和Alpha写入顶点颜色。
                // 这个颜色已经包含了 colorOverLifetime 的渐变和淡出，Shader 不用再算寿命。
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                // S6a新增：顶点入口把颜色交给光栅化阶段，片元入口读取插值后的结果。
                half4 color : COLOR;
            };

            // S6a新增：所有材质属性放进 UnityPerMaterial，SRP Batcher 才能正确合批。
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Intensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                // S6a新增：粒子由相机视角绘制，用相机矩阵把顶点送到裁剪空间。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                // S6a新增：这里传递粒子颜色，不在Shader中重新计算粒子寿命。
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // S6a新增：把UV中心移到0，中心得到1，圆周外得到0，平方后边缘更柔和。
                // UV 原本是 [0,1]，*2-1 后变成 [-1,1]，中心 (0.5,0.5) 映射到 (0,0)。
                float2 centeredUV = input.uv * 2.0 - 1.0;
                // S6a新增：dot(uv,uv) 就是到中心的距离平方；1 减去它，中心为 1、边缘为 0。
                // saturate 把负值（圆外）截到 0，避免圆形遮罩外面出现反向亮度。
                half mask = saturate(1.0 - dot(centeredUV, centeredUV));
                // S6a新增：再平方一次，让边缘衰减更陡、更像发光光斑，而不是一块硬边的圆饼。
                mask *= mask;

                // S6a新增：材质控制整体色调和亮度；粒子系统提供每颗火星当前的颜色与淡出Alpha。
                half3 color = input.color.rgb * _BaseColor.rgb * _Intensity;
                // S6a新增：这里的 alpha 不是"遮住背景多少"，而是"往背景上加多少光"。
                // 因为 Blend 是 SrcAlpha One（加法混合），背景乘 1 完全保留，不会被盖住。
                // alpha 由三样相乘，各管一件事：
                //   mask        → 形状：圆心=1 加光最多，边缘=0 不加光（圆斑的亮核与柔边）
                //   input.color.a → 寿命：粒子越老越小，整颗火星一起变暗、淡出
                //   _BaseColor.a  → 材质：整体调节，默认1不改
                // 任一变小，最终都是"少加光"，看起来就更暗更透明。
                half alpha = mask * input.color.a * _BaseColor.a;
                // S6a新增：RGB不在这里乘Alpha，后续Blend SrcAlpha One会乘一次。
                // 若这里再乘一次，等于乘了两遍，火星会整体偏暗。
                // 最终 = color × alpha + 背景
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}