Shader "EnemyEffects/Boss Blade Trail"
{
    Properties
    {
        [NoScaleOffset] _FlowMap ("火焰密度、薄层与流向", 2D) = "gray" {}
        [NoScaleOffset] _BurnField ("火团密度与翻卷", 3D) = "gray" {}
        [HDR] _Hot ("新火颜色", Color) = (2.6, .83, .12, 1)
        [HDR] _Cool ("余火颜色", Color) = (.85, .075, .012, 1)
        _Opacity ("火弧浓度", Range(0, 1)) = .82
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma multi_compile_local __ BLADE_GROUND_FIRE
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _FlowMap;
            sampler3D _BurnField;
            half4 _Hot, _Cool;
            half _Opacity, _Dive;
            float _DiveArcCenter;
            float4 _FloorPlane;
            float3 _DiveStartInner, _DiveStartOuter;
            float _ImpactAge;
            float _ImpactScale, _LiftFire;
            float3 _ImpactDirection;
            float3 _ContactSpan;
            struct Attributes
            {
                float4 vertex : POSITION;
                float4 texcoord : TEXCOORD0;
                float4 corner : TEXCOORD1;
                float3 halfWidth : TEXCOORD2;
                float3 halfHeight : TEXCOORD3;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float4 corner : TEXCOORD2;
                float3 rayStart : TEXCOORD3;
                float3 rayVector : TEXCOORD4;
                float4 floorInFlame : TEXCOORD5;
            };
            // 四角只包住投影。每个像素会沿视线进入同一个世界空间椭球，环绕时火纹仍留在原处。
            void encloseFlame(inout Varyings o, float3 center, float3 width, float3 lift, float thickness,
                float2 corner, float4 floorPlane)
            {
                float3 deep = normalize(cross(width,lift)) * max(.04, thickness);
                float3 back = unity_OrthoParams.w>.5 ? UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos-center);
                float3 right = normalize(cross(UNITY_MATRIX_V[1].xyz,back));
                float3 up = cross(back,right);
                float3 sx = float3(dot(width,right),dot(lift,right),dot(deep,right));
                float3 sy = float3(dot(width,up),dot(lift,up),dot(deep,up));
                float3 sz = float3(dot(width,back),dot(lift,back),dot(deep,back));
                float front = min(length(sz), max(0,dot(_WorldSpaceCameraPos-center,back)-_ProjectionParams.y*1.02));
                float3 proxy = center + right*corner.x*length(sx)*1.035 + up*corner.y*length(sy)*1.035 + back*front;
                float3 ax = width/max(dot(width,width),.00001);
                float3 ay = lift/max(dot(lift,lift),.00001);
                float3 az = deep/max(dot(deep,deep),.00001);
                float3 ray = unity_OrthoParams.w>.5 ? -back : proxy-_WorldSpaceCameraPos;
                o.rayStart = float3(dot(proxy-center,ax),dot(proxy-center,ay),dot(proxy-center,az));
                o.rayVector = float3(dot(ray,ax),dot(ray,ay),dot(ray,az));
                o.floorInFlame = float4(dot(floorPlane.xyz,width),dot(floorPlane.xyz,lift),
                    dot(floorPlane.xyz,deep),dot(float4(center,1),floorPlane));
                o.world = proxy;
            }
            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                o.uv = input.texcoord;
                o.corner = input.corner;

                o.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                #if defined(BLADE_GROUND_FIRE)
                float3 anchor = unity_ObjectToWorld._m03_m13_m23;
                float3 up = normalize(unity_ObjectToWorld._m01_m11_m21);
                // 在接触面的固定坐标中展开，镜头绕到侧后方时仍能看见前后火束。
                float segment = length(_ContactSpan);
                float3 heading = segment > .08 ? _ContactSpan / max(.001,segment) : _ImpactDirection;
                if (dot(heading,heading)<.01) heading = unity_ObjectToWorld._m02_m12_m22;
                heading = normalize(heading - up * dot(heading,up));
                float3 crossway = cross(up,heading);
                float id = o.corner.x, apron = o.corner.y;
                float phase = frac(.29 + id * .618034);
                float ang = id * 2.4 + .31 + .26*sin(id*3.1);
                float3 radial = heading * cos(ang) + crossway * sin(ang);
                float3 widthAxis = normalize(cross(up,radial));
                float h = o.uv.y, x = input.vertex.x;
                // 火先从脚下和贴地层推出，后排的高火各自在稍晚的时刻翻起。
                float delay = id > 8.5 ? 0 : (apron > .5 ? .05*phase : .055+.17*phase);
                float age = saturate((_ImpactAge-delay)/(1-delay));
                o.uv.x = age;
                float rise = smoothstep(.12,.49,age);
                float travel = smoothstep(.025,.54,age);
                float scale = _ImpactScale;
                float3 foot = _ContactSpan * (phase-.5) * .96 + radial * (.045 + (.65+.66*phase)*travel)*scale;
                float3 roll = radial*(.17+.75*rise) + heading*(_LiftFire*(.34+.49*phase)*rise);
                float spread = (.49 + .97*rise) * (.75+.37*phase);
                float height = (.24 + (1.08 + 1.58*phase + _LiftFire*.55*phase)*rise) * (1-.13*_ImpactAge);
                if (apron > .5)
                {
                    foot -= radial * (.14+.32*rise)*scale;
                    roll = radial*(.72+1.57*travel) + heading*(_LiftFire*.38*rise);
                    spread *= 1.13; height *= .22;
                }
                if (id > 8.5)
                {
                    foot *= .13; roll = radial*(.14+.25*rise);
                    height = .20+.36*rise; spread = .31+.66*travel;
                }
                float3 halfH = scale*(up*height*.60 + roll*(.39+.17*phase));
                float3 halfW = normalize(widthAxis - normalize(halfH)*dot(widthAxis,normalize(halfH))) * scale*spread*.69;
                float3 center = anchor + foot + up*height*scale*(apron>.5?.26:.40) + roll*.19*scale;
                float depth = scale*(apron>.5 ? .52+.50*travel : .32+.48*rise)*(.79+.35*phase);
                encloseFlame(o,center,halfW,halfH,depth,float2(x,h*2-1),float4(up,-dot(up,anchor)));
                #else
                if (o.uv.w >= 0)
                {
                    float3 w=input.halfWidth, h=input.halfHeight;
                    float3 center=o.world-w*o.corner.x-h*(o.uv.y*2-1);
                    float depth=max(.095, min(length(w)*.76,length(h)*.95+.09));
                    encloseFlame(o,center,w,h,depth,float2(o.corner.x,o.uv.y*2-1),_FloorPlane);
                }
                #endif
                if (o.uv.w < -1.5) o.rayStart=input.halfWidth;
                o.position=UnityWorldToClipPos(o.world);
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            // 暗红外焰、橙色火腹和少量浅金火芯分别占据不同温度区间。
            half4 flameColor(float heat, float opacity)
            {
                half3 rim = _Cool.rgb * half3(.48,.76,1);
                half3 middle = lerp(_Cool.rgb, _Hot.rgb, half3(.43,.32,.21));
                half3 color = lerp(rim, middle, smoothstep(.03,.55,heat));
                color = lerp(color, _Hot.rgb, smoothstep(.43,.85,heat));
                color += half3(.05,.12,.28)*smoothstep(.79,1,heat);
                return half4(color*opacity,opacity);
            }
            // 对视线穿过火腹的有限长度取样。每个样点按真实离地距离裁去地下部分，低处保留有纹理的火根。
            half4 burnVolume(Varyings i, float age, float seed, float strength, float prominence, out float depth)
            {
                float invLength=rsqrt(max(dot(i.rayVector,i.rayVector),1e-8));
                float3 ray=i.rayVector*invLength;
                float nearT=-dot(i.rayStart,ray);
                float3 closest=i.rayStart+ray*nearT;
                float chord=1-dot(closest,closest);
                clip(chord-.00001);
                float radius=sqrt(chord), first=max(0,nearT-radius), last=nearT+radius;
                // 先求视线与地面的交点，再在地上那一段取样。低机位转一圈时采样层不会依次穿过地面。
                float floorSlope=dot(i.floorInFlame.xyz,ray);
                float floorStart=dot(i.floorInFlame,float4(i.rayStart,1));
                if(abs(floorSlope)>.00001)
                {
                    float crossing=-floorStart/floorSlope;
                    if(floorSlope>0) first=max(first,crossing);
                    else last=min(last,crossing);
                }
                clip(last-first-.0001);
                float stepLen=(last-first)/6;
                float3 worldStep=(unity_OrthoParams.w>.5 ? -UNITY_MATRIX_V[2].xyz : i.world-_WorldSpaceCameraPos)*invLength;
                half4 total=0;
                float visible=nearT+radius;
                // 每团火只在自己的峰值附近出现亮芯。初燃和消退时仍能看见暗红火体。
                float roll = frac(seed*.73+.29);
                float peak = .35+.19*roll;
                float pulse = smoothstep(.08,peak,age)*(1-smoothstep(peak,peak+.27,age));
                float fade = smoothstep(.52,.96,age);
                [unroll] for(int k=0;k<6;k++)
                {
                    float t=first+(k+.5)*stepLen;
                    float3 q=i.rayStart+ray*t;
                    float h=q.y*.5+.5;
                    float groundHeight=dot(i.floorInFlame,float4(q,1));
                    // 体积纹理的两个通道分别控制燃料和翻卷。火腹在三个方向都有变化，侧看不会把二维花纹拉成一条斜线。
                    float3 fieldUV=q*float3(.64,.45,.61)+float3(seed*.83,-age*.40+seed*.23,seed*.61);
                    fieldUV.xz+=h*h*float2(.18*sin(seed*7-age*3+h*4),.13*cos(seed*9-age*3+h*3));
                    half2 field=tex3Dlod(_BurnField,float4(fieldUV,.70)).rg;
                    float2 edgeUV=float2(q.x*.36+q.z*.22+seed, h*.78-age*.72+seed*.42);
                    // 用体积内部的流向扭动细纹。只在火腹的褶皱和边缘露出短火丝。
                    edgeUV+=float2(field.g-.5,field.r-.5)*.22;
                    half edgeGrain=tex2Dlod(_FlowMap,float4(edgeUV,0,2.15)).g;
                    float curl=h*h*(.22+.66*pulse);
                    float2 bend=curl*float2(sin(h*4.6-age*4+seed*8),cos(h*3.9-age*3.4+seed*9));
                    float2 core=q.xz-bend+(field.gr-.5)*float2(.24,.18);
                    // 向上流的亮芯稍晚到达火冠，低处已转红时，尖端仍有一小段亮色。
                    float front = h - (.29 + .85*age);
                    float rollHeat = 1-smoothstep(.10,.49,abs(front));
                    float taper=lerp(1.04,.53,smoothstep(.28,.94,h));
                    float shell=1-dot(q,q);
                    float fuel=.67*field.r+.14*field.g+.19*edgeGrain;
                    float fold=sin(3.8*core.x+2.4*core.y+h*h*4.3-4.1*age+seed*14+(field.g-.5)*5.6);
                    float pocket=smoothstep(-.50,.67,fold);
                    float shape=.72-.66*dot(core,core)/(taper*taper)-.36*h*h+.83*(fuel-.47)+.16*pocket;
                    float density=smoothstep(.46+.17*fade,.82,shape)*smoothstep(.015,.33,shell);
                    density*=smoothstep(0,.065,groundHeight)*strength*(1-fade)*lerp(.32,1,pocket);

                    float veins=smoothstep(.25,.73,.61*field.g+.39*edgeGrain);
                    float heart=smoothstep(.66,.93,shape+.27*(fuel-.44))*(.43+.57*pocket)*(.49+.51*veins);
                    half alpha=saturate(density*stepLen*(1.54+1.32*pulse)*lerp(.70,1.12,prominence)*lerp(.60,1.18,veins));
                    float hot=saturate(.15+.22*fuel+.17*pocket+heart*pulse*(.51+.83*prominence)*(.54+.46*rollHeat)-.24*h-.61*fade);
                    half3 color=lerp(_Cool.rgb*half3(.55,.36,.29),_Hot.rgb*half3(.78,.43,.19),smoothstep(.10,.67,hot));
                    color=lerp(color,_Hot.rgb*half3(1,1.04,.68),smoothstep(.55,.97,hot));
                    half4 sample=half4(color*alpha,alpha);
                    total+=(1-total.a)*sample;
                    if(alpha>.014) visible=min(visible,t);
                }
                clip(total.a-.003);
                float4 projected=UnityWorldToClipPos(i.world+worldStep*visible);
                depth=projected.z/projected.w;
                #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3) || defined(SHADER_API_GLES)
                depth=depth*.5+.5;
                #endif
                return total;
            }

            half4 frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                depth=input.position.z;
                #if defined(BLADE_GROUND_FIRE)
                float seed=frac(.29+input.corner.x*.618034);
                float age=input.uv.x;
                float prominence = lerp(.24+.76*seed,.38,input.corner.y);
                return burnVolume(input,age,seed,smoothstep(.025,.22,age)*lerp(.92,.69,input.corner.y),prominence,depth);
                #else
                float age=input.uv.x, r=input.uv.y;
                float height=dot(float4(input.world,1),_FloorPlane);
                float ground=smoothstep(lerp(-.018,.015,_Dive),lerp(.09,.34,_Dive),height);
                float ends=smoothstep(0,1,input.uv.z);
                if(input.uv.w>=0)
                {
                    float layer=input.corner.w;
                    float strength=smoothstep(.014,.12,age-.032*layer)*ends*_Opacity*lerp(.78,.45,layer);
                    // 路程相近的火团共享一段热区。内侧弱火与外侧旺火同时保留各自的厚度。
                    float route=input.uv.w;
                    float prominence=smoothstep(-.62,.75,sin(route*2.13+.86*sin(route*.83)))*lerp(1,.44,layer);
                    return burnVolume(input,age,input.corner.y+route*.11,strength,prominence,depth);
                }
                // 用刀路年龄排出沿挥动方向的纹路，旧纹路逐渐断开，外缘收成不规则的尖端。
                // 亮弧在余焰长高前就已退去。使用自己的短寿命，让弧尾能及时从亮黄退成碎橙。
                float arcAge = saturate(age/lerp(.165,.12,_Dive));
                float2 flow = float2(arcAge*3.8 + r*1.4, r*5.4 - arcAge*3.5);
                float n = noise(flow + noise(input.world.xz*3.2)*1.7);
                float grain = tex2D(_FlowMap,float2(arcAge*1.5+.22*n,r*1.3-arcAge*.74)).r;
                // 把亮芯留在刀路中部。纹理改变亮芯的位置和宽度，两侧的软光在到达网格边界前已经散尽。
                float center = lerp(.65, _DiveArcCenter, _Dive) + ((n-.5)*.20 + (grain-.5)*.19)*lerp(1,.48,_Dive);
                float width = lerp(lerp(.26,.20,_Dive),.10,arcAge)*(.68+.48*grain);
                float across = abs(r-center);
                float edge = 1-smoothstep(.01,width,across);
                float halo = 1-smoothstep(0,width*1.73,across);
                float span = edge*.59 + .41*halo;
                float fade = (1-smoothstep(.13,1,arcAge + (.5-grain)*.42 + (.54-n)*.30))*(1-smoothstep(.75,1,arcAge));
                float breaks = lerp(1,smoothstep(.17,.71,grain+.16*n),smoothstep(.03,.55,arcAge));
                // 急转时面片会侧向镜头折叠，多层叠起来像直线。让这些几乎侧立的截面先退亮。
                float3 face = cross(ddx(input.world),ddy(input.world));
                float facing = abs(dot(face,normalize(_WorldSpaceCameraPos-input.world)))*rsqrt(max(dot(face,face),1e-16));
                float coverage = smoothstep(.032,lerp(.29,.44,_Dive),facing)*(1-smoothstep(.055,.25,fwidth(arcAge)));
                if (_Dive > .5)
                {
                    // 起手的几次刀位在玩家视野里可能重合。让靠近起始刃线的一小段按距离淡去。
                    float3 startPlane = cross(_DiveStartOuter-_DiveStartInner, _WorldSpaceCameraPos-_DiveStartInner);
                    float lengthSquared = dot(startPlane,startPlane);
                    if (lengthSquared > 1e-6)
                        coverage *= smoothstep(.01,.34,abs(dot(input.world-_DiveStartInner,startPlane))*rsqrt(lengthSquared));
                }
                float leading = smoothstep(0, .045+.055*grain, arcAge);
                float density = span*leading*fade*breaks*ground*ends*coverage*_Opacity*(.34+.50*grain+.22*edge);
                float wisps = tex2D(_FlowMap,float2(arcAge*3.2+.31*n,r*3.4-.9*arcAge)).r;
                density *= lerp(.55+.45*wisps,1,edge*(1-arcAge));
                float hot = saturate(.09+.46*edge+.29*wisps+.16*n-.53*arcAge);
                // 两侧的软红火比中段更淡，弧宽随机起伏，留不出整齐的亮轮廓。
                density *= smoothstep(.02,.16+.07*grain,r)*(1-smoothstep(.78+.08*n,.985,r));
                density *= lerp(.40+.60*smoothstep(.15,.75,wisps+.12*n),1,edge*.84);
                if(input.uv.w < -1.5)
                {
                    float3 eye=unity_OrthoParams.w>.5 ? UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos-input.world);
                    density *= .64*(1-smoothstep(.08,.54,abs(dot(input.rayStart,eye))));
                }
                return flameColor(hot, saturate(density*lerp(1.48,1.27,_Dive)));
                #endif
            }
            ENDCG
        }
    }
}
