Shader "Stage/BlackHole"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Phase ("Growth", Range(0,1)) = 1
        _Flash ("Burst", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Phase, _Flash;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - .5) * 4;
                float r = length(p);
                float a = atan2(p.y, p.x + .00001);
                float edge = max(.006, fwidth(r));
                float time = _Phase * 1.25;
                float pulse = sin(4*a + r*13 + 5*time);
                float stream = pow(saturate(.5 + .5*cos(7*a + r*22 + time*9 + pulse)), 4);
                float halo = exp(-4.6*abs(r-1));
                float rim = exp(-abs(r-1)*min(75.,1/edge));
                float disk = 1-smoothstep(1-edge,1+edge,r);
                float3 violet = lerp(float3(.19,.09,.63),float3(.77,.38,1),.5+.5*pulse);
                float3 color = violet * halo * (.8 + stream + .35*_Phase);
                color = lerp(color,float3(.002,.001,.007),disk) + rim*float3(1.3,1.1,1.6);
                float alpha = saturate(disk+halo*(.8+stream)+rim);
                if (_Flash > 0)
                {
                    float ring = exp(-abs(r-1)*19);
                    float hot = exp(-_Flash*12);
                    float rays = pow(saturate(.5+.5*cos(a*37+sin(a*13)*3)), 8);
                    float flare = rays * exp(-r*1.7) * 3;
                    color = lerp(violet,float3(1.4,1.22,1.6),saturate(hot*2+ring+flare));
                    alpha = saturate(hot*disk + ring + halo*.6 + flare)*(1-smoothstep(.05,.65,_Flash));
                }
                return half4(color, alpha * (1-smoothstep(1.7,1.99,r)));
            }
            ENDHLSL
        }
    }
}
