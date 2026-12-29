Shader "Stage/FireMeteor"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Mode ("Icon Flight Blast Landing", Float) = 0
        _Age ("Progress", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mode, _Age;
            CBUFFER_END
            struct Interpolator { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Interpolator vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Interpolator o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 p)
            {
                float2 a = floor(p), b = frac(p);
                b = b*b*(3-2*b);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),
                            lerp(hash(a+float2(0,1)),hash(a+1),b.x), b.y);
            }
            float heat(float2 p)
            {
                return .56*noise(p)+.29*noise(p*2.17)+.15*noise(p*5.13);
            }
            half3 fire(float x)
            {
                return lerp(lerp(float3(.72,.023,.003),float3(1,.39,.012),saturate(x*1.8)),
                    float3(1,1,.79),smoothstep(.48,1,x));
            }
            half4 frag(Interpolator i) : SV_Target
            {
                float2 p = (i.uv-.5)*2;
                float r = length(p);
                float t = _Age;
                if (_Mode > 2.5)
                {
                    float rim = exp(-80*abs(r-.94));
                    float pulse = exp(-35*abs(r-.94*(1-t)));
                    return half4(1,.165+.58*rim,.018, saturate(rim + .48*pulse + .27*saturate(1-r)));
                }
                if (_Mode > 1.5)
                {
                    float expansion = 1-pow(1-t,4);
                    float ring = exp(-63*abs(r-(.08+.79*expansion)));
                    float2 uv = p/(.15+expansion);
                    float n = heat(uv*6 + float2(0,-t*4));
                    float flame = saturate((.59-length(uv)+n*.56-t*.4)*3.3);
                    float angle = atan2(p.y,p.x+.00001);
                    float rays = pow(saturate(sin(angle*47 + 9*sin(angle*8))),14);
                    float sparks = rays*saturate(1-abs(r-expansion*.74)*6);
                    float flash = saturate(1-t*5);
                    float opacity = saturate(flame+ring+sparks+flash*(1-r))*(1-smoothstep(.45,1,t));
                    float energy = flame*n + flash + ring + sparks + saturate(.38-r)*1.9;
                    return half4(fire(energy), opacity*(1-smoothstep(.87,1,r)));
                }
                bool icon = _Mode < .5;
                if (icon) p = float2(p.x-p.y,p.x+p.y)*.56 + float2(0,.23);
                p *= 4;
                float radius = length(p);
                float2 wind = float2(p.x*2,p.y-_Time.y*5);
                float n = heat(wind);
                float trail = length(float2(p.x,min(0,p.y))) + max(0,p.y)*.30;
                float strength = saturate((.91 + n*.94 - trail)*2.6);
                float rim = exp(-5*abs(radius-1));
                float opacity = saturate(strength + rim*.75) * (1-smoothstep(2.6,3.96,p.y));
                half3 col = fire(.18+strength*(n+.16)+rim*.54);
                if (icon && radius < .93)
                {
                    col = lerp(float3(.075,.024,.045),fire(.94),smoothstep(.48,.98,radius-.28*p.y));
                    opacity = 1;
                }
                return half4(col,opacity*(1-smoothstep(.88,1,r)));
            }
            ENDHLSL
        }
    }
}
