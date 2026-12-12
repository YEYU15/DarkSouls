#if !defined(BOSS_URP)
#define UNITY_SETUP_BRDF_INPUT MetallicSetup
// 沿用 Unity Standard 的光照，用相同的裁剪线处理主光与附加光。
#define Emission StandardEmission
#define Albedo StandardAlbedo
#define MetallicGloss StandardMetallicGloss
#define Alpha StandardAlpha
#include "UnityStandardInput.cginc"
#undef Emission
#undef Albedo
#undef MetallicGloss
#undef Alpha
#endif

half4 _CoalColor, _WarmColor, _HotColor;
half _IntactHeat, _ClothCharDepth, _FiberHeat, _EmberIgnition, _HeatSpeed, _HeatVariation, _ScorchStrength;

half Alpha(float2 uv)
{
    #if defined(_CLOTH_BURN)
    clip(ClothDistance(uv));
    #endif
    return StandardAlpha(uv);
}

half3 Albedo(float4 texcoords)
{
    half4 mask = tex2D(_EmissionMap, texcoords.xy);
    half charred = mask.a * _EmberIgnition;
    #if defined(_CLOTH_BURN)
    // 缝外先焦黑，热芯才贴着最后一点布纤维亮起来。
    half distance = ClothDistance(texcoords.xy);
    half burnt = (1 - smoothstep(.025, .32, distance)) * _EmberIgnition;
    charred = max(charred, burnt);
    #endif
    half3 original = StandardAlbedo(texcoords);
    if (_ClothCharDepth > 0)
    {
        // 留在缺口外的焦布吸光，仍能看见原来的织纹和褶皱。
        half soot = smoothstep(.025, .75, charred * _ScorchStrength);
        return original * (1 - soot * _ClothCharDepth);
    }
    charred *= _ScorchStrength;
    half red = charred * smoothstep(.04, .68, mask.r);
    return original * lerp(half3(1,1,1), half3(.56,.37,.32), charred) +
        half3(.072,.012,.006) * red;
}

half2 MetallicGloss(float2 uv)
{
    half2 surface = StandardMetallicGloss(uv);
    half charred = tex2D(_EmissionMap, uv).a * _EmberIgnition * _ScorchStrength;
    surface.y *= 1 - .53 * charred;
    return surface;
}

half3 Emission(float2 uv)
{
    half3 mask = tex2D(_EmissionMap, uv).rgb;
    float time = _Time.y * _HeatSpeed;
    half slow = tex2D(_EmberGrain, uv * 5.4 + float2(time * .11, -time * .17)).r;
    half grain = tex2D(_EmberGrain, uv * 23 + float2(-time * .25, time * .20)).g;
    half pulse = .5 + .5 * sin(time * 2.7 + mask.b * 8.1 + dot(uv, float2(11, -6)) + slow * 2);
    half heat = saturate(mask.g * (1 - _HeatVariation * .83 * (1 - pulse)) + (grain - .5) * .13);
    half3 color = lerp(_CoalColor.rgb, _WarmColor.rgb, smoothstep(.20, .70, heat));
    color = lerp(color, _HotColor.rgb, smoothstep(.61, .99, heat));
    half flecks = lerp(.62, 1, smoothstep(.21, .74, grain));
    half ember = mask.r * flecks * (.55 + .45 * smoothstep(.14, .87, heat));
    half3 emission = color * ember;
    // 织纹固定在布料 UV 上。热峰沿布面推进，只在它经过时点亮局部纤维。
    half fiberHeat = 0;
    if (_FiberHeat > 0)
    {
        half threads = tex2D(_EmberGrain, uv * float2(18, 32)).g;
        half wave = .5 + .5 * sin(time * 4.2 + dot(uv, float2(49, -32)) + mask.b * 3.1 + slow * 2.4);
        fiberHeat = smoothstep(.53, .87, wave * .65 + threads * .35) * smoothstep(.18, .78, threads);
        half fuel = mask.r * (.42 + .58 * mask.g);
        emission = emission * (.44 + .50 * threads) +
            lerp(_WarmColor.rgb, _HotColor.rgb, fiberHeat) * fuel * fiberHeat * _FiberHeat;
    }
    #if defined(_CLOTH_BURN)
    half distance = ClothDistance(uv);
    // 剩下的布边以暗红为主，少量断开的纤维在退热前短暂橙亮。
    half rim = 1 - smoothstep(.011, .193, distance);
    half hotFiber = smoothstep(.45, .87, grain * .62 + pulse * .38);
    half cooling = lerp(1, .71, smoothstep(.72, 1, _ClothBurnProgress));
    half fringe = (1 - smoothstep(.05, .29, distance)) * (.28 + .24 * grain);
    half3 fibers = lerp(_CoalColor.rgb * .65, _WarmColor.rgb, hotFiber * cooling) * rim * (.24 + .76 * hotFiber);
    // 内圈保持断续热芯，外圈只给焦布纤维留较宽的暗红过渡。
    fibers = fibers * (.56 + .44 * fiberHeat) + lerp(_WarmColor.rgb, _HotColor.rgb, fiberHeat * fiberHeat) * rim * fiberHeat * _FiberHeat;
    // 烧损图的红通道控制缺口，透明通道单独控制这段破边还剩多少余火。
    half rimHeat = tex2D(_ClothWearMap, uv).a;
    emission += rimHeat * (fibers + _CoalColor.rgb * fringe) * _ClothRimStrength * smoothstep(0, .32, _ClothBurnProgress);
    #endif
    // 热芯退暗时让焦布重新显露，只压低布料的冷余烬。
    emission *= 1 - _ClothCharDepth * .62 * (1 - fiberHeat);
    #if defined(_CLOTH_BURN)
    if (_IntactHeat > 0)
    {
        // 从裁剪距离还原烧损遮罩值。只在完好布面加热，过渡到烧孔外沿时逐渐交回原来的边缘光照。
        half wear = lerp(1.13, .59, _ClothBurnProgress) - distance;
        half intact = 1 - smoothstep(.006, .10, wear);
        half fibersFixed = tex2D(_EmberGrain, uv * float2(79, 58)).g;
        half clumps = tex2D(_EmberGrain, uv * float2(8, 14)).r;
        half cycle = .5 + .5 * sin(time * 3.8 + mask.b * 6.28 + clumps * 1.45);
        half active = lerp(1, smoothstep(.13, .89, cycle), saturate(_HeatVariation * 1.6));
        // 焦痕和纤维都固定在 UV 上，同一段纤维只改变温度。少量纤维越过亮橙的阈值。
        half fleck = smoothstep(.40, .64, fibersFixed * .81 + clumps * .19);
        half core = mask.g * active * fleck;
        half3 ash = _CoalColor.rgb * mask.r * (.14 + .20 * active);
        half3 fire = lerp(_WarmColor.rgb, _HotColor.rgb, smoothstep(.25, .72, core));
        emission = lerp(emission, ash + fire * core * _IntactHeat, intact);
    }
    #endif
    return emission * _EmissionColor.rgb * _EmberIgnition;
}

#if !defined(BOSS_URP)
#include "UnityStandardCoreForward.cginc"
#endif
