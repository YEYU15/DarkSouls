// S4c练习：复用S1的数据流，输出可超过1的颜色，供HDR与后处理对照使用。
Shader "DarkSouls/Learning/S4c_HDRColor"
{
    Properties
    {
        // HDR标记让颜色面板支持高亮度颜色；实验保持白色与颜色面板Exposure为0。
        [HDR] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        // 用单独的滑动条控制片元输出倍率，便于准确比较0.25、1、4、8。
        _Intensity("Intensity", Range(0, 8)) = 1
    }

    SubShader
    {
        // 告诉 Unity 这个 SubShader 供 URP 使用，并标记为不透明物体。
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "SolidColor"
            // URP 可识别的无光照默认 Pass 标签，不进入标准光照计算流程。
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            // 指定顶点阶段执行 vert，片元阶段执行 frag。
            #pragma vertex vert
            #pragma fragment frag

            // 引入 URP 核心库：坐标变换函数、CBUFFER 宏、常用类型和常量。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                // 顶点输入语义 POSITION：从网格读取模型空间顶点位置。
                // 变量名 positionOS 只是给人看的，真正起作用的是 : POSITION。
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                // 系统位置管道 SV_POSITION。
                // 顶点阶段由我们写入齐次裁剪空间坐标（HCS）；
                // 经过 GPU 裁剪、透视除法、视口变换、光栅化后，由 GPU 固定管线直接消费。
                // 因为 frag 不需要普通插值数据，所以 frag() 没有接收 Varyings。
                float4 positionHCS : SV_POSITION;
            };

            // UnityPerMaterial：每个材质一份的常量缓冲区，兼容 SRP Batcher。
            // 里面的 _BaseColor 与 Properties 中的名字一致，材质调色会传到 GPU。
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                // 与颜色相乘的线性倍率，不在Shader中提前压缩到0到1。
                half _Intensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                // 物体空间 → 世界空间 → 观察空间 → 齐次裁剪空间（HCS）。
                // 结果带 w 分量，之后由 GPU 做透视除法 (x/w, y/w, z/w)。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                // 把 Varyings 交给 GPU 顶点输出接口；
                // 其中 positionHCS : SV_POSITION 会被 GPU 固定管线用于裁剪和光栅化。
                return output;
            }

            half4 frag() : SV_Target
            {
                // 每个片元返回颜色乘以倍率的RGB；白色乘4时输出(4,4,4)，Alpha仍为1。
                // 不接收 Varyings：不需要 UV、法线、世界坐标等插值数据。
                // 材质 _BaseColor 的 Alpha 被忽略，因为这是不透明 Shader。
                // SV_Target 表示返回值写入当前渲染目标（通常是屏幕颜色缓冲区）。
                return half4(_BaseColor.rgb * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
    // 不回退到其他 Shader，避免在当前平台/管线下意外使用别的效果。
    Fallback Off
}