// 57Studios Deformable Snow - exclusion mask override material.
// Renders a flat white silhouette into the layer's R8 mask so the composite can leave those
// pixels alone. Used for characters, props and anything else that must not be painted snow.

Shader "Hidden/57Studios/DeformableSnowSolid"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        Pass
        {
            Name "Exclusion"

            ZWrite Off
            ZTest Always
            Cull Back
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            float EyeDepth(float rawDepth)
            {
                return unity_OrthoParams.w > 0.5
                    ? LinearDepthToEyeDepth(rawDepth)
                    : LinearEyeDepth(rawDepth, _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                // The override also draws hidden geometry and alpha-clipped holes. Only keep
                // pixels where this silhouette matches the surface recorded by the camera.
                float sceneDepth = EyeDepth(SampleSceneDepth(uv));
                float objectDepth = EyeDepth(input.positionCS.z);
                clip(0.005 - abs(sceneDepth - objectDepth));
                return 1.0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
