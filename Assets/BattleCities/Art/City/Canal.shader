Shader "Battle Cities/Test/City"
{
    Properties
    {
        _Piazza("City atlas",2D)="white"{}
        _Occlusion("Contact shadows",2D)="black"{}
        _Canal("Bank positions and water level",Vector)=(0,0,-1,0)
        _Clock("Time",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Piazza); SAMPLER(sampler_Piazza);
            TEXTURE2D(_Occlusion); SAMPLER(sampler_Occlusion);
            CBUFFER_START(UnityPerMaterial)
                float _Clock;
                float4 _Canal,_ShadowMapUV;
            CBUFFER_END
            struct Input { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; half2 data:TEXCOORD3; };
            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.positionOS.xyz);
                o.data=half2(round(v.color.r*255),v.color.g*1.9921875);
                if(o.data.x==5)
                    o.world.x+=sin(_Clock*1.74+o.world.z*3.72+o.world.x*2.97)*o.world.y*.026;
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            half3 Atlas(float2 p)
            {
                return SAMPLE_TEXTURE2D(_Piazza,sampler_Piazza,p).rgb;
            }
            half3 Water(float2 p,float2 sides)
            {
                // Opposing ripples refract the light over the stone bed. Mirror
                // within the open-water swatch to keep the quays out of the UVs.
                float t=_Clock;
                float2 wave=sin(float2(6.83*p.y+2.6*p.x+t*1.5,9.5*p.x+4*p.y-t*2.3));
                float2 a=abs(frac(p*float2(.217,.178)+t*float2(.022,.004)+wave*.009)*2-1);
                float2 b=abs(frac(p*float2(.182,.26)-t*float2(.013,.012)+wave.yx*.014)*2-1);
                half3 caustic=Atlas(float2(316,1254-557)/1254.0+a*float2(189,-143)/1254.0);
                half3 light=Atlas(float2(746,1254-556)/1254.0+b*float2(187,-145)/1254.0);
                half glint=smoothstep(.68,1.11,caustic.g+.24*light.g);
                half3 body=(.78*caustic+.22*light)*half3(.09,1.41,1.54);
                body*=half3(.52,.52,.54)+.72*body.g;
                half ripple=sin(p.x*12+p.y*18+t*2.0+wave.x)*.5+.5;
                body+=glint*half3(1.72,2.21,2.32)*(.34+.62*ripple);
                half sunspot=smoothstep(.953,1.00,ripple)*smoothstep(.65,.92,light.g)*smoothstep(.65,.97,caustic.g);
                body+=half3(1.36,1.54,1.72)*sunspot;
                float2 ends=float2(p.y-_Canal.x,_Canal.y-p.y);
                float nearest=min(min(sides.x,sides.y),min(ends.x,ends.y)-.067);
                float distorted=nearest+.021*wave.x+.012*wave.y;
                half depth=smoothstep(.018,.35,distorted);
                body*=lerp(half3(.045,.19,.31),half3(1,1,1),depth);
                body*=.57+.43*smoothstep(.04,.69,ends.x);
                half foam=1-smoothstep(.004,.024,abs(distorted-.014));
                body+=half3(.18,.69,.83)*foam*saturate(.38+.5*wave.y+light.r);
                return body;
            }
            half3 Tiles(float2 coord)
            {
                float2 q=coord*1254.0-float2(.5,1253.5);
                q.y=-q.y;
                q.x+=.16*sin(3.14159*frac(q.y));
                float2 f=frac(q);
                half arc=sin(3.141593*f.y);
                half tint=frac(dot(floor(q),float2(.521,.37)));
                half wear=Atlas(float2(439,1254-352)/1254.0+f*float2(38,-39)/1254.0).r;
                half clay=(.21+.83*arc)*(.78+.39*tint)*(.64+.65*wear);
                clay*=.28+.72*smoothstep(.008,.164,f.x);
                half lip=smoothstep(.84,.98,f.x);
                half shine=smoothstep(.42,.5,f.y)*(1-smoothstep(.5,.7,f.y))*arc;
                return half3(1.43,.213,.039)*clay+half3(.7,.34,.088)*(.43*shine+lip*.72)*arc;
            }
            half4 Frag(Output i):SV_Target
            {
                half tag=round(i.data.x);
                float2 p=float2(i.world.x,-i.world.z);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 shade=lerp(half3(.35,.39,.54),half3(1,1,1),sun.shadowAttenuation);
                half3 n=normalize(i.normal);
                half diff=saturate(dot(n,sun.direction));
                half spec=pow(saturate(dot(n,normalize(sun.direction+half3(0,.94,-.342)))),26);
                half3 color=Atlas(i.uv);
                half lit=.58+.84*diff;
                if(tag==4)return half4(Water(p,i.uv)*shade,1);
                if(tag==7)
                {
                    color=Tiles(i.uv);
                    if(i.world.y<0)color=half3(.32,.166,.091);
                }
                if(tag==5)
                {
                    // Open the gaps between the outer leaves.
                    clip(color.g*1.16-color.r-.012);
                    color*=half3(1.09,1.37,.81);
                    lit=.7+.62*diff;
                }
                if(tag==6)lit=1.31;
                if(tag==2)color=color*.83+.022*spec;
                if(tag==3)color*=half3(1.18,.91,.72);
                if(tag==9)color*=half3(1.2,1.17,.94);
                if(tag==0)
                {
                    color*=half3(1.19,1.02,.93);
                    if(i.world.y<.07)
                    {
                        half contact=SAMPLE_TEXTURE2D(_Occlusion,sampler_Occlusion,p*_ShadowMapUV.x+_ShadowMapUV.y).r;
                        float2 street=abs(p-6.5)-6.5;
                        float curb=max(street.x,street.y);
                        half gutter=1-smoothstep(.015,.123,abs(curb));
                        contact=max(contact,.46*gutter);
                        color*=lerp(half3(1,1,1),half3(.69,.75,.83),smoothstep(.16,.63,curb));
                        color*=1-half3(.67,.74,.72)*contact;
                    }
                }
                if(tag==10)lit=.79;
                if(tag==11)
                {
                    half wet=saturate(i.world.y/_Canal.z);
                    half edge=smoothstep(.62,.97,wet);
                    half ripple=.5+.5*sin(9*p.x+wet*5+sin(_Clock*2.12+4*p.x));
                    color*=lerp(half3(.69,.51,.39),half3(.036,.18,.23),wet);
                    color+=half3(.003,.092,.122)*edge*ripple*ripple;
                    lit=.87+.33*diff;
                }
                if(tag==12)
                {
                    // Specular highlights on bronze bands and dark iron links.
                    color+=.37*spec;
                    lit=.46+1.14*diff;
                }
                if(tag==13 || tag==14)
                {
                    half canopy=saturate(.4+.31*n.y+.38*diff);
                    if(tag==13)
                    {
                        // Break up stretched leaves on the vertical faces of cypress trees.
                        float2 q=p*1.73+i.world.y*float2(.54,1.01);
                        float2 uv=float2(234,1254-262)+abs(frac(q)*2-1)*float2(49,-55);
                        half3 leaves=Atlas(uv/1254.0);
                        color=lerp(color,leaves,.68*(1-saturate(n.y)))*half3(.9,1.19,.73);
                    }
                    else color*=half3(1.76,1.26,1.46);
                    lit=canopy*canopy*1.52+.42;
                }
                float side=max(abs(p.x-6.5)-7.41,abs(p.y-6.5)-7.5);
                half fade=smoothstep(0,3.24,side);
                color*=shade*(lit*i.data.y);
                color=lerp(color,color*half3(.35,.39,.49)+half3(.019,.026,.05),fade);
                color=lerp(dot(color,half3(.23,.71,.06)),color,1.12);
                return half4(max(color,0),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
