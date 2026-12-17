Shader "Man, Don't Push!/Station Enamel"
{
    Properties { [PerRendererData] _MainTex ("White", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }

            float edge(float2 p)
            {
                float2 d = abs(p) - float2(662, 369);
                return length(max(d, 0)) + min(max(d.x, d.y), 0) - 8;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - .5) * float2(1480, -900);
                float d = edge(p);
                float aa = max(.55, .55 * fwidth(p.x));
                float shadow = .50 * (1 - smoothstep(-8, 40, edge(p - float2(0,18))));
                shadow += .46 * (1 - smoothstep(-6, 12, edge(p - float2(0,7))));
                if (d > aa) return half4(.009, .006, .003, shadow);

                // Porcelain enamel under the two overhead tubes.
                float2 light = float2(abs(p.x) - 539, p.y + 373) / float2(298, 433);
                float sheen = exp(-dot(light, light));
                float3 black = float3(.055,.064,.067) + .075*sheen - p.y * .000042;
                float3 ivory = float3(.947,.938,.897) + .049*sheen - p.y * .00013;
                float3 color = lerp(ivory,black,smoothstep(251-aa,251+aa,abs(p.y)));
                color = lerp(color,ivory,1-smoothstep(3-aa,3+aa,abs(p.y+358)));
                float3 n = frac(floor(p).xyx * float3(.1031,.1030,.0973));
                n += dot(n, n.yzx+33.33);
                color += .020 * (frac((n.x+n.y)*n.z)-.5);
                color *= 1 - .16*exp(-abs(d+8)*.38);

                // Rolled black lip and recessed slotted fasteners.
                float rim = smoothstep(-8-aa,-8+aa,d);
                float bevel = exp(-abs(d+5)*.85);
                color = lerp(color, .047 + bevel * (.28 - p.y*.0005),rim);
                float2 screw = abs(p)-float2(645,342);
                float r = length(screw);
                float metal = .47 - screw.y*.052 + .13*exp(-abs(r-4));
                metal *= .27 + .73*smoothstep(.4,1.8,abs(screw.x+.65*screw.y));
                color = lerp(color,.018,1-smoothstep(7-aa,7+aa,r));
                color = lerp(color,metal,1-smoothstep(5-aa,5+aa,r));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(saturate(color));
                #endif
                return half4(color, lerp(1, shadow,smoothstep(-aa,aa,d)));
            }
            ENDCG
        }
    }
}
