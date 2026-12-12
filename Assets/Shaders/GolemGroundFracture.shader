Shader "DarkSouls/GolemGroundFracture"
{
    Properties
    {
        [NoScaleOffset] _Pavement("触地处铺面",2D)="white"{}
        [HideInInspector] _DepthWrite("深度写入",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_DepthWrite]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Pavement); SAMPLER(sampler_Pavement);
            CBUFFER_START(UnityPerMaterial)
                float _ImpactAge, _UsePavement, _DepthWrite, _CraterRadius;
            CBUFFER_END
            struct Input
            {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float2 uv:TEXCOORD0;
                float4 anim:TEXCOORD1;
                float4 motion:TEXCOORD2;
            };
            struct Output
            {
                float4 position:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float4 state:TEXCOORD3;
                float2 pavement:TEXCOORD4;
            };
            float Hash(float2 v)
            {
                float3 p=frac(v.xyx*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise(float2 p)
            {
                float2 cell=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),
                            lerp(Hash(cell+float2(0,1)),Hash(cell+1),f.x),f.y);
            }
            // 原作的第二拍沿地面亮起。只让双拳裂口下的局部尘石短暂受暖光，再回到场景光照。
            float Aftershock(float age)
            {
                return smoothstep(.26,.39,age)*(1-smoothstep(.41,.64,age));
            }
            Output Vertex(Input i)
            {
                Output o;
                float3 p=i.vertex.xyz;
                float age=_ImpactAge-i.anim.y, kind=i.anim.x;
                float3 n=i.normal;
                if(kind<1.5)
                {
                    float lift=smoothstep(0,.105,age)*(1-smoothstep(.16,.61,age));
                    p.y+=(i.anim.z+i.anim.w)*lift-.012;
                    p.xz+=i.motion.xy*lift;
                    n.xz-=normalize(i.motion.xy+1e-6)*n.y*i.motion.w*lift;
                }
                else if(kind>7.5 && kind<8.5)
                {
                    float t=saturate(age/i.anim.w);
                    float arc=4*t*(1-t);
                    float angle=t*(2.0+frac(i.motion.z)*2.8);
                    float2 spin=float2(cos(angle),sin(angle));
                    float2 axis=normalize(i.motion.xy);
                    p.xz+=i.motion.xy*t+axis*(dot(i.uv,float2(spin.x,-spin.y))-i.uv.x);
                    p.y+=dot(i.uv,spin.yx)-i.uv.y+i.anim.z*arc;
                    float h=dot(n.xz,axis);
                    n.xz+=axis*(h*(spin.x-1)-n.y*spin.y);
                    n.y=h*spin.y+n.y*spin.x;
                }
                else if(kind>4.5)
                {
                    float press=smoothstep(0,(kind<5.5 || kind>8.5)?.075:.15,age)*(1-smoothstep(.57,1.02,age));
                    if(kind>5.5 && kind<7.5)
                        press+=.45*Aftershock(age);
                    p.y+=i.anim.z*press;
                    p.xz+=i.motion.xy*press;
                }
                else if(kind>3.5)
                {
                    float t=saturate(age/.84);
                    p.xz+=i.motion.xy*(1-pow(1-t,2.1));
                    p.y+=i.anim.z*sin(t*3.14159);
                }
                else
                {
                    p.y+=lerp(-.011,i.anim.z,smoothstep(0,.095,age));
                }
                o.pavement=i.motion.xy;
                o.world=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.world);
                if((kind>8.5 || (kind>4.5 && kind<5.5)) && p.y<0)
                {
                    // 原场景铺面仍参与遮挡。把坑内顶点的深度压到地表薄层，保留视差以及角色在坑前的遮挡。
                    float3 viewOS=TransformWorldToObjectDir(GetWorldSpaceViewDir(o.world));
                    float3 proxy=p+viewOS*(-p.y/max(viewOS.y,.18));
                    float grazing=smoothstep(.12,.48,viewOS.y);
                    proxy.xz=lerp(p.xz,proxy.xz,grazing);
                    proxy.y=(kind>8.5?.011:.001)+.006*(1-i.anim.w);
                    o.position=TransformObjectToHClip(proxy);
                }
                o.normal=TransformObjectToWorldNormal(normalize(n));
                o.uv=i.uv;
                o.state=float4(kind,age,i.motion.z,(kind>8.5 || (kind>4.5 && kind<5.5))?i.anim.w:length(i.vertex.xz));
                return o;
            }
            half4 Fragment(Output i):SV_Target
            {
                float kind=i.state.x, age=i.state.y, seed=i.state.z;
                clip(age);
                float2 p=i.world.xz;
                if(kind>4.5)
                {
                    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                    float3 n=normalize(i.normal);
                    float3 light=max(.15,SampleSH(n))+sun.color*(.10+.76*sun.shadowAttenuation*saturate(dot(n,sun.direction)));
                    float grit=Noise(p*34+seed)*.66+Noise(p*97)*.34;
                    float3 stone=lerp(float3(.11,.10,.09),float3(.32,.29,.24),grit);
                    float3 pavement=lerp(stone,SAMPLE_TEXTURE2D(_Pavement,sampler_Pavement,i.uv).rgb,_UsePavement);
                    float3 face=kind>6.5 && kind<8.5?stone:pavement;
                    if(kind>8.5) face=pavement*lerp(.94,.52,i.state.w);
                    if (kind<5.5)
                    {
                        float torn=smoothstep(.08,.66,i.state.w);
                        float plate=Noise(p*11.3);
                        face=lerp(pavement,stone*(.55+.35*plate),torn*.9)*(1-.56*i.state.w);
                    }
                    float alpha=smoothstep(0,.038,age)*(1-smoothstep(kind>7.5 && kind<8.5?.49:.82,kind>7.5 && kind<8.5?.74:1.10,age));
                    if(kind<5.5 || kind>8.5) alpha*=smoothstep(0,.17,i.state.w);
                    clip(alpha-.012);
                    float3 bounce=float3(.17,.073,.018)*Aftershock(age);
                    float exposed=kind>8.5?.07:kind>6.5?(.28+.66*grit):kind<5.5?i.state.w*.55:.05;
                    return half4(face*light+bounce*exposed,alpha);
                }
                if(kind>3.5)
                {
                    float2 q=i.uv;
                    float broad=Noise(q*2.4+seed+age*.31);
                    float fine=Noise(q*7.3-seed+age*.63);
                    float veil=saturate(1-dot(q,q)+(broad-.52)*.98);
                    float alpha=smoothstep(0,.09,age)*(1-smoothstep(.29,.87,age))*veil*veil*(.16+.29*fine);
                    clip(alpha-.005);
                    return half4(lerp(float3(.18,.167,.15),float3(.44,.418,.374),broad*.7+fine*.3),alpha);
                }
                if(kind>2.5)
                {
                    float amount=smoothstep(.015,.11,age)*(1-smoothstep(.32,.61,age));
                    clip(amount-.02);
                    float grit=Noise(p*54+seed)*.48+Noise(p*17)*.52;
                    float3 ground=lerp(float3(.17,.16,.15),SAMPLE_TEXTURE2D(_Pavement,sampler_Pavement,i.uv).rgb,_UsePavement);
                    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                    float3 light=max(.12,SampleSH(i.normal))+sun.color*sun.shadowAttenuation*saturate(dot(i.normal,sun.direction));
                    return half4(ground*light*(.28+.41*grit),amount*.90);
                }
                if(kind>1.5)
                {
                    // 中间的闭塞暗部很窄；两边露出的断茬随光照、原砖色和颗粒深浅变化。
                    clip(i.state.w-_CraterRadius*.94);
                    float grain=Noise(p*72+seed);
                    float edge=i.uv.x+(Noise(p*32+seed)-.5)*.39;
                    float width=abs(edge);
                    float fade=smoothstep(0,.035,age)*(1-smoothstep(.72,1.18,age));
                    float brokenBank=smoothstep(.50,.72,Noise(p*18+seed));
                    float rimReach=edge>0?.87+.50*brokenBank:.86;
                    float alpha=fade*(1-smoothstep(rimReach-.25,rimReach+.18,width));
                    clip(alpha-.015);
                    float3 stone=lerp(float3(.18,.17,.15),SAMPLE_TEXTURE2D(_Pavement,sampler_Pavement,i.pavement).rgb,_UsePavement);
                    float3 n=normalize(i.normal);
                    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                    float3 light=max(.12,SampleSH(n))+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction));
                    float exposed=smoothstep(.39,.98,width);
                    float chip=smoothstep(.40,.78,grain)*smoothstep(.32,.68,edge)*(1-smoothstep(.78,1.2,edge));
                    float3 bed=float3(.0016,.00145,.0013)*(.65+grain);
                    float3 wall=stone*light*(.28+.22*grain+chip*.25);
                    float3 seam=lerp(bed,wall,exposed);
                    if (_CraterRadius>0)
                    {
                        float spark=Aftershock(age)*smoothstep(.30,.76,grain)*(1-smoothstep(.18,.86,width));
                        seam+=float3(.36,.135,.026)*spark*(1-i.uv.y);
                    }
                    return half4(seam,alpha);
                }
                float2 faceCoord=p+float2(.87,-.49)*i.world.y;
                float breakup=Noise(faceCoord*14+seed)*.55+Noise(faceCoord*45)*.30+Noise(faceCoord*105)*.15;
                float3 rock=lerp(float3(.092,.091,.089),float3(.31,.289,.256),breakup);
                float3 top=lerp(rock,SAMPLE_TEXTURE2D(_Pavement,sampler_Pavement,i.uv).rgb,_UsePavement);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 n=normalize(i.normal);
                float3 illumination=max(SampleSH(n),.21)+sun.color*(.13+.71*saturate(dot(n,sun.direction))*sun.shadowAttenuation);
                float opacity=smoothstep(0,.035,age)*(1-smoothstep(.47,.65,age));
                clip(opacity-.015);
                return half4((kind<.5?top:rock)*illumination,opacity);
            }
            ENDHLSL
        }
    }
}