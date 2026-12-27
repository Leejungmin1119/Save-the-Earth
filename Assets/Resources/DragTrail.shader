Shader "Game/DragTrail"
{
    Properties
    {
        _Core ("Ivory", Color) = (1,.994,.94,1)
        _Glow ("Gold", Color) = (1,.72,.31,1)
        _Fade ("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+120" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Core, _Glow;
                float _Fade;
            CBUFFER_END
            struct Data { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Data Vert(float3 position:POSITION, float2 uv:TEXCOORD0)
            {
                Data o;
                o.position=TransformObjectToHClip(position);
                o.uv=uv;
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                float x=saturate(i.uv.x);
                float y=abs(i.uv.y*2-1);
                float taper=pow(saturate(x*3.2),.7)*(1-smoothstep(.95,1,x));
                float radius=taper*(.113+.045*x);
                float aa=max(.009,.6*fwidth(y));
                float core=(1-smoothstep(radius-aa,radius+aa,y))*_Core.a;
                float aura=(.65*exp2(-y*y*17)+.25*exp2(-y*y*6))*_Glow.a;
                aura*=smoothstep(0,.10,x)*(1-smoothstep(.975,1,x));
                float tip=exp2(-abs(x-.965)*75-y*y*5);
                float3 rgb=_Core.rgb*core*2.65+_Glow.rgb*(aura+.48*tip);
                return half4(rgb*_Fade,saturate(core+.28*aura)*_Fade);
            }
            ENDHLSL
        }
    }
}
