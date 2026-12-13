// Shows only the dark line art of a movement video, so the paper panel behind it stays visible.
// The videos have their own paper baked in; anything brighter than "Paper Level" becomes transparent.
Shader "Highland Coasts/Calibration Video Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Video", 2D) = "white" {}
        _Ink ("Ink Color", Color) = (0.11, 0.075, 0.035, 1)
        _InkLevel ("Ink Level (this dark = solid line)", Range(0, 1)) = 0.2
        _PaperLevel ("Paper Level (this bright = hidden)", Range(0, 1)) = 0.46

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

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
            fixed4 _Ink;
            float _InkLevel, _PaperLevel;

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
                float3 video = tex2D(_MainTex, input.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                video = LinearToGammaSpace(video);
                #endif
                float brightness = dot(video, float3(0.299, 0.587, 0.114));
                float ink = saturate((_PaperLevel - brightness) / max(_PaperLevel - _InkLevel, 0.001));
                return fixed4(_Ink.rgb, _Ink.a * ink * input.color.a);
            }
            ENDCG
        }
    }
}
