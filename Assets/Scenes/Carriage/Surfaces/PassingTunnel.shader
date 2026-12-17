Shader "Rush Hour/Passing Tunnel Window"
{
    Properties
    {
        [NoScaleOffset] _Wall ("Tunnel Wall", 2D) = "black" {}
        _Speed ("Train Speed (m/s)", Range(0, 16)) = 7.2
        _Exposure ("Tunnel Exposure", Range(0, 4)) = 1.65
        [HideInInspector] _Station ("Travel, platform reveal, braking", Vector) = (0,0,0,0)
        [HideInInspector] _DepthWrite ("Depth write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Passing tunnel"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_DepthWrite]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #define _SCREENSPACEREFLECTIONS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Wall);
            SAMPLER(sampler_Wall);
            CBUFFER_START(UnityPerMaterial)
                float _Speed;
                half _Exposure;
                float4 _Station;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 ray = -GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Both panes and door windows look into the same trackside coordinates.
                float2 slope = ray.xy / max(abs(ray.z), 0.08);
                float side = sign(ray.z);
                float wallZ = side > 0 ? 4.4 : -5.2;
                float postZ = side > 0 ? 1.95 : -2.75;
                float2 wall = input.positionWS.xy + slope * abs(wallZ - input.positionWS.z);
                float2 post = input.positionWS.xy + slope * abs(postZ - input.positionWS.z);
                // The tunnel floor is below the carriage floor. Stagger the two sides of the track.
                float travel = lerp(_Time.y * _Speed, _Station.x, _Station.z) + (side > 0 ? 4.0 : 17.0);
                float2 wallUV = float2(side * (wall.x + travel) / 34.0, (wall.y + 0.62) / 3.7);
                half3 outside = SAMPLE_TEXTURE2D(_Wall, sampler_Wall, wallUV).rgb * _Exposure;

                // Steel columns sit closer to the window and cross the sightline first.
                float postSlot = (post.x + travel) / 6.8;
                float columnX = (frac(postSlot + 0.5) - 0.5) * 6.8;
                float edge = max(fwidth(post.x), 0.022);
                float column = 1.0 - smoothstep(0.105 - edge, 0.105 + edge, abs(columnX));
                float flange = 1.0 - smoothstep(0.009, 0.009 + edge, abs(columnX + 0.071));
                half3 steel = half3(0.007, 0.010, 0.012) + flange * half3(0.022, 0.025, 0.024);
                outside = lerp(outside, steel, column);

                half3 normal = normalize(input.normalWS);
                half cosine = saturate(dot(-ray, normal));
                half reflection = 0.055h + 0.72h * pow(1.0h - cosine, 5.0h);
                half3 cabin = GlossyEnvironmentReflection(reflect(ray, normal), input.positionWS,
                    0.10h, 1.0h, GetNormalizedScreenSpaceUV(input.positionCS));
                // During arrival the real platform replaces the tunnel behind the glass.
                half3 tunnel = lerp(outside * half3(0.90, 0.96, 1.0), cabin, reflection);
                return half4(lerp(tunnel, cabin, _Station.y), lerp(1.0h, reflection + .06h, _Station.y));
            }
            ENDHLSL
        }
    }
}
