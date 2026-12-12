Shader "DarkSouls/Environment/AshShallowWater"
{
    Properties
    {
        _SkyTex ("阴云全景天空反射贴图", 2D) = "gray" {}
        _NormalMap ("水面微涟漪法线贴图", 2D) = "bump" {}
        _DeepWaterColor ("积水深处冷炭黑吸收色", Color) = (0.024, 0.030, 0.038, 1.0)
        _WetEdgeColor ("水洼边缘浸湿暗石色", Color) = (0.042, 0.048, 0.058, 1.0)
        _SkyReflectTint ("阴云天光镜面反射色调", Color) = (0.82, 0.86, 0.91, 1.0)
        _RippleScale ("微风涟漪空间密度", Float) = 0.48
        _RippleStrength ("微风涟漪法线扰动强度", Range(0.0, 0.5)) = 0.048
        _RippleSpeed ("微风涟漪流动速度", Float) = 0.14
        _FresnelPower ("菲涅尔掠射反射指数", Range(1.0, 8.0)) = 3.1
        _MinReflectivity ("垂直俯视基础反射率", Range(0.0, 1.0)) = 0.13
        _MaxOpacity ("积水中心最大不透明度", Range(0.0, 1.0)) = 0.82
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
        }

        Pass
        {
            Name "ForwardShallowWater"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SkyTex);     SAMPLER(sampler_SkyTex);
            TEXTURE2D(_NormalMap);  SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepWaterColor;
                float4 _WetEdgeColor;
                float4 _SkyReflectTint;
                float _RippleScale;
                float _RippleStrength;
                float _RippleSpeed;
                float _FresnelPower;
                float _MinReflectivity;
                float _MaxOpacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half3 SampleOvercastPanorama(float3 reflDir)
            {
                float3 d = normalize(reflDir);
                d.y = abs(d.y) * 0.58 + 0.03;
                d = normalize(d);
                float u = atan2(d.z, d.x) * INV_TWO_PI + 0.5;
                float v = saturate(asin(clamp(d.y, -1.0, 1.0)) * INV_PI + 0.5);
                half3 rawSky = SAMPLE_TEXTURE2D(_SkyTex, sampler_SkyTex, float2(u, v)).rgb;
                // 强化阴云亮暗层次对比，使浅水池面映出清晰的苍白破云天光与冷灰暗云倒影
                return saturate((rawSky - 0.52) * 1.65 + 0.56);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float depthWeight = saturate(input.color.a);
                if (depthWeight <= 0.006)
                {
                    discard;
                }

                // 外圈（0..0.38）仅做湿石压暗（低Alpha暗色浸润），内圈（0.38..1.0）形成清晰镜面积水洼
                float poolMask = smoothstep(0.34, 0.58, depthWeight);
                float dampRimMask = smoothstep(0.02, 0.34, depthWeight);

                float t = _Time.y * _RippleSpeed;
                float2 wp = input.positionWS.xz * _RippleScale;
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, wp + float2(t * 0.37, t * 0.21)));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, wp * 1.63 - float2(t * 0.29, -t * 0.33)));

                float waveA = sin(input.positionWS.x * 3.8 + input.positionWS.z * 2.9 + t * 2.4);
                float waveB = cos(input.positionWS.x * 5.3 - input.positionWS.z * 4.7 - t * 1.9);
                float2 analyticWave = float2(waveA + waveB, waveA - waveB) * 0.14;

                float2 rippleXZ = ((n1.xy + n2.xy) * 0.5 + analyticWave) * (_RippleStrength * (0.20 + 0.80 * poolMask));
                float3 N = normalize(float3(rippleXZ.x, 1.0, rippleXZ.y));

                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);
                float reflectFactor = lerp(_MinReflectivity, 0.94, fresnel) * poolMask + (0.05 * fresnel * dampRimMask * (1.0 - poolMask));

                float3 R = reflect(-V, N);
                half3 skyPano = SampleOvercastPanorama(R) * _SkyReflectTint.rgb;
                half3 envProbe = GlossyEnvironmentReflection(R, 0.05, 1.0);
                half3 skyRefl = lerp(skyPano, (skyPano * 0.72 + envProbe * 0.28), 0.45);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowAtten = lerp(0.42, 1.0, mainLight.shadowAttenuation);

                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 128.0) * mainLight.shadowAttenuation * poolMask * 0.65;

                half3 baseBody = lerp(_WetEdgeColor.rgb, _DeepWaterColor.rgb, poolMask) * (0.50 + 0.50 * shadowAtten);
                half3 waterCol = lerp(baseBody, skyRefl * shadowAtten, saturate(reflectFactor)) + mainLight.color * spec;

                float poolAlpha = lerp(0.56, _MaxOpacity, fresnel);
                float alpha = lerp(dampRimMask * 0.42, poolAlpha, poolMask);
                waterCol = MixFog(waterCol, input.fogFactor);
                return half4(waterCol, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
