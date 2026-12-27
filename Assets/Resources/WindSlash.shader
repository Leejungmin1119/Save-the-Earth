Shader "Game/WindSlash"
{
    Properties
    {
        _Age ("Normalized age", Range(0,1)) = 0
        _Opacity ("Opacity", Range(0,1)) = .76
        _Distortion ("Distortion in pixels", Float) = 6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Age, _Opacity, _Distortion;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv * 2 - 1;
                return o;
            }

            float Ribbon(float y, float width)
            {
                float d = y / max(width, .5 * fwidth(y));
                return exp2(-d*d);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float x = i.uv.x;
                float t = _Age;
                float fade = (1-t) * (1-t);
                float spread = 1 - fade;
                float taper = saturate(1 - x*x);
                float y = i.uv.y - .055 * taper * (x + .4) * spread;
                float edge = smoothstep(0, .65, taper);
                float wake = .21 + .54 * spread;
                float core = Ribbon(y, taper * (.036 + .035 * t));
                float upper = Ribbon(y - wake * taper * (1 - .42*x), .032 * taper) * saturate(.85 + x);
                float lower = Ribbon(y + wake * taper * (.76 + .38*x), .025 * taper) * saturate(.65 - x);
                float air = Ribbon(y, .19 + .16 * spread);
                float light = saturate(core + .72 * (upper + lower) + .12 * air);
                float alpha = light * edge * fade * _Opacity;
                if (_Distortion <= 0) return half4(1,1,1,alpha);

                // The gradient points across the stroke, including diagonal cuts.
                float2 across = normalize(float2(ddx(i.uv.y), ddy(i.uv.y)));
                float2 uv = GetNormalizedScreenSpaceUV(i.position);
                float bend = sin(y * 7) * air * edge * fade;
                float2 offset = across * bend * _Distortion / _ScaledScreenParams.xy;
                half3 scene = SampleSceneColor(uv + offset);
                float mask = saturate(air * 1.7) * fade * edge;
                float coverage = max(alpha, mask);
                return half4(lerp(scene, half3(1,1,1), alpha / max(.0001, coverage)), coverage);
            }
            ENDHLSL
        }
    }
}
