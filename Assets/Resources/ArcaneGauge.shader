Shader "Game/ArcaneGauge"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Health ("Health strip", Float) = 0
        _Fill ("Fill", Range(0,1)) = 0
        _Trail ("Delayed HP", Range(0,1)) = 0
        _Gain ("XP gain", Range(0,1)) = 1
        _LevelGlow ("Level glow", Range(0,1)) = 0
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
            CBUFFER_START(UnityPerMaterial)
                float _Health, _Fill, _Trail, _Gain, _LevelGlow;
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

            float mask(float d, float aa) { return 1 - smoothstep(-aa, aa, d); }

            half4 HealthStrip(float2 uv)
            {
                float2 p = (uv - .5) * float2(164, 22);
                float aa = max(.25, fwidth(p.y) * .55);
                float d = max(abs(p.x) - 80, abs(p.y) - 2.8);
                float x = p.x + 80;
                float3 red = lerp(float3(.73,.028,.10), float3(1,.24,.26), saturate(.5 + p.y/5.6));
                red += float3(.07,.13,.10) * exp2(-abs(p.y - 1.8) * 2);
                float3 inside = float3(.14,.075,.115);
                inside = lerp(inside, float3(1,.8,.24), mask(x - 160*_Trail, aa));
                inside = lerp(inside, red, mask(x - 160*_Fill, aa));
                float3 color = lerp(float3(.046,.022,.05), inside, mask(d, aa));
                return half4(color, mask(d - .8, aa));
            }

            half4 Badge(float2 uv)
            {
                float2 p = (uv - .5) * 82;
                // Blend the adjoining edges only at the six corners.
                float2 q = abs(p);
                float a = q.x;
                float tip = max(0, 4 - q.x);
                float b = dot(q, float2(.5,.8660254)) + tip*tip/16;
                float corner = max(0, 4 - abs(a-b));
                float d = max(a,b) + corner*corner/16 - 33;
                float aa = max(.25, fwidth(d)*.55);
                float3 navy = lerp(float3(.012,.041,.124), float3(.016,.21,.31),
                                   saturate(.43 + .012*p.y + .18*sin(.12*p.x)));
                navy += float3(.015,.05,.08) * exp2(-abs(d+3)*.26);
                float3 c = navy;
                if (_Fill > 0)
                {
                    // A narrow white crest and a softer blue halo stay inside the frame.
                    float surface = lerp(-35,35,_Fill);
                    float wave = .52*sin(.19*p.x + 2*_Time.y) + .24*sin(.51*p.x - 3*_Time.y);
                    float depth = surface - p.y + wave;
                    float pulse = sin(PI*_Gain);
                    float3 water = lerp(float3(.035,.20,.79),float3(.12,.65,1),
                                        exp2(-max(0,depth)*.17));
                    water += float3(.04,.105,.12)*sin(.23*p.x + .16*p.y + _Time.y);
                    c = lerp(c,water,smoothstep(-.8,.8,depth));
                    float band = exp2(-abs(depth)*.39) * (1+.35*pulse);
                    float shine = exp2(-depth*depth*.64);
                    c += float3(.41,.68,1)*band + float3(.95,.98,1)*shine;
                }

                float glint = saturate(.58 + .36*sin(.136*p.x+.081*p.y) + .12*cos(.31*p.y));
                float3 gold = lerp(float3(.78,.47,.16),float3(1,.955,.67),glint);
                gold += float3(.24,.21,.16)*exp2(-abs(d+.62)*2);
                gold += float3(.42,.42,.36)*_LevelGlow;
                float3 edge = float3(.07,.036,.025);
                c = lerp(c,edge,mask(-d-2.35,aa));
                c = lerp(c,gold,mask(-d-1.85,aa));
                c = lerp(c,edge,mask(-d,aa));
                float bloom = _LevelGlow*exp2(-abs(d)*.55);
                c += float3(.95,.72,.29)*bloom;
                return half4(c,max(mask(d-.77,aa),bloom));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 paint;
                if (_Health > .5) paint = HealthStrip(i.uv);
                else paint = Badge(i.uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint.rgb = SRGBToLinear(paint.rgb);
                #endif
                return paint * i.color;
            }
            ENDHLSL
        }
    }
}
