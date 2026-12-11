Shader "Hidden/57Studios/Tests/SnowCutout"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 position = TransformObjectToWorld(input.positionOS.xyz);
            position.y += 0.8;
            output.positionCS = TransformWorldToHClip(position);
            output.uv = input.uv;
            return output;
        }
        half4 Frag(Varyings input) : SV_Target
        {
            clip(input.uv.x - 0.5);
            return half4(0.8, 0.10, 0.04, 1);
        }
        half4 Normals(Varyings input) : SV_Target
        {
            clip(input.uv.x - 0.5);
            return half4(0, 1, 0, 1);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            ENDHLSL
        }
    }
}
