Shader "Battle Cities/Test/Cyberphunk City 1"
{
    Properties
    {
        _Signs("Night market atlas",2D)="white"{}
        _Spill("Reflected signs and contact",2D)="black"{}
        _Clock("Time",Float)=0
        _Railway("Rail district",Float)=0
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
            TEXTURE2D(_Signs); SAMPLER(sampler_Signs);
            TEXTURE2D(_Spill); SAMPLER(sampler_Spill);
            CBUFFER_START(UnityPerMaterial)
                float _Clock, _Railway;
            CBUFFER_END
            struct Input {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
            struct Output {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;half2 data:TEXCOORD3;};

            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.positionOS.xyz);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;
                o.data=half2(round(v.color.r*255),v.color.g*1.9921875);
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }

            half3 Art(float2 texel)
            {
                return SAMPLE_TEXTURE2D(_Signs,sampler_Signs,(float2(texel.x,1253-texel.y)+.5)/1254.0).rgb;
            }
            float Line(float x,float radius,float aa)
            {
                return 1-smoothstep(radius-aa,radius+aa,abs(x));
            }
            float Dash(float x,float spacing)
            {
                return abs(frac(x/spacing+.5)-.5)*spacing;
            }
            half3 Road(float2 p)
            {
                float t=_Clock;
                float2 d=abs(p-6.5);
                float aa=max(.003,.54*fwidth(p.x));
                // Use only clean road swatches. Two differently oriented scales
                // give fine cracks and rough aggregate without tiled street paint.
                float2 a=abs(frac(float2(.463*p.x+.113*p.y,.57*p.y-.069*p.x))*2-1);
                float2 b=abs(frac(float2(.689*p.x-.139*p.y,1.14*p.y+.212*p.x))*2-1);
                float2 c=abs(frac(float2(.325*p.x+.061*p.y,.44*p.y-.202*p.x))*2-1);
                half grain=Art(float2(410,56)+a*float2(62,87)).b;
                half fleck=Art(float2(647,340)+b*float2(51,75)).b;
                half glaze=Art(float2(68,478)+c*float2(63,77)).g;
                half rough=saturate(.06+grain*.52+fleck*2.26+glaze*.3);
                half asphalt=.58+.97*rough+.48*fleck;
                half3 color=half3(.019,.020,.049)*asphalt;

                // Two north/south streets, cross streets, crossings and broken
                // center paint. All coordinates are fixed to the playfield.
                float lane=abs(d.x-(2.76+.24*_Railway));
                float crossing=abs(d.y-(1.94+.21*_Railway));
                float crossY=min(crossing,abs(d.y-6.15));
                if(_Railway>.5)crossY=min(crossY,abs(d.y-.556));
                half road=Line(lane,.355,aa);
                half zebra=road*Line(crossY,.188,aa);
                half stripe=Line(Dash(lane,.151),.037,aa)*zebra;
                half sides=Line(lane-.346,.016,aa)*(1-zebra);
                half kerb=(1-_Railway)*(Line(crossing,.014,aa)+.37*Line(d.y-1.75,.014,aa))*(1-road);
                half marking=saturate(.49+saturate(rough)*.72);
                float tip=max(Dash(d.y,.56)-.096,0);
                half glow=exp2(-240*lane*lane-165*tip*tip);
                half dash=Line(lane,.019,aa)*Line(Dash(d.y,.56),.144,aa);
                dash+=(1-_Railway)*Line(d.y,.017,aa)*Line(Dash(d.x,.442),.123,aa);
                color*=1-.31*road;
                color+=half3(.31,.267,.46)*(sides+kerb*.79)*marking;
                color+=half3(.84,.75,1.02)*stripe*marking;
                color+=half3(2.4,1.34,.064)*(dash+.042*glow)*(1-zebra);

                // Puddle rings: one expanding annulus per staggered cell.
                float2 cell=floor(p*1.32);
                float3 hash=frac(float3(cell.xyx)*float3(.1031,.103,.0973));
                hash+=dot(hash,hash.yzx+33.33);
                float3 seed=frac((hash.xxy+hash.yxx)*hash.zyx);
                float phase=frac(.78*t+seed.z);
                float2 delta=frac(p*1.32)-(.24+.52*seed.xy);
                float r=length(delta)-phase*.22;
                half ring=(1-smoothstep(.0,.025,abs(r)))*(1-phase)*step(.81,seed.x);
                float wobble=sin(p.y*24+3.4*t+glaze*3);
                float2 offset=float2((rough-.43)*.241+.012*wobble,(glaze-.16)*.177)+ring*delta*.56;
                half4 lamp=SAMPLE_TEXTURE2D(_Spill,sampler_Spill,(p+offset)/13);
                half ripple=.86+.14*sin(p.y*51+2.37*t+rough*8);
                half spec=.077+.69*rough*rough+1.92*smoothstep(.59,1,rough);
                color+=lamp.rgb*spec*ripple;
                color+=half3(.024,.037,.068)*ring;
                color*=1-.81*lamp.a;
                return color*lerp(1,.28,smoothstep(6.45,8,max(d.x,d.y)));
            }

            half4 Frag(Output i):SV_Target
            {
                float2 p=float2(i.world.x,-i.world.z);
                half tag=i.data.x;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow=sun.shadowAttenuation;
                if(tag==0)return half4(Road(p)*lerp(half3(.42,.44,.65),half3(1,1,1),shadow),1);
                half3 col=SAMPLE_TEXTURE2D(_Signs,sampler_Signs,i.uv).rgb;
                if(tag==4)
                {
                    float2 v=float2(i.uv.x*1254-.5,1253.5-i.uv.y*1254);
                    float angle=_Clock*2.68;
                    v=mul(float2x2(cos(angle),-sin(angle),sin(angle),cos(angle)),v);
                    col=Art(float2(510,574)+v*18.3);
                }
                half bright=max(max(col.r,col.g),col.b);
                half3 normal=normalize(i.normal);
                half lit=.71+.44*saturate(dot(normal,sun.direction));
                half blink=.91+.09*sin(_Clock*2.35+i.world.x*1.8);
                if(tag==1)col*=lit;
                if(tag==3)col*=1+.48*blink*smoothstep(.3,.9,bright);
                if(tag==5)col=half3(.009,.009,.026)+col*half3(.23,.31,.56);
                if(tag==6)
                {
                    half scan=pow(saturate(.5+.5*cos(8*p.y+_Clock*2.4)),9);
                    col*=half3(1.29,.97,1.23)*(.84+.24*blink+.42*scan);
                }
                col*=lerp(.56+.44*shadow,1,smoothstep(.32,.9,bright));
                half distanceToStreet=max(abs(p.x-6.5),abs(p.y-6.5))-6.5;
                col*=lerp(1,.19,smoothstep(.24,2.66,distanceToStreet));
                return half4(col*i.data.y,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
