Shader "Hidden/Mumi/InspectionOutline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _OutlineColor;
            float4 _MaskTexelSize;
            float _OutlineWidth;
            half Mask(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).r; }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half center = Mask(uv);
                half outside = 0;
                [unroll] for (int i = 0; i < 8; i++)
                {
                    float angle = i * .785398163;
                    float2 offset = float2(cos(angle), sin(angle)) * _MaskTexelSize.xy * _OutlineWidth;
                    outside = max(outside, Mask(uv + offset));
                    outside = max(outside, Mask(uv + offset * .5));
                }
                return half4(_OutlineColor.rgb, saturate(outside - center) * _OutlineColor.a);
            }
            ENDHLSL
        }
    }
}
