Shader "Highland Coasts/Calibration Video Multiply"
{
    Properties
    {
        [PerRendererData] _MainTex ("Video", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend DstColor OneMinusSrcAlpha, Zero One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            Varyings vert(Vertex input)
            {
                Varyings result;
                result.position = UnityObjectToClipPos(input.position);
                result.uv = input.uv;
                result.color = input.color;
                return result;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed3 video = tex2D(_MainTex, input.uv).rgb;
                return fixed4(video * input.color.rgb * input.color.a, input.color.a);
            }
            ENDCG
        }
    }
}
