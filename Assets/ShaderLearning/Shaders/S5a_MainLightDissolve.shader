// S5a练习：在S4b的稳定消融与余烬上增加主光照漫反射，先观察模型表面的明暗。
// 余烬直接加在受光底色上，不乘灯光颜色或朝向系数。
// 相比 S4 的三个大改进：
//   1. 边缘不再是纯色硬边，而是"白热→橙红"的渐变（heat + heatColor）。
//   2. 发亮区外侧加了一层"焦化"，原图被压暗，再过渡回原图（charMask + charredBase）。
//   3. 余烬亮度随时间轻微闪动，并且是加法叠加在原图上（emission + flicker）。
// 关键约束：裁剪用的噪声不随时间变化，保证进度推进时消失的地方不会重新长出来。
Shader "DarkSouls/Learning/S5a_MainLightDissolve"
{
    Properties
    {
        // 以下四个和 S3/S4 一样：主贴图、材质色、噪声图、进度。
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _NoiseMap("Noise Map", 2D) = "gray" {}
        _DissolveAmount("Dissolve Amount", Range(0, 1)) = 0

        // 发亮区宽度（噪声差值单位），滑动条下限为正数。
        _EdgeWidth("Edge Width", Range(0.001, 0.2)) = 0.06

        // 新增：紧贴缺口的"高温色"。比 _EdgeColor 更黄更白，模拟最烫的地方。
        _HotColor("Hot Color", Color) = (1, 0.8, 0.3, 1)

        // 离开高温区后逐渐冷却的颜色。和 S4 的 _EdgeColor 作用相同，但 S4b 里它只负责"冷端"。
        _EdgeColor("Ember Color", Color) = (1, 0.12, 0.015, 1)

        // 自发光亮度乘数。0=只保留焦化底色，不发光；>1=可能输出HDR，配合Bloom出光晕。
        _EdgeIntensity("Edge Intensity", Range(0, 8)) = 3

        // 新增：发亮区外侧"焦化过渡"的宽度（噪声差值单位）。
        // 从发亮区边缘开始，往外 _CharWidth 的范围内，原图逐渐被压暗再恢复。
        _CharWidth("Char Width", Range(0.001, 0.2)) = 0.08

        // 新增：焦化把原图压暗多少。0=不压暗，1=全黑（但会丢失纹理，所以默认0.85）。
        _CharStrength("Char Strength", Range(0, 1)) = 0.85

        // 新增：闪动强度。0=余烬亮度静止，1=闪动最明显。
        _FlickerStrength("Flicker Strength", Range(0, 1)) = 0.25

        // 新增：闪动速度。越大闪得越快。
        _FlickerSpeed("Flicker Speed", Range(0, 10)) = 3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Name "MainLightDissolve"
            // 该Pass自行计算光照；Forward与Deferred路径均可使用它。
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 当前PC Renderer使用Forward+；让URP选择对应的主光照数据读取路径。
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // 提供Light结构体和GetMainLight；本批只读取主光照，不采样阴影。
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            // 沿用位置与两套UV，并增加从网格传到片元的法线。
            struct Attributes
            {
                /// <summary>模型空间顶点位置。</summary>
                float4 positionOS : POSITION;
                /// <summary>网格提供的模型空间顶点法线，用于计算表面朝向。</summary>
                float3 normalOS : NORMAL;
                /// <summary>两张贴图共用的网格第一组原始UV。</summary>
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                /// <summary>供GPU裁剪和光栅化使用的位置。</summary>
                float4 positionHCS : SV_POSITION;
                /// <summary>颜色贴图经过平铺和偏移的UV。</summary>
                float2 baseUV : TEXCOORD0;
                /// <summary>噪声贴图经过平铺和偏移的UV。</summary>
                float2 noiseUV : TEXCOORD1;
                /// <summary>变换到世界空间并经过插值的法线，片元阶段重新归一化。</summary>
                float3 normalWS : TEXCOORD2;
            };

            // 两张贴图和采样器，和 S4 一样。
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            // CBUFFER：非贴图属性都放这里，兼容 SRP Batcher。
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _BaseMap_ST;
                float4 _NoiseMap_ST;
                float _DissolveAmount;

                // 发亮区宽度。
                float _EdgeWidth;
                // 新增：高温色（贴缺口最烫的地方）。
                half4 _HotColor;
                // 冷端颜色（往外冷却后的橙红）。
                half4 _EdgeColor;
                // 自发光亮度乘数。
                float _EdgeIntensity;

                // 新增：焦化过渡宽度。
                float _CharWidth;
                // 新增：焦化压暗比例。
                float _CharStrength;
                // 新增：闪动强度。
                float _FlickerStrength;
                // 新增：闪动速度。
                float _FlickerSpeed;
            CBUFFER_END

            // 顶点阶段：沿用位置与UV变换，再把模型法线变换到世界空间。
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.baseUV = TRANSFORM_TEX(input.uv, _BaseMap);
                output.noiseUV = TRANSFORM_TEX(input.uv, _NoiseMap);
                // 使用专门的法线变换函数，非均匀缩放时也能保持正确朝向。
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // ---------- 裁剪部分：和 S3/S4 完全一样 ----------
                // 关键：这里用的 noise 不随时间变化。
                // 如果让噪声随时间动，clip 的判定也会变，已经消失的地方可能重新长出来。
                // 所以闪动只影响颜色，不影响这个 noise。
                float noise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV).r;
                // lerp(a, b, t) = a + (b - a) * t
                float threshold = lerp(-0.01, 1.01, _DissolveAmount);
                float dissolveDistance = noise - threshold;
                clip(dissolveDistance);

                // ---------- 新增1：把 dissolveDistance 归一化到 0~1 ----------
                // _EdgeWidth的滑动条下限为正数，直接使用材质里的宽度。
                // t = 0 表示贴着缺口边缘；t = 1 表示刚好到发亮区外边界。
                // 返回 clamp(x, 0, 1)
                float t = saturate(dissolveDistance / _EdgeWidth);

                // ---------- 新增2：整层燃烧效果在进度起始时淡入 ----------
                // smoothstep(0.0, 0.04, _DissolveAmount)：进度 0 附近淡入，
                // 防止进度0时因为噪声值小的像素误判出亮边。
                float burnActive = smoothstep(0.0, 0.04, _DissolveAmount);

                // ---------- 新增3：热量衰减 + 双色渐变 ----------
                // heat：从缺口(1)到发亮区外边界(0)的平滑衰减。
                //   1 - smoothstep(0,1,t)：t=0 时 heat=1（最热），t=1 时 heat=0（冷却）。
                float heat = 1.0 - smoothstep(0.0, 1.0, t);

                // heatColor：在"高温色"和"冷端色"之间插值。
                //   t=0 附近：smoothstep(0,0.7,t)≈0 → 接近 _HotColor（白黄）
                //   t=0.7 之后：smoothstep≈1 → 接近 _EdgeColor（橙红）
                // 所以从缺口往外看，颜色是"白黄 → 橙红"的渐变，不是 S4 的纯色。
                half3 heatColor = lerp(_HotColor.rgb, _EdgeColor.rgb, smoothstep(0.0, 0.7, t));

                // ---------- 新增4：焦化遮罩 ----------
                // charMask：发亮区外侧一段范围内的"焦化强度"。
                //   dissolveDistance < _EdgeWidth：在发亮区内，charMask=1（完全焦化）
                //   dissolveDistance 从 _EdgeWidth 到 _EdgeWidth+_CharWidth：charMask 从1降到0
                //   dissolveDistance > _EdgeWidth+_CharWidth：charMask=0（不再焦化）
                // 再乘 burnActive，保证进度0时焦化也关闭。
                float charMask = (1.0 - smoothstep(_EdgeWidth, _EdgeWidth + _CharWidth, dissolveDistance)) * burnActive;

                // ---------- 新增5：原图被焦化压暗 ----------
                // 先把原图采样出来（和 S4 一样），再乘 (1 - _CharStrength * charMask)。
                //   charMask=0：乘1，原图不变
                //   charMask=1：乘 (1 - _CharStrength)，默认约0.15，原图被压暗到15%
                // 这样焦化区保留原图纹理的痕迹，不是纯黑，也不是纯色覆盖。
                half3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.baseUV).rgb * _BaseColor.rgb;
                half3 charredBase = baseColor * (1.0 - _CharStrength * charMask);

                // ---------- 新增6：闪动 ----------
                // detail：再用同一张噪声图，但 UV 乘3倍（更高频），得到一个细节值。
                //   用它的目的是让不同位置的闪动"相位不同"，不会整片同时闪。
                float detail = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.noiseUV * 3.0).r;

                // pulse：正弦波，范围0~1，随时间变化。
                //   detail * 6.2831853（约2π）：把0~1的细节映射到0~2π的相位偏移。
                //   所以每个位置的 pulse 相位不同，看起来是"零散地闪"，不是整片同步闪。
                float pulse = 0.5 + 0.5 * sin(_Time.y * _FlickerSpeed + detail * 6.2831853);

                // flicker：闪动乘数。
                //   _FlickerStrength=0：lerp(1, ..., 0) = 1，不闪。
                //   _FlickerStrength=1：完全跟随 pulse，在 0.55 和 1.0 之间起伏。
                //   中间值：在"不闪"和"强闪"之间插值。
                float flicker = lerp(1.0, lerp(0.55, 1.0, pulse), _FlickerStrength);

                // ---------- 新增7：自发光（加法） ----------
                // emission = 热量颜色 × (亮度 × 热量衰减 × 闪动 × 总开关)
                //   贴缺口：heat≈1，emission 最大
                //   往外：  heat→0，emission 衰减到0
                //   闪动：  flicker 在0.55~1之间起伏
                // 注意这里是"加法"：最终颜色 = 压暗后的原图 + 自发光。
                // 和 S4 的 lerp 替换不同，加法让焦化区的纹理还能透出来，同时叠一层光。
                half3 emission = heatColor * (_EdgeIntensity * heat * flicker * burnActive);

                // ---------- S5a新增：主光照漫反射 ----------
                // 顶点法线经过插值后不一定仍是单位向量，计算夹角前重新归一化。
                float3 normalWS = normalize(input.normalWS);
                // URP提供主方向光的方向、颜色和衰减；color已包含灯光强度。
                Light mainLight = GetMainLight();
                // direction指向光源。单位向量点积等于夹角余弦，背光时为负。
                // saturate把点积限制在0到1，背光表面不贡献直接光。
                half NdotL = saturate(dot(normalWS, mainLight.direction));
                // 只有焦化后的表面底色乘灯光。本批没有环境光、高光或阴影采样。
                // 对本课唯一的方向光，distanceAttenuation通常为1，并非模拟距离衰减。
                half3 litBase = charredBase * mainLight.color * (NdotL * mainLight.distanceAttenuation);

                // 余烬独立相加，因此背光处或把灯光强度设为0时，余烬仍可发亮。
                // 最终图像还会经过场景中固定的Tonemapping及可选Bloom。
                return half4(litBase + emission, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
