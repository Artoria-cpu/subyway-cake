Shader "Rush Hour/Birthday Ink"
{
    Properties { [PerRendererData] _MainTex ("Printed page", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Opaque" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _View, _Beats;
            float _Finish;

            half4 frag(v2f_img i) : SV_Target
            {
                // Fit the entire drawing on narrow screens, keep paper at the
                // margins on wider ones. All panel boundaries run down gutters.
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = _View.xy + (i.uv - .5) * float2(aspect, -1) * _View.z * max(1, (16./9.) / aspect);
                float2 uv = p / float2(1920,1080);
                half3 page = tex2D(_MainTex, float2(uv.x, 1 - uv.y)).rgb;
                bool upper = p.y < (p.x < 710 ? 537 - .046*p.x : 518 - .019*p.x);
                float beat;
                if (upper)
                    beat = p.x < 785 - .17*p.y ? -1 : _Beats.x;
                else if (p.x < 580 - .18*p.y)
                    beat = p.y < 806 - .092*p.x ? _Beats.y : _Beats.z;
                else
                    beat = p.x < 1054 - .22*p.y ? _Beats.w : _Finish;

                half3 paper = half3(1,.992,.961);
                #ifndef UNITY_COLORSPACE_GAMMA
                paper = GammaToLinearSpace(paper);
                #endif
                // Uncover just the vermilion ink from chin to brow. Leave the
                // linework, the strawberries and the surrounding page still.
                if (beat == _Beats.w && p.y < 960)
                {
                    float heat = smoothstep(.25,.99,_View.w - beat);
                    float front = lerp(991,565,heat) + 7*sin(.039*p.x);
                    float red = smoothstep(.055,.51,page.r - page.g);
                    page = lerp(page,paper,red * (1 - smoothstep(front-32,front+32,p.y)));
                }
                float reveal = (beat == _Beats.y || beat == _Finish)
                    ? step(beat,_View.w) : smoothstep(0,.105,_View.w - beat);
                if (any(uv < 0) || any(uv > 1)) reveal = 0;
                return half4(lerp(paper,page,reveal),1);
            }
            ENDHLSL
        }
    }
}
