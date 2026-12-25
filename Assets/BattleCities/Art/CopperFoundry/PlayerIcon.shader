Shader "Battle Cities/Test/Foundry Player Icon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Tank", 2D) = "white" {}
        _Paint ("Player colour (sRGB)", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Paint;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half4 texel = tex2D(_MainTex, i.uv);
                half3 rgb = texel.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(rgb);
                #endif
                // The player icon has gold armour and neutral tracks, hatch and gun bore.
                // Preserve the neutral detail, painted shadows and specular highlights.
                half mask = smoothstep(.025h, .16h, rgb.r - rgb.b);
                half shade = saturate((rgb.r - rgb.b) * 1.08h);
                half3 paint = _Paint.rgb * shade + rgb.b;
                rgb = lerp(rgb, saturate(paint), mask);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                return half4(rgb, texel.a) * i.color;
            }
            ENDCG
        }
    }
}
