Shader "Subway/Laminated platform glass"
{
    Properties
    {
        _Station ("Opposite platform", Cube) = "" {}
        _Cabin ("Carriage interior", Cube) = "" {}
        _Wear ("Smears and scratches", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Station);
            SAMPLER(sampler_Station);
            TEXTURECUBE(_Cabin);
            SAMPLER(sampler_Cabin);
            TEXTURE2D(_Wear);
            SAMPLER(sampler_Wear);

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 surface : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };
            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.surface = TransformObjectToWorld(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.clip = TransformWorldToHClip(o.surface);
                o.uv = uv * .54;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(i.surface - _WorldSpaceCameraPos);
                float3 n = normalize(i.normal);
                float3 ray = reflect(view, n);
                half4 wear = SAMPLE_TEXTURE2D(_Wear, sampler_Wear, i.uv);
                half dirt = saturate((.89h - wear.r) * 6.h);
                // The thin back sheet gives the platform tubes a second, fainter image.
                float3 d = float3(ray.x * 1.31 + .055, ray.y * 1.21 + .081, ray.z);
                half3 front = SAMPLE_TEXTURECUBE_LOD(_Cabin,sampler_Cabin,d,dirt*1.4).rgb;
                half3 back = SAMPLE_TEXTURECUBE_LOD(_Cabin,sampler_Cabin,d+float3(.003,.012,0),1.3).rgb;
                float3 farWall = float3(view.x*3.65+1.53,view.y*2.15,view.z);
                half3 interior = SAMPLE_TEXTURECUBE_LOD(_Cabin,sampler_Cabin,farWall,.35 + dirt).rgb;
                half3 tubes = SAMPLE_TEXTURECUBE_LOD(_Station,sampler_Station,d,.5).rgb;
                half3 reflected = .88h*front + .12h*back + .28h*interior + .095h*tubes;
                half value = dot(reflected,half3(.2126,.7152,.0722));
                half grazing = 1.h - saturate(dot(-view,n));
                half3 tint = half3(.009,.0115,.012) + dirt * .012h + .014h * grazing;
                half3 light = lerp(value.xxx,reflected,.24h) * (.17h + .34h*grazing) / (1 + .44h*value);
                // Stay opaque until the cut behind the moving car doors is complete.
                return half4(tint + light,1);
            }
            ENDHLSL
        }
    }
}
