// 深度诊断：自定义顶点函数直接生成全屏UV，不依赖Blit.hlsl或其隐式状态。
// 数据由HeightFogFeature的MaterialPropertyBlock绑定，不覆盖URP的全局深度或矩阵。
Shader "Hidden/HeightFog/DepthPreview"
{
    Properties
    {
        // 0视线距离色带，1原始深度，2世界高度，3视线距离，4UV，5纹理尺寸，
        // 6原始值放大，7原始值拉伸，8采样与Load之差，9线性眼空间深度。
        _DebugMode ("诊断模式 0-9", Range(0, 9)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off
        Pass
        {
            Name "FogDepthPreview"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X_FLOAT(_HeightFogDepthTexture);
            float4 _HeightFogDepthSize;
            float4 _HeightFogDepthScaleBias;
            float4 _HeightFogCameraPosition;
            float4x4 _HeightFogInvViewProjection;
            float4x4 _HeightFogView;
            CBUFFER_START(UnityPerMaterial)
                float _DebugMode;
            CBUFFER_END

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            half3 DistanceRamp(float t)
            {
                t = saturate(t);
                if (t < 0.25) return lerp(half3(1, 0.15, 0.1), half3(1, 0.95, 0.2), t * 4);
                if (t < 0.50) return lerp(half3(1, 0.95, 0.2), half3(0.2, 1, 0.35), (t - 0.25) * 4);
                if (t < 0.75) return lerp(half3(0.2, 1, 0.35), half3(0.15, 0.75, 1), (t - 0.5) * 4);
                return lerp(half3(0.15, 0.75, 1), half3(0.15, 0.2, 0.85), (t - 0.75) * 4);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * _HeightFogDepthScaleBias.xy + _HeightFogDepthScaleBias.zw;
                // 无MSAA、同分辨率、逐像素读取；先把原始深度与重建诊断分开。
                float rawDepth = SAMPLE_TEXTURE2D_X(_HeightFogDepthTexture, sampler_PointClamp, uv).r;
                int mode = (int)round(_DebugMode);
                if (mode == 4) return float4(uv, 0, 1);
                if (mode == 5) return float4(_HeightFogDepthSize.xy * 100, 0, 1);
                if (mode == 1) return float4(rawDepth.xxx, 1);
                if (mode == 6) return float4(saturate(rawDepth * 10).xxx, 1);
                if (mode == 7) return float4(saturate((rawDepth - 0.04) * 25).xxx, 1);
                if (mode == 8)
                {
                    uint2 pixel = (uint2)clamp(uv * _HeightFogDepthSize.zw, 0.0, _HeightFogDepthSize.zw - 1.0);
                    float loaded = LOAD_TEXTURE2D_X(_HeightFogDepthTexture, pixel).r;
                    return float4(saturate(abs(rawDepth - loaded) * 1000).xxx, 1);
                }

                // D3D11反向Z：几何远处趋近0，天空清除值为0；其他API按各自NDC范围转换。
                #if UNITY_REVERSED_Z
                    if (rawDepth <= 1e-7) return float4(0, 0, 0, 1);
                    float deviceDepth = rawDepth;
                #else
                    if (rawDepth >= 1.0 - 1e-7) return float4(0, 0, 0, 1);
                    float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif

                // 显式的每相机矩阵，不依赖当前Draw中的UNITY_MATRIX_I_VP是否被其他代码改写。
                float3 worldPosition = ComputeWorldSpacePosition(uv, deviceDepth, _HeightFogInvViewProjection);
                float distanceToCamera = distance(worldPosition, _HeightFogCameraPosition.xyz);
                if (mode == 2) return float4(saturate(worldPosition.y / 10).xxx, 1);
                if (mode == 3) return float4(saturate(distanceToCamera / 50).xxx, 1);
                if (mode == 9)
                {
                    float eyeDepth = -mul(_HeightFogView, float4(worldPosition, 1)).z;
                    return float4(saturate(eyeDepth / 50).xxx, 1);
                }
                return float4(DistanceRamp(distanceToCamera / 50), 1);
            }
            ENDHLSL
        }
    }
}
