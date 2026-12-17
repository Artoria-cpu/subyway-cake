Shader "RushHour/CandleFlame"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Age;
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float t : TEXCOORD1; };

            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                o.t = _Age + GetObjectToWorldMatrix()._m03 * 7.8;
                return o;
            }

            half4 frag(Pixel i) : SV_Target
            {
                float2 p = i.uv - .5;
                float t = i.t;
                float drift = sin(t*6) + .5*sin(t*13.7);
                float h = (p.y+.096) * (4.3 + .32*sin(t*11.0));
                float x = p.x - .024 * drift * h*h;
                float width = .042 * (1.-.77*saturate(h)) * sqrt(saturate(1.-pow(abs(2.*h-1.),2.)));
                float flame = 1. - smoothstep(width-.004, width+.004, abs(x));
                float core = saturate(1.-abs(x)*32.) * saturate(1.-h);
                float r2 = dot(p,p);
                float aura = .62*exp(-r2*33.) + 2.4*exp(-r2*220.);
                half3 c = half3(1,.25,.038) * aura;
                c += (half3(9,3,.38) + half3(10,12,7)*core) * flame * step(0.,h)*step(h,1.);
                return half4(c,0);
            }
            ENDHLSL
        }
    }
}
