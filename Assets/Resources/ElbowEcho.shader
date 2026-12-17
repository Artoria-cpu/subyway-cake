Shader "Rush Hour/Elbow Echo"
{
    Properties
    {
        _Tint ("Fill", Color) = (0.55,0.84,0.91,1)
        _Fade ("Fade", Range(0,1)) = 1
        [HideInInspector] _ReadMask ("Read mask", Float) = 3
        [HideInInspector] _WriteMask ("Write mask", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-2" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 0 ReadMask [_ReadMask] WriteMask [_WriteMask] Comp Equal Pass Invert }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Fade;
                float _WriteMask;
            CBUFFER_END
            float4 Vert(float3 vertex : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(vertex);
            }
            half4 Frag(float4 pixel : SV_POSITION) : SV_Target
            {
                // Only the trailing echo gets print dots. Keep the leading edge solid.
                float2 grid = float2(pixel.x+pixel.y, pixel.x-pixel.y) / max(6., _ScreenParams.y / 124.);
                float dotMask = 1-smoothstep(.18,.34,length(frac(grid)-.5));
                half shade = _WriteMask == 2 ? 1 - .52 * dotMask : 1;
                return half4(_Tint.rgb * shade, _Fade);
            }
            ENDHLSL
        }
    }
}
