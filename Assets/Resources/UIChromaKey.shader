Shader "G4G/UIChromaKey"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _KeyColor ("Key Color", Color) = (0,0,0,1)
        _KeyThreshold ("Key Threshold", Range(0,1)) = 0.08
        _KeySoftness ("Key Softness", Range(0.001,1)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UIChromaKey"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _KeyColor;
            float _KeyThreshold;
            float _KeySoftness;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord);

                // Pixels close to the key colour (black by default) become transparent,
                // so a video that lost its alpha on import still composites cleanly.
                float dist = distance(tex.rgb, _KeyColor.rgb);
                float keyed = smoothstep(_KeyThreshold, _KeyThreshold + _KeySoftness, dist);

                fixed4 col = tex * i.color;
                col.a *= keyed;
                return col;
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
}
