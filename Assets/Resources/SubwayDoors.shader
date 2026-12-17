Shader "Man, Don't Push!/Subway Doors"
{
    Properties
    {
        [PerRendererData] _MainTex ("Carriage safety notice", 2D) = "white" {}
        _HasNotice ("Show decal", Float) = 0
        _Motion ("Gap, seal compression, kick, unlocked", Vector) = (0,0,0,0)
    }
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

            sampler2D _MainTex;
            float4 _Motion;
            float _HasNotice;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }

            float roundBox(float2 p, float2 bounds, float radius)
            {
                float2 d = abs(p) - bounds + radius;
                return length(max(d, 0)) + min(max(d.x,d.y), 0) - radius;
            }

            float band(float value, float center, float radius, float aa)
            {
                return 1 - smoothstep(radius-aa, radius+aa, abs(value-center));
            }

            float noise(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031,.1030,.0973));
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Both panels share an absolute centreline, including at odd pixel widths.
                float halfWidth = 540 * _ScreenParams.x / _ScreenParams.y;
                float screenX = (i.uv.x * 2 - 1) * halfWidth;
                float edge = abs(screenX) - _Motion.x * (halfWidth + 60);
                if (edge < 0) return half4(0, 0, 0, .58 * saturate(1 + edge/60));
                float s = sign(screenX);
                float aa = max(.65, 610 / _ScreenParams.y);
                float x = edge + _Motion.y;
                float y = (1-i.uv.y) * 1080 + _Motion.z * s;
                float width = min(halfWidth, 1050);
                float center = (width + 62) * .5;
                float2 p = float2(x - center, y - 405);
                float w = width * .348;
                float window = roundBox(p, float2(w,277), 83);
                float3 nearBlack = float3(.056,.071,.084);

                // Horizontal machining lines in the steel. Specular light moves
                // across the panels independently as they pass the cabin lights.
                float2 grainPos = float2(s * x, y);
                float grain = .048 * (noise(floor(grainPos * float2(.037,1))) - .5)
                    + .026 * (noise(floor(grainPos)) - .5);
                float light = .55 + .16 * cos(.008*screenX - y*.001 + .6)
                    + .09 * sin(.016*x + .003*y) + .08 * cos(.022*screenX - .001*y);
                light += .19 * band(y + .05*screenX, 102, 37, 90);
                light += .09 * band(screenX + .13*y, -450, 60, 90);
                float3 c = float3(.91,.975,1) * (light + grain) + float3(.098,.066,.033);
                c *= 1 - .20 * smoothstep(820,1110,y);

                // Embossed steel rim, two rubber gaskets and a deep tinted pane.
                float bevel = saturate(.51 - p.y*.0015 - s*p.x*.0007);
                c *= 1 - .37 * band(window, 22, 3, 8);
                float3 rim = float3(.94,.98,1) * (.19 + .44*bevel + .27*light + grain);
                c = lerp(c, rim, band(window, 16, 6, aa));
                c += .17 * bevel * band(window, 13, 1.4, aa);
                c = lerp(c, nearBlack, 1-smoothstep(9-aa,9+aa,window));
                c += .14 * band(window, 4, 2, aa) * (1-bevel);
                c += .065 * band(window, -9, 1.6, aa);
                float u = screenX - s * 130 * _Motion.x;
                float3 glass = lerp(float3(.055,.09,.14),float3(.16,.235,.29),saturate(y/715));
                float post = abs(frac((u+.22*y)/410)-.5)*410;
                glass *= 1 - .46*band(post, 0, 28, 7);
                glass += float3(.35,.43,.48)*band(post, 85, 60, 14)*band(y,292,6,6);
                glass *= 1 - .55 * smoothstep(525,543,y);
                glass += .11 * band(y,558,3,3);
                // Oblique cabin reflections move over the tunnel, behind the frame.
                float streak = u + .63*y;
                glass += float3(.125,.16,.18) * (band(streak,228,79,7)
                    + band(streak,358,17,5) + .55*band(streak,-480,137,22));
                glass += float3(.23,.26,.24) * band(y + .025*u,195,10,6);
                glass *= .44 + .56 * smoothstep(11,60,-window);
                c = lerp(c, glass + grain*.3, 1-smoothstep(-15-aa,-15+aa,window));

                // The lower stripe and decal travel with the metal, with the
                // carriage's own artwork kept readable on both sides.
                c = lerp(c, float3(.051,.14,.235) + grain, band(y,946,42,aa));
                c = lerp(c, float3(.07,.345,.72) + grain, band(y,1004,9,aa));
                float2 labelUV = float2(s * p.x, 791-y) / (float2(1,.138) * min(560,w*1.67)) + .5;
                float label = step(max(abs(labelUV.x-.5),abs(labelUV.y-.5)),.5) * _HasNotice;
                float3 artwork = tex2D(_MainTex,saturate(labelUV)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    artwork = LinearToGammaSpace(artwork);
                #endif
                c = lerp(c, artwork * (.82+.2*light), label);

                // Countersunk fasteners and a recessed red / green door interlock.
                float2 bolt = abs(float2(x-center,y-476)) - float2(w+14,398);
                float r = length(bolt);
                c = lerp(c, nearBlack + .19 * saturate(bolt.y), band(r,0,7,aa));
                c += .24 * band(r,5,1,aa);
                c *= 1 - .88 * band(r,0,4,aa) * band(bolt.x+.45*bolt.y,0,1,aa);
                float lamp = roundBox(float2(x-101,y-405), float2(9,142), 9);
                float3 led = lerp(float3(1,.19,.04),float3(.08,1,.74),_Motion.w);
                c = lerp(c, nearBlack, 1-smoothstep(6-aa,6+aa,lamp));
                c += led*(.26*exp(-max(lamp,0)*.04) + .84*(1-smoothstep(-aa,aa,lamp)));
                c += .28 * (1-smoothstep(-6-aa,-6+aa,lamp));

                // Yellow warning tape on the leading edges. The seal visibly
                // compresses on impact but never exposes the screen below it.
                float bars = smoothstep(-aa,aa,abs(frac((y-x*.91)/103)-.5)*103-25);
                float3 tape = lerp(nearBlack, float3(1,.72,.08), bars) * (.87+.20*light);
                c = lerp(c, tape + grain, band(x,47,19,aa));
                c += .14 * band(x,70,1.5,aa);
                c = lerp(c, nearBlack, band(x,24,4,aa));
                if (x < 23) c = nearBlack + .09*band(x,18,2,aa) + .042*band(x,9,3,aa);
                c *= .35 + .65*smoothstep(0,6,edge);
                #ifndef UNITY_COLORSPACE_GAMMA
                    c = GammaToLinearSpace(saturate(c));
                #endif
                return half4(c,1);
            }
            ENDCG
        }
    }
}
