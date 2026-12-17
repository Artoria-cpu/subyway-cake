Shader "Rush Hour/Practice Ink"
{
    Properties
    {
        [PerRendererData] _MainTex ("Paper", 2D) = "white" {}
        _Damage ("Damage caption", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZTest Always ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Damage;
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(vertex);
                o.uv = uv;
                o.color = color;
                return o;
            }

            float cover(float d, float aa) { return 1 - smoothstep(-aa, aa, d); }

            half4 Frag(Varyings i) : SV_Target
            {
                bool loss = _Damage > .5;
                float2 size = loss ? float2(310,100) : float2(1120,178);
                float2 p = (i.uv - .5) * size;
                float aa = max(.5, .62 * fwidth(p.y));
                half3 ink = half3(.006,.009,.014), paper = half3(1,.935,.766);
                half3 paint = i.color.rgb;
                // Shallow, hand-cut diagonals. The displaced ink plate gives the
                // strip a hard shadow without pushing the type off the baseline.
                float2 q = float2(p.x - p.y * .27, p.y - 4);
                float2 extent = loss ? float2(134,37) : float2(474,67);
                float2 edge = abs(q) - extent;
                float d = max(edge.x, edge.y);
                float2 offset = abs(q - float2(5,-7)) - extent;
                float shadow = cover(max(offset.x,offset.y), aa);

                float2 dots = frac(float2(p.x+p.y,p.x-p.y) / 11) - .5;
                float grain = cover(length(dots) - .29, aa * .11);
                float2 v = q - float2(loss ? 0 : 95, 0);
                float fade = saturate((abs(v.x) / extent.x - .32) * 1.45 + abs(v.y) / extent.y * .25);
                // Narrow rays, separated from the lettering by clear paper.
                float slope = v.y / max(abs(v.x), 18);
                float ray = abs(frac(slope * 12 + .12 * sin(slope * 48)) - .5);
                float flare = cover(ray - .20 * fade, aa * .038) * fade;
                half3 fill = lerp(paper, paint, loss ? 1 : fade * (.66 + grain * .34));
                fill = lerp(fill, paper, flare * (loss ? .28 : .90));
                if (!loss)
                {
                    float badge = q.x + 266;
                    fill = lerp(fill, paint, cover(badge - 12, aa));
                    fill = lerp(fill, ink, cover(badge, aa));
                }
                // Ink / paper / ink like the live action close-ups.
                float trim = loss ? 2.8 : 4;
                half3 color = lerp(ink, paper, cover(d + trim, aa));
                color = lerp(color, ink, cover(d + trim * 2, aa));
                color = lerp(color, fill, cover(d + trim * 3, aa));
                float alpha = max(cover(d, aa), shadow);

                // Tapered motion strokes beyond the cut ends.
                if (!loss)
                {
                    float2 s = float2(abs(q.x)-476, q.y * sign(q.x));
                    float mark = max(abs(s.y - 20) - 4.5 + .078 * s.x, s.x - 56);
                    mark = min(mark, max(abs(s.y + 3) - 3.2 + .07 * s.x, s.x - 44));
                    mark = min(mark, max(abs(s.y + 24) - 2.8 + .08 * s.x, s.x - 34));
                    mark = max(mark, 9 - s.x);
                    color = lerp(color, lerp(ink,paint,cover(mark,aa)),cover(mark-2,aa));
                    alpha = max(alpha, cover(mark-2,aa));
                }
                return half4(color, alpha * i.color.a);
            }
            ENDHLSL
        }
    }
}
