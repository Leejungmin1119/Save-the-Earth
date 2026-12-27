Shader "Game/TwilightTower"
{
    Properties
    {
        [MainTexture] _BaseMap("Windows", 2D) = "white" {}
        _Tint("Glass", Color) = (1,1,1,1)
        _Density("Floors per unit",Float) = .36
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Density;
            CBUFFER_END
            struct Data { float4 pos:SV_POSITION; float3 local:TEXCOORD0; float3 normal:TEXCOORD1; float3 size:TEXCOORD2; };
            Data Vert(float3 p:POSITION, float3 n:NORMAL)
            {
                Data o;
                o.pos=TransformObjectToHClip(p);
                o.local=p;
                o.normal=n;
                o.size=float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                              length(TransformObjectToWorldDir(float3(0,1,0),false)),
                              length(TransformObjectToWorldDir(float3(0,0,1),false)));
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                float3 p=i.local;
                float3 n=abs(i.normal);
                float2 coord=n.x>.99?p.zy:p.xy;
                float2 size=n.x>.99?i.size.zy:i.size.xy;
                float2 local=(coord+.5)*size;
                float2 uv=local*_Density/8;
                float3 glass=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                float height=saturate(p.y+.5);
                float edge=min(.5-abs(coord.x),.5);
                float roof=(.5-p.y)*size.y;
                float3 color=glass*_Tint.rgb*(.43+.54*height)*(.65+.35*n.z);
                color+=float3(.018,.012,.048)*height*height;
                float trim=min(edge*size.x,roof);
                if(trim<.28)color=float3(.009,.008,.023);
                float highlight=1-smoothstep(.015,.07+fwidth(trim),trim);
                color=lerp(color,float3(.34,.072,.036)*(.25+.75*height),highlight*.66);
                if(abs(dot(abs(p),n)-.5)>.0002 || n.y>.99 || max(n.x,n.z)<.9999)
                {
                    float stripes=frac(dot(p*i.size,float3(.18,.19,.12)));
                    color=lerp(float3(.082,.038,.047),float3(.24,.094,.051),step(.88,stripes));
                }
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
