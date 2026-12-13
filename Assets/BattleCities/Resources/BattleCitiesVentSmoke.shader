Shader "BattleCities/VentSmoke"
{
    Properties { _LightLevel ("Light level", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _LightLevel;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = 2.0 * v.texcoord.xy - 1.0;
                o.color = v.color;
                return o;
            }

            float smokeHash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float mistNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(smokeHash(i), smokeHash(i + float2(1, 0)), f.x),
                            lerp(smokeHash(i + float2(0, 1)), smokeHash(i + 1.0), f.x), f.y);
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float2 drift = _Time.y * float2(.39, -.91);
                float rolling = mistNoise(p * 2.2 + drift);
                float detail = mistNoise(p * 4.8 - 1.4 * drift + rolling);
                float mist = rolling * .68 + detail * .32;
                float radius = length(p) + (.5 - mist) * .48;
                float alpha = (1.0 - smoothstep(.08, .94, radius)) * (.56 + .44 * mist);
                fixed3 ash = lerp(float3(.205,.23,.26), float3(.70,.73,.75), saturate(mist + .26 * p.y));
                return fixed4(ash * _LightLevel, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
