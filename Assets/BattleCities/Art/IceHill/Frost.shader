Shader "Battle Cities/Test/Ice Hill"
{
    Properties
    {
        _Frost("Relief, fractures and powder",2D)="gray"{}
        _Ridge("Glacial quartz",2D)="white"{}
        _Contact("Contact shadows",2D)="black"{}
        _Outer("Outer ice shore",Vector)=(0,0,0,0)
        _Inner("Inner ice shore",Vector)=(0,0,0,0)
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
            TEXTURE2D(_Frost); SAMPLER(sampler_Frost);
            TEXTURE2D(_Ridge); SAMPLER(sampler_Ridge);
            TEXTURE2D(_Contact); SAMPLER(sampler_Contact);
            CBUFFER_START(UnityPerMaterial)
                float4 _Outer,_Inner;
                float _Clock;
            CBUFFER_END
            struct Input { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 tint:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.positionOS.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.tint=v.color;
                if(v.color.a>9.5/255.0)
                {
                    // Unpack texel coordinates before interpolation across faces.
                    float2 texel=round(v.color.rg*255);
                    texel.x+=256*round(v.color.b*255);
                    o.tint.xy=(texel+.5)*float2(1.0/472,-1.0/170)+float2(0,1);
                }
                return o;
            }

            float Inside(float2 p,float4 box)
            {
                float2 d=min(p-box.xy,box.zw-p);
                return min(d.x,d.y);
            }
            float Shore(float2 p,float4 box,float radius)
            {
                float2 d=abs(p-.5*(box.xy+box.zw))-.5*(box.zw-box.xy)+radius;
                return radius-length(max(d,0))-min(max(d.x,d.y),0);
            }
            half3 Rink(float2 p,half3 a,half3 b)
            {
                // The scratches stay anchored to the world. Only the highlights drift.
                half shine=saturate(.5+.5*sin(dot(p,float2(2.1,1.7))+.98*_Clock+1.9*a.r));
                half strand=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,float2(p.y*.411+p.x*.08,p.x*.318-p.y*.061)).g;
                half cracks=saturate(smoothstep(.074,.86,a.g)*.86+smoothstep(.095,.63,b.g)*.41+strand*.63);
                half depth=saturate(.47*a.r+.32*b.r+.15*(a.b-.5)+.11*shine+.102);
                half3 body=lerp(half3(.0001,.19,.67),half3(.0003,.98,1.49),depth);
                body+=half3(.92,.76,.72)*(cracks*(.31+.97*shine)+.62*smoothstep(.74,.98,b.b)*shine);
                return body;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=float2(i.world.x,-i.world.z);
                half3 n=normalize(i.normal);
                half id=round(i.tint.a*255);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow=sun.shadowAttenuation;
                half diff=saturate(dot(n,sun.direction));
                half3 lobe=normalize(sun.direction+half3(0,.94,-.342));
                half spec=pow(saturate(dot(n,lobe)),24);
                half3 a=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,p*.201).rgb;
                half3 b=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,float2(p.x*.64+p.y*.27,p.x*.28-p.y*.64)).rgb;
                half3 shade=lerp(half3(.293,.481,.966),half3(1,1,1),shadow);
                if(id==0)
                {
                    half contact=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,p/13).r;
                    // Keep the snowdrifts anchored to the two physical edges. Broad
                    // scallops taper into broken powder and translucent, frosted ice.
                    float edge=min(Shore(p,_Outer,.55),-Shore(p,_Inner,.42));
                    half drift=.055*sin(dot(p,float2(4.3,5.2)))+.037*sin(dot(p,float2(-8.3,11.6)));
                    half grain=.16*(a.r-.5)+.12*(b.r-.5)+.12*(a.b-.5)+.11*(b.b-.5);
                    edge+=clamp(drift+grain,-.17,.17);
                    half slush=smoothstep(-.14,.25,edge);
                    half crust=smoothstep(-.04,.055,edge);
                    half dust=smoothstep(.56,.72,b.b+.19*(a.r-.5))*(1-smoothstep(.04,.38,edge));
                    half relief=(a.b-.5)*.84+(b.b-.5)*.49+(a.r-.5)*.18;
                    half3 snow=half3(1.19,1.235,1.54)+half3(1.24,1.14,.82)*relief;
                    snow+=half3(.08,.075,.06)*smoothstep(.78,.98,b.b);
                    half3 ice=Rink(p,a,b);
                    half3 shelf=lerp(half3(.39,.85,1.43)+relief*.48,ice,slush);
                    half3 result=lerp(snow,shelf,(.56*crust+.44*slush)*(1-.85*dust));
                    result+=half3(.15,.17,.2)*(1-smoothstep(.0,.083,abs(edge+.046)));
                    // Cool bounce and blue contact shadows against the cliffs.
                    float outside=-Inside(p,float4(0,0,13,13));
                    half rim=1-smoothstep(.01,.33,abs(outside-.06));
                    contact*=1-smoothstep(0,.17,outside);
                    result*=1-half3(.72,.63,.355)*max(rim,contact);
                    result*=lerp(half3(1,1,1),half3(.29,.44,.75),smoothstep(.15,2.55,outside));
                    return half4(result*shade,1);
                }
                if(id==1)
                {
                    half light=saturate(.63*n.y+.58*diff-.09+.08*b.b);
                    half3 snow=lerp(half3(.086,.239,.74),half3(1.8,1.8,2.06),light*light);
                    return half4((snow+.086*(b.b-.5)+.17*spec)*shade,1);
                }
                if(id>=10)
                {
                    half3 art=SAMPLE_TEXTURE2D(_Ridge,sampler_Ridge,i.tint.xy).rgb;
                    if(id==12)
                    {
                        half3 ledge=art*(.9+.39*diff+.44*art.r);
                        return half4(ledge*lerp(shade,half3(1,1,1),.72),1);
                    }
                    // Animated, angled subsurface glints. The cut planes pick up
                    // light independently, with a brighter reflection on the crown.
                    half facets=saturate(dot(n,half3(.55,.76,-.35)));
                    half sweep=saturate(.5+.5*sin(3.71*p.x+2.47*i.world.y+_Clock*1.53+.6*n.x));
                    half band=sweep*sweep;
                    band*=band;
                    half brightEdge=smoothstep(.32,.89,art.r);
                    half glint=band*band*(brightEdge+.6*smoothstep(.68,.89,b.b));
                    half3 ice=art*half3(.76,.74,1.77)*(.81+.32*facets);
                    half3 flecks=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,p*1.34+i.world.y*.29).rgb;
                    half vein=smoothstep(.18,.74,flecks.g)*(.15+.56*band);
                    half dust=smoothstep(.63,.87,flecks.b);
                    ice+=half3(.001,.09,.31)*facets*(id==11 ? 1 : .24);
                    ice+=half3(.7,1.12,1.6)*(glint*.74+vein+dust*.67);
                    ice+=half3(.96,1.32,1.47)*brightEdge;
                    return half4(ice*lerp(shade,half3(1,1,1),.87),1);
                }
                if(id==3)
                {
                    // Ice striations follow the cliff faces instead of the floor UVs.
                    float2 face=float2(p.x*.97+p.y*.43,p.y*.38+i.world.y*.82);
                    half3 veins=SAMPLE_TEXTURE2D(_Frost,sampler_Frost,face*.97).rgb;
                    half side=saturate(.49+.51*n.x);
                    half cut=pow(saturate(1-abs(n.x)),3);
                    half reflection=saturate(.1+.62*diff+.23*n.y+.16*veins.r);
                    half3 ice=lerp(half3(.006,.038,.285),half3(.002,1.117,1.85),reflection);
                    ice*=lerp(half3(.26,.32,.62),half3(1.4,1.32,1.18),side);
                    ice+=half3(.06,.47,.6)*cut*reflection;
                    ice+=half3(.67,1,1.16)*(smoothstep(.12,.79,veins.g)*.87+.15*b.g+spec*.8);
                    ice*=.39+.61*smoothstep(.015,.5,i.world.y);
                    return half4(ice*shade,1);
                }
                if(id==8)
                {
                    // Crisp shaded folds help the snow line stand out against white ground.
                    half amount=saturate(.12+.71*diff+.43*n.y+.063*(b.b-.5));
                    half3 snow=lerp(half3(.085,.249,.662),half3(1.72,1.94,2.17),amount*amount);
                    snow+=half3(.24,.26,.29)*spec;
                    return half4(snow*shade,1);
                }
                if(id==9)
                {
                    return half4(i.tint.rgb*i.tint.rgb*(1.27+.44*diff),1);
                }
                half3 rgb=i.tint.rgb*i.tint.rgb;
                half light=.17+1.02*diff+.155*(a.r-.5);
                half3 value=rgb*light;
                if(id==2)
                {
                    half rim=saturate(4*n.y*(1-n.y));
                    value+=half3(.58,.79,1)*(.24*rim*diff+.54*spec);
                    value+=half3(.001,.009,.058)*saturate(n.y);
                }
                else if(id==6)
                {
                    half bevel=saturate(n.y*(1-n.y)*5);
                    value=rgb*(.38+1.08*diff+.18*(a.b-.5))*half3(1,.77,.57);
                    value+=half3(.92,.47,.13)*bevel*(.23+.39*diff)+.085*spec;
                }
                else if(id==4)
                {
                    half sky=saturate(.15+.41*n.y+.64*diff);
                    half strata=.87+.29*a.r+.24*(b.b-.5);
                    value=rgb*(.23+1.45*sky)*strata+half3(.007,.012,.035);
                    value*=.47+.53*smoothstep(0,.44,i.world.y);
                    value+=half3(.094,.19,.31)*spec;
                    // Compress the distant mountains into cool atmospheric perspective.
                    float outside=-Inside(p,float4(0,0,13,13));
                    value=lerp(value,half3(.14,.247,.465),.68*smoothstep(1.4,4.15,outside));
                }
                else value+=spec*.17;
                return half4(value*shade,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
