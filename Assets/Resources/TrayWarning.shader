Shader "Rush Hour/Tray Warning"
{
    Properties { _Warning ("Risk, pulse, danger", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Warning;
            CBUFFER_END

            struct Varyings { float4 clip : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(float3 vertex : POSITION)
            {
                // Keep the gauge upright as the player tilts the real tray.
                float3 center = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                center.xy += vertex.xy * 1.2;
                Varyings o;
                o.clip = mul(UNITY_MATRIX_P, float4(center, 1));
                o.p = vertex.xy * 2;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float risk = _Warning.x, pulse = _Warning.y, danger = _Warning.z;
                float ratio = .2 + .8 * risk;
                float2 p = float2(abs(i.p.x), i.p.y);
                float aa = max(fwidth(i.p.y), .002);
                half3 ink = half3(.024, .006, .004);
                half3 hot = lerp(half3(1.6, .51, .022), half3(1.75, .024, .009), danger);
                hot *= 1 + .36 * pulse * danger;

                // Matching arcs fill from the bottom. The dark keyline stays
                // visible over both the cream frosting and bright carriage doors.
                float radius = .58 + .032 * pulse * danger;
                float radial = abs(length(p) - radius);
                float angle = atan2(p.y, max(p.x, .0001));
                float width = .028 + .022 * danger;
                float arc = max(radial - width, (abs(angle) - .80) * radius);
                float edge = 1 - smoothstep(.014 - aa, .014 + aa, arc);
                float section = (angle + .80) / 1.60;
                float divider = smoothstep(.025, .095, abs(frac(section * 8 + .5) - .5));
                float fill = (1 - smoothstep(-aa, aa, arc)) * divider * step(section, ratio);
                float glow = (1 - smoothstep(0, .11, arc)) * danger * (.20 + .25 * pulse);
                half3 color = lerp(hot, lerp(ink, hot, fill), edge);
                float alpha = max(glow, edge) * smoothstep(.4, .55, ratio);

                // A distinct warning symbol appears as the tone starts.
                if (ratio >= .75 && p.y > .27 && p.x < .30)
                {
                    float2 q = (p - float2(0, .54)) / (1 + .16 * danger * pulse);
                    float badgeDistance = max(-q.y - .095, .866 * q.x + .5 * q.y - .096);
                    float border = 1 - smoothstep(.019 - aa, .019 + aa, badgeDistance);
                    float face = 1 - smoothstep(-aa, aa, badgeDistance);
                    float stem = length(float2(q.x, q.y - clamp(q.y, .012, .084))) - .017;
                    float dotShape = length(q - float2(0, -.046)) - .020;
                    float mark = 1 - smoothstep(-aa, aa, min(stem, dotShape));
                    half3 badge = lerp(lerp(ink, hot, face), half3(1.8, 1.8, 1.5), mark);
                    color = lerp(color, badge, border);
                    alpha = max(alpha, border);
                }
                // Signed contact strength places three short orange strokes on the struck side.
                float hit = abs(_Warning.w);
                if (i.p.x * _Warning.w > 0)
                {
                    float2 s = abs(p);
                    float center = .88 - .25 * hit;
                    float ray = max(abs(s.x - center) - .16 * hit, s.y - .04 * hit);
                    float2 diagonal = float2(.8 * s.x + .6 * s.y, .8 * s.y - .6 * s.x);
                    ray = min(ray, max(abs(diagonal.x - center) - .11 * hit, abs(diagonal.y) - .035 * hit));
                    float border = (1 - smoothstep(.018 - aa, .018 + aa, ray)) * saturate(hit * 3);
                    half3 stroke = lerp(half3(1.6, .28, .012), ink, smoothstep(-aa, aa, ray));
                    color = lerp(color, stroke, border);
                    alpha = max(alpha, border);
                }
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
