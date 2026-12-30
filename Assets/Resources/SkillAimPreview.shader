Shader "Game/SkillAimPreview"
{
    Properties
    {
        _Magic ("Magic Circle", Float) = 0
        _Charge ("Gravity charge", Range(0,1)) = 0
        _Burst ("Shockwave", Range(0,1)) = 0
    }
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
                float _Charge, _Burst;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 p : TEXCOORD0;
                float3 radial : TEXCOORD1;
                float3 eye : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.p = (uv * 2 - 1) * 1.04;
                o.radial = position;
                o.eye = GetWorldSpaceViewDir(TransformObjectToWorld(position));
                return o;
            }

            float stroke(float d, float width)
            {
                float aa = max(.0005, fwidth(d));
                return 1 - smoothstep(width, width + aa, abs(d));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Magic < -.5)
                {
                    float3 n = normalize(i.radial);
                    float edge = pow(1 - saturate(abs(dot(n, normalize(i.eye)))), 4);
                    float angle = atan2(n.z, n.x + .00001) + _Time.y * .8;
                    float latitude = stroke(n.y, .006);
                    float meridian = stroke(sin(2 * angle), .012);
                    if (_Magic < -1.5)
                    {
                        float arc = atan2(n.z, n.x + .00001) + _Charge * 1.6;
                        float swirl = pow(saturate(.5 + .5 * cos(4 * arc + n.y * 9)), 10);
                        if (_Burst > 0)
                        {
                            float spark = pow(saturate(.5 + .5 * cos(38 * arc + n.y * 24)), 12);
                            float shine = edge + swirl * .24 + spark * .32;
                            float3 light = lerp(float3(.46,.12,1),float3(1.3,1.1,1.6),saturate(shine + .6 - _Burst));
                            return half4(light, saturate(.055 + shine) * (1 - smoothstep(.25,1,_Burst)));
                        }
                        float density = _Charge * _Charge;
                        float3 field = lerp(float3(.38,.17,.95),float3(.065,.003,.18),density);
                        field += float3(.65,.42,1) * (edge + swirl * .55);
                        return half4(field, saturate(.025 + density * .47 + (.18 + .55 * _Charge) * (edge + swirl)));
                    }
                    float lines = max(latitude, meridian) * .65;
                    float3 color = lerp(float3(.29,.09,.86), float3(.75,.93,1), saturate(edge + lines));
                    return half4(color, saturate(.035 + edge * .68 + lines));
                }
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
