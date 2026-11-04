// S4练习：复用消融差值，选出缺口附近尚未消失的区域，并输出余烬亮色。
// 核心思路：
//   在 S3 的基础上，clip 之后保留的片元里，
//   离"缺口边缘"越近的像素（noise - threshold 越小），越应该显示余烬色。
//   所以在保留区域里再划出一条窄带，把这条窄带染成高亮的余烬色。
Shader "DarkSouls/Learning/S4_EmberDissolve"
{
    Properties
    {
        // 主贴图、材质颜色、噪声图、溶解进度：和 S3 一样，这里不重复展开。
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _NoiseMap("Noise Map", 2D) = "gray" {}
        _DissolveAmount("Dissolve Amount", Range(0, 1)) = 0

        // 余烬边缘宽度。
        // 注意单位：它是"噪声差值"的单位，不是模型上的米，也不是屏幕像素。
        // 因为判断依据是 noise - threshold 的大小，所以宽度直接和这个差值比较。
        // 0 表示关闭亮边；0.2 已经相当宽了。
        _EdgeWidth("Edge Width", Range(0, 0.2)) = 0.05

        // 余烬边缘的颜色。默认是偏红的橙色，像烧红的炭。
        // 只使用 RGB，Alpha 不参与透明混合（这个 Shader 仍然是不透明 Shader）。
        _EdgeColor("Edge Color", Color) = (1, 0.15, 0.02, 1)

        // 余烬亮度乘数。0=黑色边缘，1=原色，大于1=更亮，可以超过1。
        // 允许超过1是因为这是HDR颜色，配合URP的Bloom后处理能产生光晕。
        // 但"光晕"本身不是这个Shader画出来的，是Bloom后处理做的。
        _EdgeIntensity("Edge Intensity", Range(0, 8)) = 3
    }

    SubShader
    {
        // 仍然是不透明物体：靠 clip 丢弃片元，不靠透明混合。
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "EmberDissolve"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // ============================================================
            // 管线流程和 S3 一致：
            // 网格顶点 + 索引 → vert（每顶点一次）→ 图元装配 → 裁剪/透视/视口
            // → 光栅化（把三角形拆成片元、插值数据）→ frag（每片元一次）
            // → 深度测试 → 写入屏幕
            //
            // S4 相比 S3 的区别只在 frag 的后半段：
            //   S3：clip 之后，所有保留的片元都输出"贴图 × 材质色"。
            //   S4：clip 之后，再判断这个片元离缺口边缘有多近；
            //       近的染成余烬色，远的才输出原图颜色。
            // ============================================================

            struct Attributes
            {
                // 顶点位置，模型空间。
                float4 positionOS : POSITION;
                // 第0套UV，颜色贴图和噪声贴图都从这一套原始UV出发。
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                // 裁剪空间位置，给GPU裁剪和光栅化用。
                float4 positionHCS : SV_POSITION;
                // 颜色贴图UV（已应用_BaseMap的Tiling/Offset），插值后给frag。
                float2 baseUV : TEXCOORD0;
                // 噪声贴图UV（已应用_NoiseMap的Tiling/Offset），插值后给frag。
                float2 noiseUV : TEXCOORD1;
            };

            // 两张贴图和各自的采样器，和 S3 一样。
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            // 每个材质一份的常量缓冲区。
            // 非贴图属性都要在这里按 Properties 顺序声明，兼容 SRP Batcher。
            // 只要 Properties 里声明了一个 2D 贴图属性 _XXX，Unity 自动提供 _XXX_ST。
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;      // 跟着 _BaseMap
                half4 _BaseColor;        // Properties 里第二个
                float4 _NoiseMap_ST;     // 跟着 _NoiseMap
                float _DissolveAmount;
                float _EdgeWidth;
                half4 _EdgeColor;
                float _EdgeIntensity;
            CBUFFER_END

            // 顶点阶段：每个顶点跑一次。和 S3 完全相同。
            Varyings vert(Attributes input)
            {
                Varyings output;

                // 顶点位置 → 齐次裁剪空间。
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);

                // 颜色贴图UV：原始UV × _BaseMap_ST.xy + _BaseMap_ST.zw。
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);

                // 噪声贴图UV：原始UV × _NoiseMap_ST.xy + _NoiseMap_ST.zw。
                // 两张贴图各有自己的Tiling/Offset，所以UV分开算、分开传。
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);

                return output;
            }

            // 片元阶段：每个片元跑一次。
            half4 frag(Varyings input) : SV_Target
            {
                // ---------- 第一步：采样噪声，算阈值（和 S3 一样） ----------
                float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV).r;
                float threshold = lerp(-0.01, 1.01, _DissolveAmount);

                // ---------- 第二步：复用 S3 的裁剪方向 ----------
                // dissolveDistance = 噪声值 - 阈值。
                //   < 0  ：这个像素应该被裁掉（S3 里的丢弃条件）。
                //   >= 0 ：这个像素保留，数值越大表示"离缺口越远"。
                // 注意：这里只是把差值算出来存进变量，clip 仍然用同样的值。
                float dissolveDistance = noise - threshold;

                // clip：dissolveDistance < 0 → 丢弃；>= 0 → 保留。
                // 只有保留下来的片元才会继续往下算余烬颜色。
                clip(dissolveDistance);

                // ---------- 第三步：在保留区域里选出"缺口附近"的窄带 ----------
                // 关键几何关系：
                //   缺口边缘 = dissolveDistance 刚好等于 0 的位置。
                //   dissolveDistance 越小，说明这个像素越靠近正在消失的缺口。
                //
                // step(a, b) 的规则：
                //   b < a  → 返回 0
                //   b >= a → 返回 1
                //
                // 所以 step(_EdgeWidth, dissolveDistance)：
                //   dissolveDistance <  _EdgeWidth → 0   （在窄带内）
                //   dissolveDistance >= _EdgeWidth → 1   （在窄带外，离缺口远）
                //
                // 再用 1.0 - step(...) 取反：
                //   dissolveDistance <  _EdgeWidth → 1   （选中为余烬边缘）
                //   dissolveDistance >= _EdgeWidth → 0   （不选，显示原图）
                float edgeMask = 1.0 - step(_EdgeWidth, dissolveDistance);

                // ---------- 第四步：防止进度0时出现一圈亮边 ----------
                // 进度0时 threshold = -0.01，所有 noise >= 0，
                // 所有保留像素都满足 dissolveDistance < _EdgeWidth 吗？
                // 不一定。noise 很小的像素 dissolveDistance 可能就很小，
                // 这样 edgeMask 会误判成"边缘"，在完整模型上出现一圈不该有的亮边。
                // 所以用 step(0.0, threshold) 再乘一次：
                //   threshold <  0 → 返回 0 → edgeMask 变 0 → 不显示亮边
                //   threshold >= 0 → 返回 1 → edgeMask 保持原值 → 正常显示亮边
                // 保证进度为 0 时显示完整原图，不加任何亮边。
                edgeMask *= step(0.0, threshold);

                // ---------- 第五步：采样颜色贴图，得到原图颜色 ----------
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV).rgb * _BaseColor.rgb;

                // ---------- 第六步：算余烬颜色 ----------
                // _EdgeColor.rgb 是面板上选的颜色，_EdgeIntensity 是亮度乘数。
                // 因为 _EdgeIntensity 可以到 8，所以 emberColor 的 RGB 可能 > 1。
                // 这是HDR颜色，配合Bloom后处理会在缺口边缘产生光晕。
                // 超过1的颜色怎样显示还取决于HDR渲染目标与Tonemapping；
                // Bloom另外负责把高亮扩散成光晕，没有Bloom不等于一定立即截断到1。
                half3 emberColor = _EdgeColor.rgb * _EdgeIntensity;

                // ---------- 第七步：按 edgeMask 在原图和余烬色之间混合 ----------
                // lerp(a, b, t)：t=0 返回 a，t=1 返回 b。
                //   edgeMask = 0 → finalColor = baseColor  （远离缺口，显示原图）
                //   edgeMask = 1 → finalColor = emberColor（缺口附近，显示余烬）
                // 因为 edgeMask 只有 0 或 1（step 的结果），
                // 所以现在是"硬边"色带：要么原图，要么余烬，中间没有过渡。
                // 本课先观察清晰边界；想要柔和过渡，可以把 edgeMask 改成平滑渐变
                // （比如 smoothstep），那是后续练习的内容。
                half3 finalColor = lerp(baseColor, emberColor, edgeMask);

                // 输出最终颜色。Alpha 固定 1，仍然是不透明 Shader。
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
