Shader "Game/SkillSlot"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Atlas ("Spells", 2D) = "black" {}
        _Icon ("Icon index", Float) = 0
        _Tier ("Frame tier", Float) = 0
        _Remaining ("Cooldown", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
            CBUFFER_START(UnityPerMaterial)
                float _Icon, _Tier, _Remaining;
            CBUFFER_END

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                o.color = color;
                return o;
            }

            float3 frame(float2 uv, float edge)
            {
                float3 low = float3(.012,.015,.022), high = float3(.07,.08,.10);
                if (_Tier > 2.5) { low = float3(.78,.46,.10); high = float3(1,.96,.67); }
                else if (_Tier > 1.5) { low = float3(.45,.54,.69); high = float3(.99,1,1); }
                else if (_Tier > .5) { low = float3(.52,.21,.09); high = float3(.99,.65,.39); }
                float reflection = .48 + .32*cos(uv.x*8 + uv.y*5) + .2*uv.y;
                float bevel = exp2(-abs(edge-1.22)*2.4);
                return lerp(low, high, saturate(reflection + .31*bevel));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 q = abs(uv-.5);
                float edge = (.5 - q.x - q.y) * (80 * .707107);
                float aa = max(.22, .43*fwidth(edge));
                // Fit each drawing within the diamond without rotating the ink.
                float2 cell = float2(fmod(_Icon,2), _Icon < 2 ? 1 : 0);
                float2 center = float2(.5,.5);
                float scale = 1.26;
                if (_Icon < .5) center.x = .47;
                else if (_Icon < 1.5) { center.y = .535; scale = 1.42; }
                else if (_Icon < 2.5) scale = 1.16;
                else { center.y = .56; scale = 1.34; }
                float2 local = (uv-.5)*scale + center;
                float2 sampleUV = (cell + clamp(local,.012,.988))*.5;
                half3 art = SAMPLE_TEXTURE2D(_Atlas, sampler_Atlas, sampleUV).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    art = LinearToSRGB(art);
                #endif
                // No spell artwork assigned to the ultimate yet.
                if (_Icon > 3.5) art = lerp(float3(.02,.03,.06),float3(.04,.09,.16),saturate(edge/25));
                float3 metal = frame(uv, edge);
                if (_Tier < .5)
                {
                    art *= .37;
                }
                else if (_Remaining > 0)
                {
                    // Uncover the drawing from top to bottom without a luminous edge.
                    art *= lerp(.25,1,smoothstep(-.012,.012,uv.y-_Remaining));
                    metal *= .51;
                }
                float3 rim = float3(.018,.026,.054);
                float3 c = lerp(rim, metal, smoothstep(1-aa,1+aa,edge));
                c = lerp(c, art, smoothstep(2.45-aa,2.45+aa,edge));
                #ifndef UNITY_COLORSPACE_GAMMA
                    c = SRGBToLinear(saturate(c));
                #endif
                return half4(c,smoothstep(.45-aa,.45+aa,edge))*i.color;
            }
            ENDHLSL
        }
    }
}
