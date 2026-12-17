Shader "Rush Hour/Comic Marks"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture", 2D) = "white" {}
        _Brush ("Side, age, hit, heavy", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Brush;
            struct Varyings { float4 clip : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = UnityObjectToClipPos(vertex);
                o.p = (uv-.5) * (_Brush.z > 0 ? float2(2.6,1.65) : float2(.92,.56));
                return o;
            }

            float Fill(float d, float aa) { return 1 - smoothstep(-aa,aa,d); }

            // A bowed brush stroke that tapers to a point at either end.
            float Stroke(float2 p, float2 a, float2 b, float bow, float width)
            {
                float2 axis = b - a;
                float t = saturate(dot(p-a,axis)/dot(axis,axis));
                float pressure = 4*t*(1-t);
                float2 curve = lerp(a,b,t) + normalize(float2(-axis.y,axis.x))*bow*pressure;
                return length(p-curve) - width*pressure;
            }

            // Independent nib angles keep adjacent spikes from marching in step.
            float Nib(float2 p, float2 tip, float width)
            {
                float u = dot(p,tip)/dot(tip,tip);
                float flank = dot(p,normalize(float2(-tip.y,tip.x)));
                return max(-u,abs(flank)-width*(1-u));
            }

            float Burst(float2 p)
            {
                float d = length(p*float2(1,.91))-.445;
                d = min(d,Nib(p,float2(1.49,.08),.255));
                d = min(d,Nib(p,float2(.94,.39),.18));
                d = min(d,Nib(p,float2(1.03,1.02),.32));
                d = min(d,Nib(p,float2(.33,.91),.22));
                d = min(d,Nib(p,float2(-.06,1.42),.23));
                d = min(d,Nib(p,float2(-.43,.81),.235));
                d = min(d,Nib(p,float2(-.64,.44),.14));
                d = min(d,Nib(p,float2(-.56,-.31),.23));
                d = min(d,Nib(p,float2(-.51,-1.15),.24));
                d = min(d,Nib(p,float2(.16,-.84),.23));
                d = min(d,Nib(p,float2(.67,-1.37),.20));
                d = min(d,Nib(p,float2(.75,-.63),.21));
                return min(d,Nib(p,float2(1.29,-.38),.225));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.p;
                float side = _Brush.x, t = _Brush.y;
                float aa = max(.0005,.66*fwidth(p.y));
                half3 ink = half3(.003,.003,.003);
                half3 paper = half3(1,1,1);

                if (_Brush.z == 0)
                {
                    float mark;
                    if (side == 0)
                    {
                        p.x = abs(p.x)-.018*sin(t*14+sign(p.x)*1.1)*(1-t);
                        mark = min(Stroke(p,float2(.277,-.096),float2(.29,.112),-.041,.012),
                                   Stroke(p,float2(.348,-.059),float2(.36,.078),-.026,.009));
                    }
                    else
                    {
                        p.x *= side;
                        mark = Stroke(p-float2(.086,.055)*t,float2(-.183,-.217),float2(.076,.038),-.055,.009);
                    }
                    return half4(lerp(ink,paper,Fill(mark+.006,aa)),Fill(mark,aa)*(1-smoothstep(.55,1,t)));
                }

                p.x *= side;
                float swell = .74 + .35*smoothstep(0,.15,t) - .17*smoothstep(.24,.65,t);
                float2 q = (p-float2(.26+.112*t,.018+.072*t))/(swell*(1+.10*_Brush.w));
                q.y -= .105*q.x;
                float2 star = q / float2(.425,.335);
                float a = aa/.36;

                // Carry the elbow swing into the leading, longer splinters.
                float trail = min(Stroke(p,float2(-.19,-.25),float2(.45,.04),-.13,.022),
                                  Stroke(p,float2(-.13,.205),float2(.36,.20),.083,.014));
                float2 fly = q / (.89+.33*t);
                float sparks = min(Stroke(fly,float2(.4,.21),float2(.72,.403),0,.019),
                               min(Stroke(fly,float2(.48,-.2),float2(.63,-.295),0,.013),
                               min(Stroke(fly,float2(.12,-.36),float2(.23,-.545),0,.017),
                                   Stroke(fly,float2(-.13,.325),float2(-.24,.528),0,.012))));
                float debris = min(trail,sparks);
                float rays = min(Stroke(fly,float2(.34,.06),float2(.82,.15),.005,.009),
                             min(Stroke(fly,float2(.26,-.08),float2(.77,-.35),-.011,.013),
                             min(Stroke(fly,float2(.07,.13),float2(.29,.52),0,.008),
                                 Stroke(fly,float2(.27,.17),float2(.63,.45),.005,.007))));
                float arc = Stroke(fly,float2(.24,-.39),float2(.43,.33),-.174,.018);
                float slash = min(rays,arc);
                float alpha = Fill(min(debris-.009,slash-.004),aa);
                half3 color = lerp(ink,paper,Fill(debris,aa));
                color = lerp(color, paper, Fill(slash-.004,aa));
                color = lerp(color, ink, Fill(slash,aa));

                // A dry, broken shadow follows the nib. Hold the centre pure
                // white and reserve the dots and hatching for opposite flanks.
                float grain = sin(star.y*89+star.x*43)*sin(star.x*109-star.y*17);
                float edge = Burst(star) + grain*.007;
                float weight = .037 + .026*_Brush.w + .018*sin(13*star.x+5*star.y);
                float cover = Fill(edge-weight,a);
                float core = Fill(edge+.008,a);
                float2 grid = float2(i.clip.x+i.clip.y,i.clip.x-i.clip.y);
                float dotRadius = .25*smoothstep(-.22,-.018,edge)*smoothstep(-.05,.52,star.y);
                float dots = Fill(length(frac(grid/8)-.5)-dotRadius,.08)*saturate(dotRadius*10);
                float hatch = Fill(abs(frac((i.clip.x+.58*i.clip.y)/5)-.5)-.13,.09);
                hatch *= smoothstep(.13,.45,-star.y)*smoothstep(-.22,-.04,edge);
                color = lerp(color,ink,cover);
                color = lerp(color,paper*(1-max(hatch,dots)),core);
                alpha = max(alpha,cover);
                return half4(color,alpha*(1-smoothstep(.60,1,t)));
            }
            ENDHLSL
        }
    }
}
