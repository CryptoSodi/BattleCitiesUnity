Shader "Battle Cities/Test/Night Express"
{
    Properties
    {
        _Pass("Signal phase, warning, direction, head",Vector)=(0,0,0,0)
        _Atlas("Market details",2D)="white"{}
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pass;
            CBUFFER_END
            struct V {float4 positionOS:POSITION;half3 normalOS:NORMAL;half4 color:COLOR;float2 detail:TEXCOORD0;};
            struct F {float4 pos:SV_POSITION;float3 local:TEXCOORD0;half3 n:TEXCOORD1;half4 paint:COLOR;float2 info:TEXCOORD2;};
            F Vert(V i)
            {
                F o;
                float3 world=TransformObjectToWorld(i.positionOS.xyz);
                o.pos=TransformWorldToHClip(world);
                o.local=i.positionOS.xyz;
                o.n=TransformObjectToWorldNormal(i.normalOS);
                o.paint=half4(SRGBToLinear(i.color.rgb),1);
                o.info=float2(i.detail.x,world.x);
                return o;
            }
            half4 Frag(F i):SV_Target
            {
                half tag=round(i.info.x);
                float2 p=float2(i.local.x,-i.local.z);
                half3 col=i.paint.rgb;
                float t=_Pass.x;
                float warning=_Pass.y;
                float active=abs(_Pass.z);
                float flash=.5+.5*sin(t*12.566);
                if(_Pass.w>90)
                {
                    // The side walls are tunnel mouths. Clip the entire train
                    // to the playfield, including on wide displays.
                    clip(6.5-abs(i.info.y-6.5));
                }
                if(tag==3)
                {
                    clip(warning-.5);
                    float q=abs(frac(p.x*1.57*_Pass.z-t*2.4+abs(p.y)*1.72)-.5);
                    half arrow=1-smoothstep(.085,.129,q);
                    return half4(lerp(half3(.235,.002,.008),half3(2,.65,.03),arrow)*(.64+.58*flash),1);
                }
                if(tag==4)
                {
                    float2 lens=(abs(p-float2(0,.345))-float2(6.606,.16))/.122;
                    float l=length(lens);
                    float pulse=active*lerp(flash,1-flash,step(.345,p.y));
                    half3 led=half3(1.15,.005,.009)*(.59+2*pulse)*saturate(1.4-l);
                    led+=half3(1.4,.66,.17)*saturate(1-2*l)*(.32+pulse);
                    return half4(led,1);
                }
                if(tag==2)
                {
                    float stripe=frac(p.x*4.11+p.y*3.79);
                    col=lerp(half3(.015,.016,.033),half3(1,.57,.021),smoothstep(.47,.52,stripe));
                    col*=.76+smoothstep(.353,.382,abs(p.y))*.53;
                    col+=half3(.62,.025,.012)*active*(.14+.86*flash);
                    return half4(col,1);
                }
                if(tag==1)return half4(col*2.13,1);
                if(tag==5)
                {
                    float s=frac((p.x+.31*p.y)*7.1);
                    col=lerp(half3(.013,.04,.131),half3(.018,.572,1),saturate(1.04-abs(p.y)*4.36));
                    return half4(col+half3(.51,1,1.5)*smoothstep(.76,.93,s),1);
                }
                if(tag==6)
                {
                    // Use the same vent housings and fans as the neon rooftops.
                    float dx=abs(abs(p.x)-step(.85,abs(p.x))*1.521);
                    float2 uv=float2(dx-.236,p.y);
                    float2 texel=float2(510,574)+uv*204;
                    half3 fan=SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,float2(texel.x,1253-texel.y)/1254).rgb;
                    return half4(fan*half3(.81,1,1.56),1);
                }
                half3 n=normalize(i.n);
                half light=saturate(dot(n,half3(-.35,.81,.46)));
                half edge=pow(saturate(dot(n,half3(-.53,.79,.30))),24);
                half rim=saturate(1-abs(n.y));
                col=col*(.32+.94*light)+half3(.51,.59,.82)*edge;
                col+=rim*lerp(half3(.068,.002,.089),half3(.004,.133,.25),saturate(n.x*.5+.5));
                if(_Pass.w<90)
                {
                    float y=abs(p.y);
                    float gloss=smoothstep(.221,.239,y)*(1-smoothstep(.244,.257,y));
                    col*=.86+.14*sin(77*p.x+4*sin(13*p.y));
                    col+=half3(.72,.68,.93)*gloss;
                    col+=half3(.075,.002,.009)*active*flash;
                    float gap=abs(p.x-_Pass.w);
                    col+=half3(.16,.33,.5)*saturate(1-gap*1.46)*step(-14.0,_Pass.w);
                }
                else
                {
                    float x=abs(p.x);
                    float y=abs(p.y);
                    float glint=smoothstep(.86,1,cos(p.x*14+1.7*i.info.y+2.2*y));
                    col+=half3(.15,.13,.12)*glint;
                    col+=half3(0,.31,.49)*saturate(1-18*abs(y-.319));
                    if(x<.72 && x>.48 && y<.185)
                        col*=lerp(.052,.96,step(.47,frac((p.x-p.y*.64)*13.6)));
                }
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
