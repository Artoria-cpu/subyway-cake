Shader "Rush Hour/Combo Flame"
{
    Properties { _FireState ("Heat, size, impulse, drag", Vector) = (0, 1, 0, 0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FireState;
            CBUFFER_END

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 motion : TEXCOORD1;
            };

            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0, float2 motion : TEXCOORD1)
            {
                float heat = _FireState.x, size = _FireState.y;
                float kick = _FireState.z, drag = _FireState.w;
                float side = motion.x, seed = motion.y;
                float glow = 1;
                if (seed >= 0)
                {
                    // Each mote follows its own short arc. Vary drift on each
                    // flight and shrink both ends of the cycle out of sight.
                    float cycle = _Time.y * (1.36 + .65 * frac(seed * 17.3)) + seed * 3.0;
                    float age = frac(cycle);
                    float drift = frac(seed * 11.17 + floor(cycle) * .618);
                    float2 q = uv * 2 - 1;
                    glow = smoothstep(0., .15, age) * (1. - smoothstep(.72, 1., age));
                    float extent = (.019 + .020 * drift + .013 * kick) * glow;
                    float x = .21 + .15 * drift + (.23 * drift - .032) * age;
                    x += .031 * sin(age * 6. + seed * 21.);
                    vertex.x = side * (x + extent * (.41 * q.x + (.59 - drift) * q.y));
                    vertex.y = 1.20 + .08 * drift + age * (.69 + .03 * heat) + extent * q.y;
                    vertex.z = .145;
                }
                float h = saturate((vertex.y - .76) / 1.18);
                vertex.x *= (.86 + .14 * heat + .105 * kick) * lerp(.70, 1., size);
                vertex.x += drag * h * .19;
                vertex.y = .76 + (vertex.y - .76) * (.855 + .115 * heat + .050 * kick) * lerp(.50, 1., size);
                Varyings o;
                o.clip = TransformObjectToHClip(vertex);
                o.uv = uv;
                o.motion = float3(side, seed, glow);
                return o;
            }

            float Hash(float2 p)
            {
                float3 h = frac(p.xyx * .1031);
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float Noise(float2 p)
            {
                float2 a = floor(p), f = frac(p);
                f = f*f*(3.-2.*f);
                return lerp(lerp(Hash(a), Hash(a+float2(1,0)), f.x),
                            lerp(Hash(a+float2(0,1)), Hash(a+1.), f.x), f.y);
            }

            // Signed distance inside a curved lick. The tips separate while
            // the roots merge into a single uninterrupted band of heat.
            float Lick(float2 p, float2 root, float2 tip, float width, float bend)
            {
                float u = saturate((p.y - root.y) / (tip.y - root.y));
                float axis = lerp(root.x, tip.x, smoothstep(0.,1.,u)) + bend * (4. * u * (1. - u));
                float2 delta = float2(p.x - axis, p.y - lerp(root.y, tip.y, u));
                return width * (1. - u*u) - length(delta);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float heat = _FireState.x, size = _FireState.y, kick = _FireState.z;
                if (i.motion.y >= 0.)
                {
                    float2 q = abs(i.uv * 2. - 1.);
                    half spark = (1. - smoothstep(.61, 1., q.x + q.y)) * size * i.motion.z;
                    half3 tint = lerp(half3(2.6,1.18,.12),half3(1.6,.21,.01),smoothstep(.2,.77,q.x+q.y));
                    return half4(tint * spark, spark);
                }

                float t = _Time.y;
                float phase = i.motion.x * 2.13;
                float2 p = float2(i.uv.x * .62, i.uv.y);
                float2 flow = float2(p.x * 10. + phase, p.y * 6. - t * 4.1);
                float eddy = Noise(flow) - .5;
                float detail = Noise(flow * 2.32 + 7.4) - .5;
                float wave = sin(p.y * 14. - t * 8.4 + phase);
                p.x += (.013 + .034 * p.y) * wave + .080 * eddy + .014 * sin(27.*p.y - 11.*t + phase);
                p.y += .070 * eddy + .019 * detail;
                float inner = .86 + .079 * sin(t * 6.1 + phase);
                float outer = .72 + .091 * sin(t * 7.6 - phase * 1.6);
                float d = Lick(p, float2(.145,.22), float2(.203 + .03*wave,inner), .146, .047);
                d = max(d, Lick(p, float2(.22,.37), float2(.387,outer), .098, .064));
                d = max(d, Lick(p, float2(.212,.20), float2(.392,.51 + .055*wave), .088, .069));
                d = max(d, Lick(p, float2(.281,.43), float2(.34,.61 + .12*eddy), .078, .027));
                d += detail * .024;
                float aa = max(.002, fwidth(d) * .65);
                half mask = smoothstep(-aa, aa, d);
                // Sharp comic colour breaks, a gold centre and a narrow warm halo.
                half3 colour = lerp(half3(.64,.016,.003), half3(1.48,.133,.004), smoothstep(.010-aa,.010+aa,d));
                float hot = d - .026*p.y + .016*eddy;
                colour = lerp(colour, half3(2.1,.70,.023), smoothstep(.018-aa, .018+aa, hot));
                colour = lerp(colour, half3(2.8,1.84,.46), smoothstep(.061-aa, .061+aa, hot + .012*kick));
                half halo = exp2(-31. * abs(d)) * (.18 + .10*heat + .16*kick);
                half fade = size * smoothstep(.015, .17, i.uv.y) * (1. - smoothstep(.945, 1., i.uv.y));
                return half4((colour * mask + half3(1.,.22,.012) * halo) * fade, mask * fade);
            }
            ENDHLSL
        }
    }
}
