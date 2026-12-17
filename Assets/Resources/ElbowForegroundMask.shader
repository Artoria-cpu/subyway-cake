Shader "Rush Hour/Elbow Foreground Mask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-3" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0
            Cull Back
            ZTest Always
            ZWrite Off
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 vertex : POSITION) : SV_POSITION { return TransformObjectToHClip(vertex); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
