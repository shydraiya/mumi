Shader "Mumi/Blood Stain"
{
    Properties
    {
        _BaseColor ("Blood Color", Color) = (0.22, 0.018, 0.012, 0.92)
        _Variation ("Surface Variation", Range(0, 0.5)) = 0.18
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Variation;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 18;
                half mottling = sin(p.x * 1.7 + sin(p.y * 2.1)) * sin(p.y * 1.3 + sin(p.x * 2.7));
                half brightness = 1 + mottling * _Variation;
                return half4(_BaseColor.rgb * brightness * input.color.rgb, _BaseColor.a * input.color.a);
            }
            ENDHLSL
        }
    }
}
