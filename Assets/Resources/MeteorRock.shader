Shader "Game/MeteorRock"
{
    Properties
    {
        [MainTexture] _BaseMap("Crust", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Scale("Local projection", Float) = 1
        _Heat("Ember intensity", Range(0,8)) = 2.5
        _Core("Exposed core", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Scale, _Heat, _Core;
            CBUFFER_END
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL)
            {
                Varyings o;
                o.position = TransformObjectToHClip(p);
                o.world = TransformObjectToWorld(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.local = p;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Project in uncut object space so texture features survive mesh splitting.
                float3 p = i.local * _Scale + float3(.63, .69, .5);
                float3 w = pow(abs(i.local) + .001, 5);
                w /= max(1e-12, w.x + w.y + w.z);
                half3 crust = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.zy).rgb * w.x
                            + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xz).rgb * w.y
                            + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p.xy).rgb * w.z;
                float3 q = i.local * (_Scale * 2);
                float3 radial = TransformObjectToWorldDir(q, false);
                float3 n = normalize(i.normal + radial * 1.7);
                float facing = saturate(dot(n, GetWorldSpaceNormalizeViewDir(i.world)));
                float rim = 1 - smoothstep(.04,.48,facing);
                float grain = saturate(dot(crust, float3(.3,.6,.1)) * 5);
                if (_Core > .5)
                {
                    float band = length(q) + grain*.12;
                    float3 core = lerp(float3(2.4,.62,.06), _BaseColor.rgb*1.5, smoothstep(.54,.77,band));
                    return half4(core * (.82 + .18 * grain),1);
                }
                float facet = dot(n,normalize(float3(-.65,.38,-.7)));
                float light = .23 + .36*step(.06,facet) + .41*step(.54,facet);
                float3 shell = float3(.019,.012,.031) * (.32+grain*2.2) * light;
                float crack = smoothstep(.024,.12,crust.r-max(crust.b,crust.g));
                float flicker = sin(19*q.x + q.z*7 + _Time.y*1.7) * .052;
                float breakup = sin(33*q.x+q.y*5+sin(q.z*17))*.10 + flicker;
                float temp = .19-q.y + breakup + .27*(grain-.45) + .105*rim;
                float molten = smoothstep(.22,.27,temp);
                float3 fire = lerp(float3(.37,.012,.002),float3(1,.15,.003),smoothstep(.27,.68,temp));
                fire = lerp(fire,float3(1,.50,.021),smoothstep(.69,.75,temp));
                fire = lerp(fire,float3(1,.91,.51),smoothstep(.88,1.03,temp));
                float3 glow = float3(1,.064,.004)*(crack*.85+rim*rim*.49+smoothstep(.025,.35,temp)*.125);
                return half4(shell * _BaseColor.rgb + (molten*fire + glow)*(_Heat*.66),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
