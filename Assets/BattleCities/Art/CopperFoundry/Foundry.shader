Shader "Battle Cities/Test/Copper Foundry"
{
    Properties
    {
        _Sheet("Plates, flow, grain", 2D) = "white" {}
        _FoundryWear("Scale, roughness, scratches", 2D) = "gray" {}
        _Contact("Walls", 2D) = "black" {}
        _Board("Draft dimensions", Vector) = (13,13,0,0)
        _Module("Local foundry coordinates", Vector) = (0,0,0,0)
        _Floor("Floor", Float) = 0
        _Heat("Grate heat", Float) = 1
        _Clock("Local phase", Float) = 0
        _Pulse("Hit, radius and intensity", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Sheet);
            SAMPLER(sampler_Sheet);
            TEXTURE2D(_FoundryWear);
            SAMPLER(sampler_FoundryWear);
            TEXTURE2D(_Contact);
            SAMPLER(sampler_Contact);
            CBUFFER_START(UnityPerMaterial)
                float _Floor, _Clock, _Heat;
                float4 _Pulse, _Board, _Module;
            CBUFFER_END
            struct Input
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                half4 color:COLOR;
                float2 data:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tint:TEXCOORD2;
                half finish:TEXCOORD3;
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.world=TransformObjectToWorld(v.positionOS.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.tint=v.color;
                o.finish=v.data.x*16;
                return o;
            }
            // Soft, moving pockets of yellow-white melt inside a darker red crust.
            half3 Melt(float2 p, float t)
            {
                float2 uv=p*.342;
                half f=SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv+float2(.024,-.039)*t).g;
                half g=SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv*1.6+float2(-.013,.052)*t+.106*f).g;
                half core=saturate(1.78*(f*.62+g*.38)-.40);
                half vein=abs(f-g*.51-.23);
                half3 hot=lerp(half3(.83,.008,.0004),half3(3.25,.228,.0006),core);
                hot+=half3(1.6,1.04,.006)*smoothstep(.57,.94,core);
                hot+=half3(.78,.35,.007)*(1-smoothstep(0,.046,vein))*smoothstep(.32,.78,g);
                // One staggered bubble per patch, with an illuminated rim and recessed centre.
                float2 grid=p*1.56;
                float id=frac(dot(floor(grid),float2(.3187,.5732)));
                float age=frac(id*7.1+t*.51);
                float2 u=frac(grid)-.5+.22*sin(48*id+float2(.74,1.7)*t);
                float r=length(u)+.118*(g-.5);
                half a=smoothstep(.13,.47,age)*(1-smoothstep(.51,.68,age));
                hot*=1-.24*a*(1-smoothstep(.15,.21,r));
                hot+=a*half3(1.2,1.05,.019)*(1-smoothstep(.003,.028,abs(r-.38*age-.043)))*saturate(.82-u.y*3.7);
                half fleck=SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,uv*4.2+g*.071-float2(.018,.09)*t).g;
                hot+=half3(2.8,2.43,.54)*smoothstep(.69,.867,fleck);
                hot+=half3(.42,.24,.009)*smoothstep(.63,.81,fleck);
                hot*=half3(.85,.65,.6)+.42*smoothstep(.23,.58,core);
                return hot*(.95+.05*sin(3*t));
            }

            half3 PressureDial(float2 q,float t)
            {
                float2 v=(float2(4.55,6.92)-q)/.288;
                float r=length(v);
                float a=atan2(v.x,-v.y+.00001);
                float width=clamp(fwidth(v.x),.024,.2);
                half3 c=half3(.99,.804,.51)*(1-.68*smoothstep(.67,1.,r));
                half ticks=1-smoothstep(.025,.025+width,abs(frac(a*2.9+.5)-.5));
                c=lerp(c,half3(.05,.018,.002),ticks*smoothstep(.63,.73,r)*step(abs(a),2.55));
                if(a>1.22 && a<2.52 && r>.725 && r<.887) c=half3(.97,.056,.005);
                float theta=.59+.44*sin(t*1.49+q.y*.16)+.032*sin(t*14)+1.4*_Pulse.w;
                float2 dir=float2(sin(theta),-cos(theta));
                float needle=length(v-dir*clamp(dot(v,dir),-.3,.766));
                return lerp(c,half3(.66,.006,.001),1-smoothstep(.048,.048+width,needle));
            }

            // Recessed panel seams and paired countersunk fasteners. World units
            // preserve the detail size as the camera follows a player.
            half3 Deck(float2 p,float2 q,half3 grain,half shadow,half heat,float t)
            {
                float edge=max(q.x,q.y);
                bool wide=_Board.w>.5;
                float pitch=wide?2.58:1.5;
                float2 tile=(p+.25)/pitch;
                tile.x+=floor(tile.y*.5)*.38;
                float2 s=frac(tile);
                float2 ds=min(s,1-s)*pitch;
                float seam=min(ds.x,ds.y);
                half blue=grain.b*.52+grain.g*.48;
                half3 metal=half3(.036,.063,.119)*(.47+1.03*blue);
                metal*=.94+.12*frac(dot(floor(tile),float2(.415,.643)));
                metal*=.35+.65*smoothstep(.002,.021,seam);
                float bandDistance=min(abs(s.x-.017),abs(s.y-.017));
                metal+=(1-smoothstep(.001,.009,bandDistance))*half3(.023,.031,.038);
                float2 center=wide?(ds-.133)*.68:ds-.093;
                float d2=dot(center,center);
                float2 rv=center*sign(.5-s)+.012;
                half head=(1-smoothstep(.00005,.0014,dot(rv,rv)));
                metal=lerp(metal,.017+head*head*half3(.46,.49,.55),1-smoothstep(.001,.002,d2));
                half ao=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,p/_Board.xy).r*(1-step(6.5,edge));
                if (wide)
                {
                    // Warm reflections below the copper headers.
                    float2 d=abs(p-_Board.xy*.5);
                    float2 glow=float2((d.x-7.12)*2.24,(d.y-8.55)*.59);
                    half glint=1/(1+dot(glow,glow));
                    half sheen=saturate(.06+grain.b+grain.g*.34)*(.96+.04*sin(t*5));
                    half3 lit=metal*(.29+.71*shadow);
                    lit+=half3(.55,.116,.012)*(.63*glint*sheen+.37*saturate(heat-.1))*(.61+.39*shadow);
                    // Mark the edge of the drivable area on wider screens.
                    return lit*(1-ao)*(1-.89*smoothstep(6.46,7.65,edge));
                }
                half bounce=saturate((heat-.106)*1.2);
                // Stretched reflections from the pipework and the trough's hot corners.
                float2 glint=float2((q.x-5.44)*4,(q.y-4.15)*.66);
                half warm=1/(1+dot(glint,glint));
                float2 lamp=float2((q.x-2.48)*5,(q.y-6.63)*3);
                warm+=1.35/(1+dot(lamp,lamp));
                warm*=saturate(.06+1.2*grain.b+.27*grain.g)*(.93+.07*sin(5*t));
                half3 lit=metal*(.29+.71*shadow);
                lit+=half3(.60,.122,.005)*(.87*warm+.51*bounce)*(.66+.34*shadow);
                lit+=half3(.09,.023,.003)*saturate(1-abs(edge-6.5)*1.94);
                lit*=1-.65*smoothstep(6.22,6.53,edge);
                lit*=1-ao;
                // The service trench sits in shadow outside the main piping.
                return lit*(1-.74*smoothstep(6.54,7.52,edge));
            }

            // Finish codes come from the lathed / milled parts in Blender.
            // Scale texture channels are oxidation, roughness and scored paint.
            half3 Machinery(half id, half3 albedo, float2 p, float2 q, float h, half3 n,
                            half shadow, half heat, float t)
            {
                bool bay=q.x>4.32;
                float2 well=bay?float2(abs(q.x-5.5),q.y):q;
                float wall=bay?max(well.x-.754,well.y-1.077):max(max(q.x,q.y),dot(q,float2(.707107,.707107)))-.76;
                half3 patina=SAMPLE_TEXTURE2D(_FoundryWear,sampler_FoundryWear,p*.363+h*float2(.216,-.14)).rgb;
                half rough=patina.g;
                half up=saturate(n.y);
                half3 N=normalize(n+half3(.067,0,.113)*(rough-.5));
                half diff=saturate(dot(N,half3(-.444,.76,.472)));
                half satin=pow(saturate(dot(N,half3(-.204,.955,.213))),24);
                half shine=pow(saturate(dot(N,half3(-.4,.76,.512))),14);
                half edge=pow(saturate(dot(N,half3(.58,.73,-.36))),11);
                half facing=saturate(dot(N,half3(0,.94,-.342)));
                half reflected=(.08+.92*shadow)*(.64+rough*.76);
                half3 spec=half3(1,.918,.845)*(satin*.23+shine*1.8)+half3(.55,.62,.91)*edge*.68;
                spec*=reflected;
                half3 warm=half3(1,.183,.009)*(.94+.055*sin(7*t+p.x));
                half firelight=1/(1+64*wall*wall);
                half scuff=saturate(patina.b*1.61);
                half scale=smoothstep(.628,.866,patina.r);
                half3 lit=0;
                if(id==8)
                {
                    half3 lava=Melt(p,t);
                    // Contain highlights before transparent soot passes over the melt.
                    lava=min(lava,half3(1.92,.875,.32));
                    lava.g=min(lava.r*.59,lava.g);
                    half recess=smoothstep(.0,.164,-wall);
                    if(!bay)
                    {
                        // Bar shadows fall on the melt itself.
                        float span=abs(q.x-.239*min(2,round(q.x/.239)));
                        recess*=.36+.64*smoothstep(.036,.104,span);
                    }
                    lit=lava*lerp(half3(.19,.037,.002),half3(1.06,.91,.64),recess);
                }
                else if(id==9 || id==10)
                {
                    // Turned steel heads and copper bosses sit inside black washers.
                    half3 tint=id==9?half3(.36,.333,.316):half3(.96,.204,.049);
                    lit=tint*(.047+diff*diff*1.32)*(.35+.65*shadow);
                    lit+=spec*(id==9?half3(1.19,1.24,1.36):half3(1.76,.731,.326))+warm*pow(1-facing,3)*.16;
                    lit*=.88+.24*rough;
                }
                else if(id==4)
                {
                    // Longitudinal specular on the five fire-blackened round bars.
                    half k=n.x+.24+.065*(rough-.5);
                    half reflectedStrip=1/(1+k*k*25);
                    half base=saturate(1-abs(wall+.025)*4);
                    lit=half3(.011,.012,.021)+half3(.128,.115,.114)*reflectedStrip*(.26+rough);
                    lit+=half3(.051,.023,.012)*scuff;
                    lit+=warm*(.005+.59*pow(abs(n.x),6));
                    lit*=1-.74*base;
                }
                else if(id==7)
                {
                    float stripe=frac((p.x+p.y*.73)*2.96);
                    half band=smoothstep(.445,.485,stripe)*(1-smoothstep(.952,1.,stripe));
                    half inset=smoothstep(.0,.043,.09-abs(q.y-1.208));
                    lit=lerp(half3(.013,.009,.014),half3(1.77,.745,.009),band)*(.58+rough*.7);
                    lit=lit*(.52+.48*inset)+warm*.053+scuff*.12;
                }
                else if(id==5) lit=half3(.004,.004,.008)+warm*firelight*.091;
                else if(id==12) lit=half3(.011,.014,.024)*(.35+up+rough)+spec*.073+warm*heat*.015;
                else if(id==6 || id==3 || id==13)
                {
                    // Orange rolled edges, blackened recess and uneven hammered casting.
                    half d=id==6?.38:id==13?1.63:1.;
                    half grain=.49+.61*rough+.36*patina.r;
                    lit=half3(.615,.085,.026)*grain*d*(.17+1.12*diff*diff)*(.43+.57*shadow);
                    lit+=half3(.46,.194,.081)*scale*.415;
                    lit+=spec*half3(1,.491,.287)*.89;
                    lit+=half3(1,.45,.169)*scuff*.96;
                    lit+=warm*firelight*(.059+.46*(1-up));
                    if(id==6)
                    {
                        half moltenEdge=saturate(1-abs(wall)*19);
                        lit=lit*(.26+.39*up)+warm*(.64+.39*rough)*moltenEdge*moltenEdge;
                    }
                    else if(id==3 && !bay)
                    {
                        half roll=smoothstep(.006,.067,wall)*(1-smoothstep(.137,.206,wall));
                        lit*=.43+.57*roll;
                        lit+=half3(.31,.105,.009)*pow(1-up,2)*firelight;
                    }
                    else if(id==13)lit+=half3(.69,.259,.071);
                    else if(id==3 && bay)lit+=half3(.89,.156,.009)*(.49+.51*up);
                }

                // Drawn steel X straps have a raised bevel and a dark contact flange.
                else if(id==2)
                {
                    half sheen=sin(10*p.x-7*p.y)*.085;
                    lit=half3(.338,.301,.289)*(.68+.4*rough+sheen)*(.3+.82*up);
                    lit=(lit+spec*.86+half3(.46,.392,.305)*scuff)*(.43+.57*shadow);
                }
                else
                {
                    float2 xy=abs(frac(p+step(1.77,q.y)*.5)-.5);
                    float rim=bay?min(abs(well.x-.995),abs(well.y-1.493)):.495-max(xy.x,xy.y);
                    half nearEdge=1-smoothstep(.01,.145,rim);
                    half chipped=smoothstep(.78,1.,patina.r+nearEdge*.114);
                    half3 enamel=albedo*half3(.82,.85,.97)*(.60+.58*rough+.11*patina.r);
                    lit=enamel*(.14+.94*up)*(.33+.67*shadow);
                    lit+=spec*(.34+.54*nearEdge);
                    lit=lerp(lit,half3(.396,.142,.055),chipped*(.024+.37*nearEdge));
                    lit+=half3(.48,.214,.079)*scuff*(.28+nearEdge);
                    if(!bay)
                    {
                        bool braced=q.y>1.7 || min(q.x,q.y)>.5;
                        half recess=braced?(1-smoothstep(.075,.169,abs(xy.x-xy.y)))*(1-smoothstep(.28,.379,max(xy.x,xy.y))):0;
                        lit*=1-.64*recess;
                        // The octagon overhang darkens only the nine central tiles.
                        if(q.y<1.53)lit*=1-.78*_Heat*(1-smoothstep(.185,.282,wall));
                    }
                    lit+=warm*(.016*heat+.18*firelight);
                    if(bay)
                    {
                        half d=abs(max(well.x-.798,well.y-1.296));
                        lit=lit*(.61+.34*smoothstep(.0,.067,d))+warm*.24*saturate(1-d*28);
                    }
                }
                return lit;
            }

            half4 Frag(Output i):SV_Target
            {
                float2 p=i.world.xz*float2(1,-1);
                // The original kit uses a 13-tile coordinate system. Remap
                // only the material's local detail, never positions or shadows.
                float2 world=p;
                if (_Module.z>0) p=p*float2(_Module.z,_Module.w>0?_Module.w:1)+_Module.xy;
                float2 q=abs(p-6.5);
                if (_Board.z>.5 && _Module.z<.5)
                {
                    float2 edge=abs(world-_Board.xy*.5)-_Board.xy*.5;
                    q=6.5+edge*lerp(13/_Board.xy,1,step(0,edge));
                    if (_Floor>.5) q=6.5+edge;
                }
                float t=_Clock;
                float height=i.world.y;
                half tag=round(i.tint.a*255);
                half3 metal=i.tint.rgb;
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow=key.shadowAttenuation;
                half3 n=normalize(i.normal);
                half diff=saturate(dot(n,key.direction));
                float2 bay=max(float2(abs(q.x-5.5)-.94,q.y-1.42),0);
                half heat=1/(1+dot(bay,bay)*4.25)+_Heat/(1+dot(q,q)*1.44);
                if (_Board.w>.5)
                {
                    float2 fromCenter=abs(world-_Board.xy*.5);
                    float2 trough=max(float2(abs(fromCenter.x-8)-1.44,fromCenter.y-2.91),0);
                    heat=1/(1+dot(trough,trough)*3.4)+_Heat/(1+dot(fromCenter,fromCenter)*.36);
                    // Measure the rim from each corner in unscaled tile units.
                    // The imported furnace and bays keep their module coordinates.
                    if (_Module.z<.5) q=6.5+fromCenter-_Board.xy*.5;
                }
                if (_Board.z>.5)
                    heat=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,world/_Board.xy).g;
                heat*=.94+.06*sin(6*t+q.x);
                half3 grain=SAMPLE_TEXTURE2D(_Sheet,sampler_Sheet,p*.185+float2(.14,.27)*height).rgb;
                float2 delta=world-_Pulse.xy;
                half flash=_Pulse.w*_Pulse.w/(1+dot(delta,delta)*2.8);
                half3 flare=flash*half3(1.5,.32,.012);
                if(_Floor>.5) return half4(Deck(p,q,grain,shadow,heat,t)+flare,1);
                half3 lit=0;
                half dim=1-.77*smoothstep(7.28,7.95,max(q.x,q.y));
                half stain=.56+.57*grain.b+.32*grain.g;
                half spec=pow(saturate(dot(n,normalize(key.direction+half3(0,1,-.25)))),25);
                if(tag<128)
                {
                    // The procedural meshes store an sRGB palette in Color32.
                    metal=metal*metal;
                    if(tag==5)return half4(PressureDial(q,t),1);
                    if(tag==3 || tag==4)
                    {
                        half blink=.86+.22*sin(t*4+q.x)+_Pulse.w;
                        return half4((tag==3?half3(.023,1.76,2.24):half3(3,.69,.037))*blink,1);
                    }
                    if(tag==6)
                    {
                        half top=smoothstep(.201,.230,height);
                        half3 fired=metal*lerp(half3(.34,.17,.08),half3(1.59,1.39,1.07),saturate(n.y));
                        fired*=.34+.66*top;
                        fired*=.57+.43*shadow;
                        half bevel=step(.35,n.y)*(1-step(.91,n.y));
                        half chips=smoothstep(.75,.94,grain.b);
                        fired=fired*(.63+.36*stain)+half3(1.5,.71,.24)*bevel*top*(.026+.49*diff*diff+chips*.78);
                        fired+=half3(1,.58,.2)*chips*chips*.65;
                        float2 crack=frac(p*float2(5.6,8.3)+.19*grain.g+.027*grain.b);
                        half fleck=saturate(1-abs(crack.x+crack.y-1.03)*18)*smoothstep(.644,.76,grain.g);
                        fired+=half3(.64,.4,.12)*fleck;
                        return half4(fired*half3(1.42,1.13,.82)+flare,1);
                    }
                    if(tag==2)
                    {
                        float band=frac((q.x+q.y*.74)*2.39);
                        metal=lerp(half3(.012,.014,.021),half3(1.2,.51,.012),smoothstep(.45,.5,band));
                    }
                    half pipe=step(tag,2.5);
                    half3 baseLight=half3(.094,.11,.15)+(.12+.61*diff)*shadow;
                    lit=metal*baseLight*stain;
                    if(pipe>.5)
                    {
                        // Broad reflected sky, narrow hot strip lights and a dark
                        // reflection on the far side of the spun copper.
                        half side=n.x+n.z;
                        half h=saturate(n.y);
                        half bandDistance=side+.263+(grain.b-.5)*.12;
                        half highlight=1/(1+bandDistance*bandDistance*118);
                        half cool=1/(1+528*(side-.713)*(side-.713));
                        half fresnel=pow(1-h,3);
                        half valley=1-.83/(1+77*(side-.39)*(side-.39));
                        half3 glint=half3(1,.71,.52)*highlight+half3(.76,.77,1)*cool*.98;
                        lit=metal*(.005+h*h*h*h*1.02)*valley*stain;
                        lit+=glint*(metal+.74)*(.96+.97*shadow)*h*stain*stain;
                        lit+=fresnel*(metal+.023)*half3(1.01,.59,.40);
                        lit+=metal*half3(.34,.038,.004)*h*h*h;
                        lit*=.16+.84*shadow;
                        half rolled=smoothstep(.69,.94,grain.b);
                        lit+=half3(.98,.58,.26)*rolled*highlight;
                        lit*=.62+.38*smoothstep(.045,.26,h);
                        // Secondary collars are cooler than the main castings.
                        lit*=.26+.74*smoothstep(.005,.061,abs(side-.47));
                        if(q.y>6.48)lit*=.43+.57*smoothstep(.38,.53,length(q-float2(4.55,6.92)));
                        // Dark joint gaps, bright polished lips at each compression fitting.
                        float run=q.x>6.49?q.y:q.x;
                        float2 gaps=q.x>6.49?float2(4.825,3.945):float2(5.2,3.84);
                        float2 dist=abs(gaps-run)-(q.x>6.49?float2(.065,.083):float2(.065,.124));
                        half joint=min(abs(dist.x),abs(dist.y));
                        lit*=.31+.69*smoothstep(.004,.044,joint);
                        lit+=half3(1,.46,.21)*saturate(1-abs(joint-.019)*83)*h*shadow;
                    }
                    else
                    {
                        half bevel=step(.3,n.y)*(1-step(.94,n.y));
                        lit+=half3(.47,.51,.57)*bevel*diff*diff;
                        lit+=spec*.12*shadow;
                    }
                    lit+=half3(.004,.196,.288)*saturate(1-min(length(q-float2(6.92,4.395)),length(q-float2(1.592,6.918)))*3.45);
                    lit+=half3(.46,.098,.003)*saturate(1-length(q-float2(2.666,6.696))*3.51);
                    lit+=half3(.32,.073,.005)*heat*(metal+.08);
                    lit+=pipe*half3(.23,.032,.004)*_Pulse.w*max(0,1-abs(length(delta)-_Pulse.z));
                    return half4((max(0,lit-.008)*half3(1.34,1.04,.95)+flare)*dim,1);
                }

                if(i.finish > .5h)
                    return half4(Machinery(round(i.finish),metal,p,q,height,n,shadow,heat,t)+flare,1);
                // Legacy palette on the two HQ plinths and the exhaust module.
                half bevel=step(.18,n.y)*(1-step(.97,n.y));
                lit=metal*(.22+.54*saturate(n.y))*(.44+.56*shadow)*stain;
                if(q.y>5.8)lit*=metal.r>metal.g?half3(.73,.49,.45):half3(.59,.82,.52);
                lit+=half3(1,.91,.77)*bevel*diff*diff*.57*stain+spec*shadow*.22;
                if(metal.g>.8 && metal.r<.12 && q.y<5.8)lit+=half3(.01,.6,.95);
                return half4(lit+flare,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
