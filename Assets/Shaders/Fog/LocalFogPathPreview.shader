// R3第二步新增：输出经过局部雾盒且位于不透明表面之前的视线长度。
Shader "Hidden/LocalFog/PathPreview"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off
        Pass
        {
            Name "LocalFogPathPreview"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "LocalFogGeometry.hlsl"

            float4 Frag(Varyings input) : SV_Target
            {
                float3 origin, direction;
                float distanceLimit;
                GetLocalFogRay(input.uv, origin, direction, distanceLimit);
                float lengthInBox = VolumePathLength(origin, direction, distanceLimit);
                float gray = saturate(lengthInBox / _LocalFogWhiteDistance);
                return float4(gray.xxx, 1);
            }
            ENDHLSL
        }
    }
}
