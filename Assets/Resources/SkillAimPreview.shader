Shader "Game/SkillAimPreview"
{
    Properties { _Magic ("Magic Circle", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Magic;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.p = (uv * 2 - 1) * 1.04;
                return o;
            }

            float stroke(float d, float width)
            {
                float aa = max(.0005, fwidth(d));
                return 1 - smoothstep(width, width + aa, abs(d));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.p);
                float lines = stroke(r - .99, .009);
                float glow = exp2(-50 * abs(r - .99));
                float3 tint = float3(.29, .16, .94);
                float3 ink = float3(.58, .82, 1);
                if (_Magic > .5)
                {
                    bool teleport = _Magic > 1.5;
                    tint = teleport ? float3(.002, .12, 1) : float3(1, .095, .008);
                    ink = teleport ? float3(.12, .78, 1) : float3(1, .75, .18);
                    float a = atan2(i.p.y, i.p.x + .000001) + _Time.y * .24;
                    float sector = 2.094395;
                    float angle = frac(a / sector + .5) * sector - sector * .5;
                    float d1 = r * cos(angle) - .4;
                    float d2 = r * cos(sector * .5 - abs(angle)) - .4;
                    lines += stroke(d1, .006) + stroke(d2, .006);
                    lines += stroke(r - .81, .006) + stroke(r - .39, .007);
                    lines += stroke(r - .92, .004) + stroke(r - .15, .007);
                    float2 tile = float2((frac(a * 12 / PI + .5) - .5) * .23, r - .865);
                    lines += stroke(abs(tile.x) + abs(tile.y) - .038, .005);
                    lines += stroke(sin(48 * a), .15) * step(.935, r) * step(r, .97);
                    glow += .4 * exp2(-40 * abs(r - .4));
                }
                float mask = 1 - smoothstep(1, 1.04, r);
                return half4(lerp(tint, ink, saturate(lines + glow * .5)),
                    mask * saturate(.17 + .78 * lines + .34 * glow));
            }
            ENDHLSL
        }
    }
}
