// S3练习：采样灰度噪声，用clip按进度裁掉片元，保留下来的部分显示原贴图。
// 核心思路：噪声值 < 阈值 → 丢弃这个片元；噪声值 >= 阈值 → 保留，显示贴图颜色。
// 进度从0到1，阈值跟着提高，被丢弃的片元越来越多，看起来就像逐渐溶解消失。
Shader "DarkSouls/Learning/S3_Dissolve"
{
    Properties
    {
        // 颜色贴图：最终显示在模型上的图。
        // [MainTexture]：标记为主贴图，用于材质预览。
        // "white"：没放图时默认纯白，方便练习。
        // 声明2D属性后，Unity自动提供_BaseMap_ST（xy=Tiling，zw=Offset）。
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}

        // 颜色乘数：白色保留贴图原色，灰色变暗，红色只留红分量。
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        // 噪声贴图：一张灰度图，每个位置的数值决定"这个位置多容易被裁掉"。
        // "gray"：没放图时默认中灰。灰度图RGB相同，读.r通道就够了。
        // 声明2D属性后，Unity自动提供_NoiseMap_ST。
        _NoiseMap("Noise Map", 2D) = "gray" {}

        // 溶解进度：0=完整保留，1=全部消失，中间值按噪声逐步裁剪。
        // Range(0,1)让材质面板显示为滑条。
        _DissolveAmount("Dissolve Amount", Range(0, 1)) = 0
    }

    SubShader
    {
        // 仍然是不透明物体：靠clip丢弃片元，不靠透明混合。
        // 所以不需要 Blend、不需要 Queue=Transparent。
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "Dissolve"
            // URP认识的无光照Pass标签：只画颜色，不算光照。
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            // 顶点阶段跑vert，片元阶段跑frag。
            #pragma vertex vert
            #pragma fragment frag

            // 引入URP核心库：坐标变换、CBUFFER宏、贴图采样宏等。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ============================================================
            // 整个渲染管线大致流程（和下面代码对应）：
            //
            // 网格顶点 + 索引（模型文件自带：哪些顶点组成三角形）
            //     ↓
            // vert：每个顶点执行一次（此时GPU不关心三角形，只逐个处理顶点）
            //     ↓  输出 Varyings（positionHCS + baseUV + noiseUV）
            // 图元装配：按索引把顶点拼成三角形
            //     ↓
            // 裁剪、透视除法、视口变换
            //     ↓
            // 光栅化：把三角形拆成片元，并把顶点数据插值到每个片元
            //     ↓
            // frag：每个片元执行一次
            //     ├─ 采样噪声 → 得到 noise
            //     ├─ 算阈值 threshold
            //     ├─ clip(noise - threshold) → 丢弃或保留当前片元
            //     └─ 保留的话，采样颜色贴图并输出
            //     ↓  输出 SV_Target 颜色（被clip丢弃的片元不会走到这一步）
            // 深度测试 / 写入屏幕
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

                // 从网格读第0套UV。颜色贴图和噪声贴图都从这一套UV出发。
                // 这是顶点自带的原始UV，还没乘Tiling/Offset。
                // 注意：这个uv只存在于顶点上，数量等于顶点数。
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                // 顶点变换后的位置，交给GPU做裁剪和光栅化。
                float4 positionHCS : SV_POSITION;

                // 颜色贴图用的UV：原始UV经过_BaseMap自己的Tiling/Offset变换。
                // 用TEXCOORD0这个插值通道传递。
                float2 baseUV : TEXCOORD0;

                // 噪声贴图用的UV：原始UV经过_NoiseMap自己的Tiling/Offset变换。
                // 用TEXCOORD1这个插值通道传递，和baseUV分开，互不干扰。
                // 两张贴图可以有各自的Tiling/Offset，所以UV分开算、分开传。
                float2 noiseUV : TEXCOORD1;
            };

            // 颜色贴图资源，对应Properties里的_BaseMap。
            TEXTURE2D(_BaseMap);
            // 颜色贴图的采样器，规则来自_BaseMap的Import Settings（Filter/Wrap/Mipmap）。
            SAMPLER(sampler_BaseMap);

            // 噪声贴图资源，对应Properties里的_NoiseMap。
            TEXTURE2D(_NoiseMap);
            // 噪声贴图的采样器，规则来自_NoiseMap的Import Settings。
            SAMPLER(sampler_NoiseMap);

            // 每个材质一份的数据盒子。CPU把材质面板上的值塞进来，Shader从这里读。
            CBUFFER_START(UnityPerMaterial)
                // 颜色乘数，RGBA四个分量。
                half4 _BaseColor;

                // 颜色贴图的Tiling/Offset：xy=Tiling，zw=Offset。
                float4 _BaseMap_ST;

                // 噪声贴图的Tiling/Offset：xy=Tiling，zw=Offset。
                // 和_BaseMap_ST分开，所以两张贴图可以独立平铺、独立偏移。
                float4 _NoiseMap_ST;

                // 溶解进度：0=完整保留，1=全部消失，中间值按噪声逐步裁剪。
                float _DissolveAmount;
            CBUFFER_END

            // 顶点阶段：每个顶点跑一次。
            Varyings vert(Attributes input)
            {
                Varyings output;

                // 把顶点从模型空间一路变到裁剪空间，GPU之后拿它裁剪和光栅化。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);

                // 颜色贴图的UV：原始UV × _BaseMap的Tiling + _BaseMap的Offset。
                // 放顶点阶段算一次，比每个片元各算一次省。
                // #define TRANSFORM_TEX(tex, name) ((tex.xy) * name##_ST.xy + name##_ST.zw)
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);

                // 噪声贴图的UV：原始UV × _NoiseMap的Tiling + _NoiseMap的Offset。
                // 和颜色贴图从同一套原始UV出发，但应用各自的Tiling/Offset。
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);

                // 把结果交给GPU。
                // 之后GPU会：图元装配 → 裁剪 → 透视除法 → 视口变换 → 光栅化。
                // baseUV和noiseUV会被光栅化插值，每个片元拿到各自的值。
                return output;
            }

            // 片元阶段：每个片元跑一次。
            // input.baseUV 和 input.noiseUV 都是插值后的结果，每个片元都不同。
            half4 frag(Varyings input) : SV_Target
            {
                // 采样噪声贴图，只读红通道.r。
                // 因为噪声是灰度图，RGB三个通道相同，读一个通道就够了。
                // 每个片元拿自己的noiseUV去噪声图上取一个0~1之间的值。
                float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV).r;

                // 把进度映射成阈值。
                // _DissolveAmount=0时，threshold=-0.01，所有noise(>=0)都大于它，全部保留；
                // _DissolveAmount=1时，threshold=1.01，所有noise(<=1)都小于它，全部丢弃；
                // 中间值时，阈值在0~1之间，noise低于阈值的片元被裁掉，高于的保留。
                // 用-0.01和1.01是为了略微超出0~1，保证两端能完整保留或完整消失。
                // lerp(a, b, t) = a + (b - a) × t
                float threshold = lerp(-0.01, 1.01, _DissolveAmount);

                // clip：参数小于0 → 丢弃当前片元，后续代码不再执行，这个像素不输出；
                //       参数大于等于0 → 保留，继续往下走。
                // 这里参数是 noise - threshold：
                //   noise < threshold → 负数 → 丢弃；
                //   noise >= threshold → 非负 → 保留。
                // 注意clip是"丢弃片元"，不是"画成透明"，所以不需要开Blend。
                clip(noise - threshold);

                // 能走到这里，说明这个片元被保留了，采样颜色贴图。
                half4 textureColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV);

                // 贴图RGB乘材质颜色RGB，Alpha固定1（这个Shader仍是不透明Shader）。
                // 被clip丢弃的片元不会执行到这里，所以不会输出颜色。
                return half4(textureColor.rgb * _BaseColor.rgb, 1.0);
            }
            ENDHLSL
        }
    }

    // 不支持时不要偷偷换成别的Shader，避免出现意外效果。
    Fallback Off
}