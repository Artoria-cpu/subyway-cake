Shader "Man, Don't Push!/Commuter Face"
{
    Properties
    {
        [PerRendererData] _MainTex ("Expression", 2D) = "white" {}
        [PerRendererData] _Fit ("Scale and centre", Vector) = (1,1,.5,.5)
        [PerRendererData] _UseFaceUV ("Use fitted portrait UVs", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Fit;
                float _UseFaceUV;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 face : TEXCOORD0;
            };

            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex);
                // Player UVs fit the brow, cheekbones and lip line separately.
                // Commuters still use the oval head projection.
                float2 projected = vertex.xy * float2(1, 1.343) * _Fit.xy + _Fit.zw;
                // The Blender portrait carries a soft cheek and chin mask.
                float shade = _UseFaceUV > .5 ? 1 - color.r : 0;
                o.face = float4(_UseFaceUV > .5 ? uv : projected, vertex.z, shade);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(-.15 - i.face.z);
                float2 uv = i.face.xy;
                // Sample the original monochrome JPEG as an ink mask. The
                // margins stay clear even where the head wraps under the chin.
                half gray = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, clamp(uv, .067, .945)).r;
                half ink = saturate((.95h - gray) * 1.5h);
                return half4(.008h, .004h, .004h, lerp(i.face.w, 1.0h, ink));
            }
            ENDHLSL
        }
    }
}
