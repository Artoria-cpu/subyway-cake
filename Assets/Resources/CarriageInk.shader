Shader "Rush Hour/Carriage Ink"
{
    Properties { _Strength ("Ink coverage", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "InkPrint.hlsl"
            float _Strength;

            float ReadTone(float2 uv)
            {
                return PrintValue(SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).rgb);
            }

            // Keep one 45-degree screen steady as passengers move through the
            // light. Only dot size changes. A minimum pitch keeps dots distinct.
            float ShadowDots(float2 px, float shade)
            {
                float pitch = max(7., _ScreenParams.y / 96.);
                float2 cell = frac(float2(px.x + px.y, px.x - px.y) / pitch) - .5;
                float radius = lerp(-.10, .38, sqrt(shade));
                float aa = .84 / pitch;
                return 1 - smoothstep(radius - aa, radius + aa, length(cell));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv);
                float2 texel = _BlitTexture_TexelSize.xy*1.4;
                float v = PrintValue(source.rgb);
                float left = ReadTone(uv-float2(texel.x,0));
                float right = ReadTone(uv+float2(texel.x,0));
                float up = ReadTone(uv-float2(0,texel.y));
                float down = ReadTone(uv+float2(0,texel.y));
                float nearby = (left+right+up+down)*.25;
                // Draw at the dark side of a contour, leaving the thin bright
                // lettering on the station displays and floor arrows legible.
                float edge = smoothstep(.064,.152,max(max(left,right),max(up,down))-v);
                float tone = lerp(v,nearby,.61);
                float shade = 1 - smoothstep(.095,.394,tone);
                float dots = ShadowDots(i.positionCS.xy,shade);
                float2 p = i.positionCS.xy / max(1.,_ScreenParams.y / 1050.);
                float ink = InkStrokes(tone,p,nearby*1.15,edge,dots);
                float3 result = lerp(sqrt(max(source.rgb,0)), sqrt(ink).xxx, _Strength);
                // Darken the colour under the linework. In the deepest values
                // merge dots into the base shadow so folds still read.
                float density = saturate(_Strength / .16) * (1 - _Strength);
                float shadowInk = .06 * shade + .28 * dots * smoothstep(.094,.232,tone);
                result = lerp(result, min(result, .025), density * shadowInk);
                return half4(result*result, source.a);
            }
            ENDHLSL
        }
    }
}
