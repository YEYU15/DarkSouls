// S2练习：按模型UV采样贴图，再乘上材质颜色，不计算光照。
Shader "DarkSouls/Learning/S2_Texture"
{
    Properties
    {
        // 材质面板上的贴图槽。放一张图进来，Shader就会按UV去这张图上取颜色。
        // [MainTexture]：告诉Unity这是主贴图，用于材质预览等。
        // "white"：没放图时默认用纯白图，白色相乘不会改变颜色，方便练习。
        // 声明2D贴图后，Unity会自动送一个_BaseMap_ST变量，里面装Tiling和Offset。
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}

        // 颜色乘数。白色(1,1,1,1)表示贴图原样输出；调成灰色会变暗，调成红色只留红色。
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        // 告诉Unity：这个SubShader给URP用，画的是不透明物体。
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "Texture"
            // URP认识的无光照Pass标签：只画颜色，不算光照。
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            // 顶点阶段跑vert，片元阶段跑frag。
            #pragma vertex vert
            #pragma fragment frag

            // 引入URP核心库，里面才有坐标变换函数、CBUFFER宏、贴图采样宏等。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ============================================================
            // 整个渲染管线大致流程（和下面代码对应）：
            //
            // 网格顶点 + 索引（模型文件自带：哪些顶点组成三角形）
            //     ↓
            // vert：每个顶点执行一次（此时GPU不关心三角形，只逐个处理顶点）
            //     ↓  输出 Varyings（positionHCS + uv）
            // 图元装配：按索引把顶点拼成三角形
            //     ↓
            // 裁剪、透视除法、视口变换
            //     ↓
            // 光栅化：把三角形拆成片元（像素），并把顶点数据插值到每个片元
            //     ↓
            // frag：每个片元执行一次（input.uv 是插值出来的，每个片元都不同）
            //     ↓  输出 SV_Target 颜色
            // 深度测试 / 混合 / 写入屏幕
            //
            // 注意：
            //   vert 的 input 是每个顶点，数量 = 顶点数；
            //   frag 的 input 是每个片元，数量 ≈ 三角形覆盖的像素数，通常远多于顶点数。
            //   片元不是顶点，片元的数据是从三个顶点插值来的。
            // ============================================================

            struct Attributes
            {
                // 从网格读顶点位置，这是模型自己坐标系里的位置。
                float4 positionOS : POSITION;

                // 从网格读第0套UV。UV就是"贴图上的坐标"，告诉Shader去贴图哪里取颜色。
                // 这是顶点自带的原始UV，还没乘Tiling/Offset。
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                // 顶点变换后的位置，交给GPU做裁剪和光栅化。
                // 顶点阶段我们往这里写裁剪空间坐标；片元阶段GPU用它确定像素位置。
                float4 positionHCS : SV_POSITION;

                // 把UV从顶点传给片元。中间GPU会在三角形内部插值，
                // 所以每个片元拿到的UV都不一样。
                float2 uv : TEXCOORD0;
            };

            // 声明贴图。这就是材质面板上放的那张图。
            TEXTURE2D(_BaseMap);

            // 声明采样器。它决定贴图怎么取：放大时模糊还是清晰、UV超出0~1时重复还是拉伸。
            SAMPLER(sampler_BaseMap);

            // 每个材质一份的数据盒子。CPU把材质面板上的值塞进来，Shader从这里读。
            CBUFFER_START(UnityPerMaterial)
                // 颜色乘数，RGBA四个分量。
                half4 _BaseColor;

                // _BaseMap_ST是Unity自动送的：xy是Tiling（平铺几次），zw是Offset（偏移多少）。
                float4 _BaseMap_ST;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                // 把顶点从模型空间一路变到裁剪空间，GPU之后拿它裁剪和光栅化。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);

                // 把材质面板上的Tiling/Offset应用到UV上。
                // 等价于：UV * Tiling + Offset。
                // 放顶点阶段算一次就行，因为顶点比片元少得多，省性能。
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);

                // 把结果交给GPU。positionHCS给GPU裁剪用，uv会被插值后传给frag。
                return output;
            }

            // 片元阶段：每个像素（片元）跑一次。
            // 需要input.uv，所以这里接收Varyings。
            half4 frag(Varyings input) : SV_Target
            {
                // 用当前片元的UV，去_BaseMap这张图上取颜色。
                // 采样时采样器会按Filter Mode在纹素之间插值，按Wrap Mode处理超出0~1的UV。
                // 每个片元各采一次，所以贴图能连续铺满模型。
                half4 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                // 贴图颜色乘上材质颜色，得到最终RGB。
                // Alpha固定为1，所以这个Shader画出来永远不透明。
                return half4(textureColor.rgb * _BaseColor.rgb, 1.0);
            }
            ENDHLSL
        }
    }

    // 不支持时不要偷偷换成别的Shader，避免出现意外效果。
    Fallback Off
}