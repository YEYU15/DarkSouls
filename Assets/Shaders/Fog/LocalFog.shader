// R3第三步新增：只对入盒至出盒/表面之间的路径计算解析高度雾，再与原场景混合。
Shader "Hidden/LocalFog/Fog"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha, Zero One
        Pass
        {
            Name "LocalFog"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "LocalFogGeometry.hlsl"

            float4 _FogColor;
            float _BaseDensity;
            float _Falloff;
            float _GroundY;
            float4 _HeightFogSunDirection;
            float4 _HeightFogSunColor;
            float _SunScatteringStrength;

            // R3第三步新增：沿用R2的稳定解析积分，含水平极限与对数域溢出限制。
            float OpticalDepth(float camHeight, float dirY, float dist)
            {
                if (_BaseDensity <= 0 || dist <= 0)
                    return 0;
                float falloff = max(_Falloff, 0.01);
                float startExponent = -camHeight / falloff;
                float endExponent = -(camHeight + dirY * dist) / falloff;
                float q = abs(dirY * dist / falloff);
                float ratio = q < 0.01 ? 1 - q * 0.5 + q * q / 6 : (1 - exp(-q)) / q;
                float logDepth = log(_BaseDensity) + log(dist) + max(startExponent, endExponent) + log(ratio);
                return exp(min(logDepth, 4.382026635));
            }

            // R3第三步新增：沿用R2峰值为1、g=0.6的方向增亮公式，不计算太阳阴影。
            float3 SunScattering(float3 viewDirection)
            {
                float mu = clamp(dot(viewDirection, _HeightFogSunDirection.xyz), -1.0, 1.0);
                float inverseRoot = rsqrt(max(1.36 - 1.2 * mu, 1e-4));
                float phase = 0.064 * inverseRoot * inverseRoot * inverseRoot;
                return _HeightFogSunColor.rgb * (_SunScatteringStrength * phase);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 origin, direction;
                float distanceLimit;
                GetLocalFogRay(input.uv, origin, direction, distanceLimit);
                float enter, exit;
                if (!VolumeInterval(origin, direction, distanceLimit, enter, exit)) return half4(0, 0, 0, 0);
                // 从真正入盒点开始，而不是把相机到盒前的空气也算成雾。
                float entryHeight = origin.y + direction.y * enter - _GroundY;
                float tau = OpticalDepth(entryHeight, direction.y, exit - enter);
                float amount = saturate(1 - exp(-tau));
                float3 color = _FogColor.rgb + SunScattering(direction);
                // 返回雾色和雾量，由Blend读取原场景颜色；未经过盒子的像素不改变。
                return half4(color, amount);
            }
            ENDHLSL
        }
    }
}
