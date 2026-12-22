Shader "Battle Cities/Test/Christmas Village"
{
    Properties
    {
        _Art("Holiday enamel",2D)="white"{}
        _Contact("Cover",2D)="black"{}
        _Frost("Snow detail",2D)="gray"{}
        _West("West skating pond",Vector)=(.75,5.75,3.25,1.5)
        _East("East skating pond",Vector)=(9,5.75,3.25,1.5)
        _Clock("Time",Float)=0
        [HideInInspector] _Flight("Sleigh shadow",Vector)=(0,0,0,0)
        [HideInInspector] _Halo("Halo",Float)=0
        [HideInInspector] _ZWrite("Depth write",Float)=1
        [HideInInspector] _DstBlend("Destination",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite [_ZWrite]
            Blend One [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Art); SAMPLER(sampler_Art);
            TEXTURE2D(_Contact); SAMPLER(sampler_Contact);
            TEXTURE2D(_Frost); SAMPLER(sampler_Frost);
            CBUFFER_START(UnityPerMaterial)
                float4 _West,_East,_Flight;
                float _Clock,_Halo,_ZWrite,_DstBlend;
            CBUFFER_END
            struct V { float4 p:POSITION; float3 uv:TEXCOORD0; half4 color:COLOR; };
            struct F { float4 p:SV_POSITION; float3 world:TEXCOORD0; float3 uv:TEXCOORD1; half3 color:TEXCOORD2; };
            F Vert(V v)
            {
                F o;
                o.color=v.color.rgb;
                if(v.uv.z>7.5)
                {
                    // Weight the hooves and trailing sparks, leaving the harness fixed.
                    v.p.x+=v.uv.x*sin(11*_Clock+v.uv.y);
                }
                o.world=TransformObjectToWorld(v.p.xyz);
                if(_Halo>.5 || abs(v.uv.z-4)<.1)
                {
                    float phase=4.8*_Clock-3.7*o.world.x+3*o.world.z;
                    half wave=.5+.5*sin(phase);
                    o.color.r=wave*wave;
                }
                o.p=TransformWorldToHClip(o.world);
                o.uv=v.uv;
                return o;
            }
            half3 Art(float2 pixel)
            {
                return SAMPLE_TEXTURE2D(_Art,sampler_Art,float2(pixel.x,1254-pixel.y)/1254).rgb;
            }
            float2 Dice(float2 p)
            {
                float3 u=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                u+=dot(u,u.yzx+33.33);
                return frac((u.xx+u.yz)*u.zy);
            }
            // Sub-pixel drifting flakes trapped inside the globe.
            half Flakes(float2 p,float scale,float phase)
            {
                p=p*scale+float2(.14*sin(_Clock*1.27+phase),-_Clock*(.59+.18*phase));
                float2 v=Dice(floor(p));
                float2 d=frac(p)-(.13+.74*v);
                return (1-smoothstep(.011,.046+v.y*.077,length(d)))*(.3+.66*v.x);
            }
            half Star(float2 p)
            {
                float2 d=abs(p);
                return saturate(1-length(d))*saturate(1-8*min(d.x,d.y));
            }
            half3 Field(float2 p,float3 world)
            {
                half3 a=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,p*.207).rgb;
                half3 b=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,float2(p.x*.67+p.y*.23,p.x*.22-p.y*.69)).rgb;
                half relief=.49*(a.b-.5)+.32*(b.b-.5)+.10*(a.r-.5);
                half3 snow=half3(.72,.81,1.35)+relief*half3(.91,.94,.79);
                float2 edge=min(p,13-p);
                float nearest=min(edge.x,edge.y);
                float outside=max(0,-nearest);
                float2 g=abs(p-6.5);
                half dusk=smoothstep(4.4,10,g.x+g.y);
                snow*=lerp(half3(1.06,1.07,1.1),half3(.64,.69,.92),dusk);
                // Warm pools under windows, garlands and the lanterns on the music box.
                float2 lampDistance=edge-float2(-.35,.55);
                half warmth=exp2(-dot(lampDistance,lampDistance)*1.4);
                warmth+=.31*exp2(-3*abs(nearest))*(.83+.17*cos((p.x+p.y)*9.666));
                snow+=half3(1.65,.603,.086)*warmth;
                snow*=1-.26*exp2(-12*abs(nearest+.048));
                // The village lamps cast a warm pool above the icy blue contact.
                snow*=1-half3(.48,.35,.15)*smoothstep(.16,1.2,outside);
                snow*=lerp(half3(1,1,1),half3(.086,.127,.28),smoothstep(.35,4.1,outside));
                half sparkle=smoothstep(.76,.94,b.b)*saturate(sin(_Clock*1.56+a.r*34+p.x*2));
                snow+=sparkle*.31;
                float4 box=p.x<6.5?_West:_East;
                float2 uv=(p-box.xy)/max(box.zw,.01);
                float2 d=abs((uv-.5)*box.zw)-box.zw*.5+.27;
                float shore=.27-length(max(0,d))-min(0,max(d.x,d.y));
                float froth=shore+.094*(b.r-.5)+.095*(a.b-.5);
                if(froth>-.135)
                {
                    // Bind the etched snowflakes to the same rectangles as the skid test.
                    float2 pix=float2(p.x<6.5?78:864,553)+clamp(uv,-.035,1.035)*float2(310,126);
                    half3 ice=Art(pix)*half3(.86,1.12,1.34);
                    half shine=smoothstep(.93,1,sin(dot(p,float2(2.7,1.34))-_Clock*1.2+.3*a.r));
                    ice+=half3(.25,.45,.6)*(shine*(.19+.79*b.g)+.26*a.g);
                    float2 s=uv*float2(6,3);
                    float2 seed=Dice(floor(s));
                    half flash=Star((frac(s)-.12-.76*seed)*3.1)*pow(saturate(sin(_Clock*2.68+seed.x*55)),14);
                    ice+=half3(1,1.1,1.21)*flash;
                    ice=lerp(ice,half3(.74,1.36,1.78)+relief,.71*(1-smoothstep(-.012,.08,abs(froth+.025))));
                    snow=lerp(snow,ice,smoothstep(-.12,.03,froth));
                }
                half occlusion=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,p/13).r*(1-smoothstep(0,.16,outside));
                float2 offset=abs(p-float2(6.48,6.64))-1.29;
                float shadow=.21-length(max(0,offset))-min(0,max(offset.x,offset.y));
                float ao=max(occlusion*.84,.89*smoothstep(-.51,.02,shadow));
                snow*=1-half3(.78,.68,.4)*ao;
                Light sun=GetMainLight(TransformWorldToShadowCoord(world));
                snow*=lerp(half3(.38,.49,.78),half3(1,1,1),sun.shadowAttenuation);
                if(_Flight.w>.5)
                {
                    float2 delta=p-_Flight.xy-float2(-.23,.11);
                    delta.x*=_Flight.z;
                    half sleigh=exp2(-dot(delta*float2(1.37,4.8),delta));
                    delta.x-=1.9;
                    half team=exp2(-dot(delta*float2(.97,7.5),delta));
                    snow*=1-half3(.32,.26,.12)*(sleigh+.63*team);
                }
                return snow;
            }
            half4 Frag(F i):SV_Target
            {
                float2 q=i.uv.xy;
                int kind=(int)round(i.uv.z);
                if(_Halo>.5)
                {
                    half a=saturate(1-2*length(q-.5));
                    return half4(half3(1,.38,.061)*a*a*(.08+1.28*i.color.r),0);
                }
                if(kind==8)return half4(i.color*1.14,1);
                if(kind==0)return half4(Field(i.world.xz*float2(1,-1),i.world),1);
                if(kind==4)
                {
                    half r=length(q-.5);
                    clip(.167-r);
                    half pulse=.26+1.02*i.color.r;
                    return half4(lerp(half3(2.4,.46,.017),half3(4,2.4,.69),1-smoothstep(.048,.18,r))*pulse,1);
                }
                if(kind==5)
                {
                    float2 f=abs(q-.5);
                    float trim=min(.493-max(f.x,f.y),min(f.x,f.y)-.034);
                    half fire=.83+.13*sin(3*_Clock+i.world.x)+.082*cos(_Clock*5.5+i.world.z);
                    return half4(lerp(half3(.29,.067,.009),half3(2.38,1.03,.073)*fire,smoothstep(0,.1,trim)),1);
                }
                if(kind==6)
                {
                    half3 bow=Art(float2(153,52)+q*float2(48,42));
                    clip(bow.r-max(bow.g,bow.b)*1.2-.016);
                    return half4(bow*1.56,1);
                }
                if(kind==7)
                {
                    half relief=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,i.world.xz*.7).b;
                    half light=.5+.28*sign(ddx(i.world.y));
                    half3 snow=lerp(half3(.33,.45,.77),half3(1.43,1.51,1.96),light);
                    snow+=.4*(relief-.5);
                    snow*=.83+.17*smoothstep(.0,.22,min(q.x,1-q.x));
                    float2 glow=q-float2(.54,.61);
                    return half4(snow+half3(1.1,.53,.08)*exp2(-30*dot(glow,glow)),1);
                }
                half3 c=Art(q);
                // Keep the glass image on the dome. Extend the lacquer underneath
                // it instead of projecting the upper rim a second time on the lid.
                if(kind==1 && q.y<544 && abs(q.x-627)<135 && i.world.y<1.42)
                {
                    float edge=min(q.y-461,135-abs(q.x-627));
                    float radius=length((i.world.xz-float2(6.5,-6.5))*float2(1,.94));
                    half3 lacquer=half3(.67,.013,.009)*smoothstep(1.12,1.88,radius);
                    half bead=1-smoothstep(.018,.043,abs(radius-1.46));
                    c=lerp(half3(1.46,.55,.06),lacquer,smoothstep(0,6,edge));
                    c+=half3(.96,.36,.044)*bead;
                }
                // The two moving brass bells now hang from the bow on the apron.
                if(kind==1 && q.y>717 && q.y<764 && abs(q.x-627)<40)
                {
                    half m=smoothstep(717,723,q.y)*(1-smoothstep(756,764,q.y))*(1-smoothstep(34,40,abs(q.x-627)));
                    c=lerp(c,half3(.28,.003,.004)*(.55+.45*saturate((q.y-720)*.025)),m);
                }
                if(kind==2)
                {
                    float2 u=(q-float2(627,543))/139;
                    float rr=dot(u,u);
                    half rim=smoothstep(.78,1,rr);
                    half flake=Flakes(u,7.7,0)+Flakes(u,13.3,2.39);
                    half pulse=saturate(.46+.54*sin(_Clock*4.4+q.y*.097+q.x*.068));
                    half lights=smoothstep(.48,.99,c.r)*smoothstep(.23,.73,c.g);
                    c*=1-.44*lights*(1-pulse);
                    c+=half3(1.6,.84,.21)*lights*pulse*1.28;
                    c+=half3(1.24,1.48,1.79)*flake*(1-rim)*.72;
                    c+=half3(.24,.49,.89)*rim*.31;
                    float2 star=(q-float2(627,444))/48;
                    c+=half3(1.12,.86,.29)*Star(star)*(.6+.4*cos(_Clock*3.4));
                    half gleam=pow(saturate(dot(u,float2(-.71,-.71))+.15*sin(1.18*_Clock)),21);
                    c+=half3(.83,.96,1.04)*gleam;
                }
                else
                {
                    half glint=smoothstep(.94,1,sin(dot(q,float2(.041,.015))-_Clock*2.2));
                    c+=half3(.48,.36,.12)*glint*smoothstep(.26,.8,c.g)*c.r;
                }
                return half4(c*1.34,1);
            }
            ENDHLSL
        }
    }
}
