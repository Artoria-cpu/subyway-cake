Shader "Rush Hour/Comic Panel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Live close-up", 2D) = "black" {}
        _Panel ("Side, shot, progress", Vector) = (-1,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "InkPrint.hlsl"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Panel;
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }

            float coverage(float d, float aa) { return 1 - smoothstep(-aa, aa, d); }

            // The balloon and its three dots are drawn at the panel's resolution.
            float balloon(float2 p)
            {
                p.y -= p.x * .14;
                float oval = length(p * float2(.63, 1)) - .119;
                float tail = max(max(-p.x - .168, p.x - .8*p.y - .02), -.185 - p.y);
                return min(oval, max(tail, p.y + .06));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float direction = _Panel.x, shot = _Panel.y, age = _Panel.z;
                // Mirror the ink frame, never the face or the writing on the cake.
                float2 p = float2((direction < 0 ? uv.x : 1-uv.x) * 1.8, uv.y);
                float aa = max(fwidth(p.y)*.66, .0007);
                float edge = min(min(p.y - .035 - .052*p.x, .868 + .068*p.x - p.y),
                                 1.52 + .276*p.y - p.x);
                clip(edge + aa);
                half3 ink = .003;
                half3 paper = .985;

                // Offset print dots and tapered lines converge behind the subject.
                float2 screen = float2(p.x+p.y, p.x-p.y) * 25;
                float dotRadius = length(frac(screen) - .5);
                float2 radial = p - float2(.69,.50);
                float radius = length(radial);
                float dots = coverage(dotRadius - .42*smoothstep(.36,1.08,radius), max(.025, aa*26));
                float ray = atan2(radial.y, radial.x + .0001) * 11.46;
                float band = abs(frac(ray + .084*sin(3.8*ray)) - .5);
                float taper = smoothstep(.36+.14*sin(5.73*ray),1.01,radius);
                float rays = coverage(band - taper*.135, aa*7) * taper;
                half3 backing = lerp(paper,ink,max(dots,rays));

                half4 model = tex2D(_MainTex, uv);
                float2 d = abs(_MainTex_TexelSize.xy)*3.0;
                float outside = max(max(tex2D(_MainTex, uv + float2(d.x,0)).a, tex2D(_MainTex, uv - float2(d.x,0)).a),
                                    max(tex2D(_MainTex, uv + float2(0,d.y)).a, tex2D(_MainTex, uv - float2(0,d.y)).a));
                backing = lerp(backing, ink, outside);
                float v = PrintValue(model.rgb);
                float2 delta = d*.53;
                float contrast = max(max(PrintValue(tex2D(_MainTex,uv+float2(delta.x,0)).rgb),
                                         PrintValue(tex2D(_MainTex,uv-float2(delta.x,0)).rgb)),
                                     max(PrintValue(tex2D(_MainTex,uv+float2(0,delta.y)).rgb),
                                         PrintValue(tex2D(_MainTex,uv-float2(0,delta.y)).rgb))) - v;
                float tone = InkPrint(v*(shot==2 ? .67 : 1.04),p*(.66/aa),
                    4*dot(radial,radial),smoothstep(.085,.20,contrast));
                half3 color = lerp(backing, tone.xxx, model.a);

                if (shot == 0)
                {
                    float2 q = (p - float2(1.30,.656)) / max(.01, smoothstep(.21,.33,age));
                    float bubble = balloon(q);
                    color = lerp(color, ink, coverage(bubble-.013,aa));
                    color = lerp(color, paper, coverage(bubble,aa));
                    q.y -= q.x * .14;
                    q.x -= clamp(round(q.x/.079), -1, 1)*.079;
                    color = lerp(color, ink, coverage(length(q)-.019,aa));
                }
                else
                {
                    // A pair of hand-cut emphasis strokes.
                    float2 q = p - float2(1.25,.63);
                    q.x -= q.y * .37;
                    float stroke = abs(q.x) - .021 - q.y*.048;
                    float tick = max(stroke, abs(q.y)-.124);
                    tick = min(tick, max(abs(q.x-.092-.32*q.y)-.018,abs(q.y+.018)-.085));
                    color = lerp(color, ink, coverage(tick-.012,aa));
                    color = lerp(color, paper, coverage(tick,aa));
                }

                color = lerp(ink, color, smoothstep(.044-aa,.044+aa,edge));
                color = lerp(paper, color, smoothstep(.031-aa,.031+aa,edge));
                color = lerp(ink, color, smoothstep(.016-aa,.016+aa,edge));
                return half4(color, coverage(-edge,aa));
            }
            ENDHLSL
        }
    }
}
