Shader "EnemyEffects/Boss Armor Embers"
{
    Properties
    {
        _Color ("装备底色", Color) = (1,1,1,1)
        _MainTex ("装备底图", 2D) = "white" {}
        _Cutoff ("透明裁剪阈值", Range(0,1)) = .5
        [Normal] _BumpMap ("法线", 2D) = "bump" {}
        _BumpScale ("法线强度", Float) = 1
        _MetallicGlossMap ("金属度与光滑度", 2D) = "white" {}
        [Gamma] _Metallic ("金属度", Range(0,1)) = 0
        _Glossiness ("光滑度", Range(0,1)) = .5
        _GlossMapScale ("光滑度比例", Range(0,1)) = 1
        _OcclusionMap ("环境遮蔽", 2D) = "white" {}
        _OcclusionStrength ("环境遮蔽强度", Range(0,1)) = 1
        [NoScaleOffset] _EmissionMap ("余烬遮罩 R 范围 / G 热芯 / B 变化偏移 / A 焦边", 2D) = "black" {}
        [NoScaleOffset] _EmberGrain ("余烬粗细纹理", 2D) = "gray" {}
        [Toggle(_CLOTH_BURN)] _ClothBurn ("布料烧损", Float) = 0
        [NoScaleOffset] _ClothWearMap ("允许烧损的布边与小孔", 2D) = "black" {}
        _IntactHeat ("完整布面热芯亮度", Range(0,2)) = 0
        _ClothCharDepth ("布料焦黑深度", Range(0,1)) = 0
        _FiberHeat ("织纹热芯强度", Range(0,2)) = 0
        _ClothRimStrength ("烧边余烬可见度", Range(0,3)) = 1
        [HDR] _EmissionColor ("余烬亮度", Color) = (1,1,1,1)
        [HDR] _CoalColor ("暗红焦边", Color) = (.45,.022,.012,1)
        [HDR] _WarmColor ("橙红余烬", Color) = (1.08,.20,.032,1)
        [HDR] _HotColor ("橙黄热芯", Color) = (1.45,.57,.13,1)
        _HeatSpeed ("热芯变化速度", Range(0,2)) = .68
        _HeatVariation ("热芯变化幅度", Range(0,1)) = .68
        _ScorchStrength ("焦黑和失去光泽的程度", Range(0,1)) = .76
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("裁掉背面", Float) = 2
        [HideInInspector] _EmberIgnition ("点亮进度", Float) = 0
        [HideInInspector] _ClothBurnProgress ("布料烧损进度", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _OcclusionMap, _EmissionMap;
        float4 _MainTex_ST;
        half4 _Color, _EmissionColor;
        half _Cutoff, _Metallic, _Glossiness, _GlossMapScale, _BumpScale, _OcclusionStrength;
        float3 _LightDirection, _LightPosition;
    sampler2D _EmberGrain;
    #if defined(_CLOTH_BURN)
    sampler2D _ClothWearMap;
    half _ClothBurnProgress;
    half _ClothRimStrength;

    // 只在手绘遮罩内推进裁剪线。低处有细孔，高处保留织纹和原轮廓。
    half ClothDistance(float2 uv)
    {
        half wear = tex2D(_ClothWearMap, uv).r;
        half detail = tex2D(_EmberGrain, uv * 14).g;
        return lerp(1.13, .59, _ClothBurnProgress) - wear * (.78 + .31 * detail);
    }
    #endif

        half StandardAlpha(float2 uv) { return tex2D(_MainTex,uv).a * _Color.a; }
        half3 StandardAlbedo(float4 uv) { return tex2D(_MainTex,uv.xy).rgb * _Color.rgb; }
        half2 StandardMetallicGloss(float2 uv)
        {
            #if defined(_METALLICGLOSSMAP)
                return tex2D(_MetallicGlossMap,uv).ra * half2(1,_GlossMapScale);
            #else
                return half2(_Metallic,_Glossiness);
            #endif
        }
        #define BOSS_URP 1
        #include "BossArmorBurnLighting.cginc"
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; };
        struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 tangentWS:TEXCOORD2; float2 uv:TEXCOORD3; };
        Varyings ArmorVertex(Attributes v)
        {
            Varyings o;
            o.positionWS=TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS=TransformWorldToHClip(o.positionWS);
            o.normalWS=TransformObjectToWorldNormal(v.normalOS);
            o.tangentWS=half4(TransformObjectToWorldDir(v.tangentOS.xyz),v.tangentOS.w*GetOddNegativeScale());
            o.uv=TRANSFORM_TEX(v.uv,_MainTex);
            return o;
        }
        Varyings ArmorShadow(Attributes v)
        {
            Varyings o=ArmorVertex(v);
            float3 direction=_LightDirection;
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
            direction=normalize(_LightPosition-o.positionWS);
            #endif
            o.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,direction)));
            return o;
        }
        void CutArmor(float2 uv)
        {
            half alpha=Alpha(uv);
            #if defined(_ALPHATEST_ON)
            clip(alpha-_Cutoff);
            #endif
        }
        half4 ArmorDepth(Varyings i):SV_Target { CutArmor(i.uv); return 0; }
        half4 ArmorForward(Varyings i):SV_Target
        {
            CutArmor(i.uv);
            InputData input=(InputData)0;
            input.positionWS=i.positionWS;
            input.positionCS=i.positionCS;
            half3 normal=normalize(i.normalWS);
            #if defined(_NORMALMAP)
            half3 tangent=normalize(i.tangentWS.xyz);
            normal=normalize(TransformTangentToWorld(UnpackNormalScale(tex2D(_BumpMap,i.uv),_BumpScale),half3x3(tangent,cross(normal,tangent)*i.tangentWS.w,normal)));
            #endif
            input.normalWS=normal;
            input.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
            input.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
            input.bakedGI=SampleSH(normal);
            input.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
            input.shadowMask=half4(1,1,1,1);
            SurfaceData surface=(SurfaceData)0;
            surface.albedo=Albedo(float4(i.uv,0,0));
            half2 metalGloss=MetallicGloss(i.uv);
            surface.metallic=metalGloss.x;
            surface.smoothness=metalGloss.y;
            surface.normalTS=half3(0,0,1);
            surface.occlusion=lerp(1,tex2D(_OcclusionMap,i.uv).g,_OcclusionStrength);
            surface.emission=Emission(i.uv);
            surface.alpha=1;
            half4 color=UniversalFragmentPBR(input,surface);
            color.rgb=MixFog(color.rgb,ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
            return color;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ArmorVertex
            #pragma fragment ArmorForward
            #pragma shader_feature_local _CLOTH_BURN
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _METALLICGLOSSMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ArmorShadow
            #pragma fragment ArmorDepth
            #pragma shader_feature_local _CLOTH_BURN
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ArmorVertex
            #pragma fragment ArmorDepth
            #pragma shader_feature_local _CLOTH_BURN
            #pragma shader_feature_local _ALPHATEST_ON
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _EmberGrain;
    #if defined(_CLOTH_BURN)
    sampler2D _ClothWearMap;
    half _ClothBurnProgress;
    half _ClothRimStrength;

    // 只在手绘遮罩内推进裁剪线。低处有细孔，高处保留织纹和原轮廓。
    half ClothDistance(float2 uv)
    {
        half wear = tex2D(_ClothWearMap, uv).r;
        half detail = tex2D(_EmberGrain, uv * 14).g;
        return lerp(1.13, .59, _ClothBurnProgress) - wear * (.78 + .31 * detail);
    }
    #endif
    ENDCG

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertBase
            #pragma fragment fragBase
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _METALLICGLOSSMAP
            #pragma shader_feature_local _CLOTH_BURN
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "BossArmorBurnLighting.cginc"
            ENDCG
        }
        Pass
        {
            Name "FORWARD_DELTA"
            Tags { "LightMode"="ForwardAdd" }
            Cull [_Cull]
            ZWrite Off
            Blend One One
            Fog { Color (0,0,0,0) }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _METALLICGLOSSMAP
            #pragma shader_feature_local _CLOTH_BURN
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog

            #include "BossArmorBurnLighting.cginc"
            ENDCG
        }
        Pass
        {
            Name "SHADOWCASTER"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex ClothShadowVert
            #pragma fragment ClothShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _CLOTH_BURN
            #pragma multi_compile_shadowcaster

            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color;
            half _Cutoff;

            struct ShadowVaryings
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ShadowVaryings ClothShadowVert(appdata_base v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            half4 ClothShadowFrag(ShadowVaryings i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(tex2D(_MainTex, i.uv).a * _Color.a - _Cutoff);
                #endif
                #if defined(_CLOTH_BURN)
                clip(ClothDistance(i.uv));
                #endif
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback "Standard"
}
