Shader "Mumi/Clothing Blood"
{
    Properties
    {
        _BaseMap ("Existing Blood Surface", 2D) = "white" {}
        _BaseColor ("Blood Tint", Color) = (1.3, 1.1, 1.0, 0.94)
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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;output.positionCS=TransformObjectToHClip(input.positionOS.xyz);output.uv=input.uv;return output;
            }
            float Ellipse(float2 p,float2 center,float2 radius)
            {return 1-smoothstep(.72,1,length((p-center)/radius));}
            half4 Frag(Varyings input):SV_Target
            {
                clip(min(min(input.uv.x,input.uv.y),min(1-input.uv.x,1-input.uv.y)));
                float2 p=input.uv-.5;
                float angle=atan2(p.y,p.x);
                float edge=.28+.024*sin(angle*7)+.013*sin(angle*13+1.5)+.012*sin(angle*23);
                float fibres=sin(p.x*320+sin(p.y*41))*sin(p.y*210)*.006;
                float alpha=1-smoothstep(edge-.045,edge+.012,length(p*float2(1,1.12))+fibres);
                alpha=max(alpha,Ellipse(p,float2(.05,-.19),float2(.034,.22))*.85);
                alpha=max(alpha,Ellipse(p,float2(-.13,-.21),float2(.022,.15))*.7);
                alpha=max(alpha,Ellipse(p,float2(-.29,.22),float2(.022,.031)));
                alpha=max(alpha,Ellipse(p,float2(.31,.12),float2(.016,.025)));
                alpha=max(alpha,Ellipse(p,float2(.24,.29),float2(.012,.02)));
                alpha=max(alpha,Ellipse(p,float2(-.23,-.28),float2(.015,.021))*.8);
                clip(alpha-.004);
                half3 surface=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                return half4(surface*_BaseColor.rgb,alpha*_BaseColor.a);
            }
            ENDHLSL
        }
    }
}
