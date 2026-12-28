Shader "Game/TelekinesisOutline"
{
    Properties
    {
        _Color ("Outline", Color) = (0.05, 0.55, 1, 1)
        _Center ("Mesh Center", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Center;
            CBUFFER_END

            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                float4 clip = TransformObjectToHClip(position);
                float4 center = TransformObjectToHClip(_Center.xyz);
                float2 radial = (clip.xy * center.w - center.xy * clip.w) * _ScreenParams.xy;
                clip.xy += radial / max(length(radial), 0.0001) * 9.0 * clip.w / _ScreenParams.xy;
                return clip;
            }

            half4 Frag() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
