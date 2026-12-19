// GHURI backdrop. The painted Old Dhaka skyline on two distant half-arcs that follow the camera, one from the
// middle of the view out to the left and one out to the right. The painting runs continuously across both, so
// there is no join anywhere. As the curved road turns, the whole skyline slides the other way, the way a distant
// city slides past when you run round a bend, and it is offset so the city always sits where the road is heading.
// A new district's skyline slides in from the edges, and the low sun hangs over the far end of the road.
// The paintings loop end to end (tools/make-backdrop.ps1), with their own sun painted out.
// Like the sky it's pushed to the far plane. The top fades into the sky dome, the bottom into haze,
// and the day cycle tints it towards sunset and night.
Shader "GHURI/Backdrop"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "white" {}
        _Side ("Side (-1 left, +1 right)", Float) = 1
        _TopFade ("Top fade (v)", Range(0.01,0.5)) = 0.2
        _BottomHaze ("Bottom haze (v)", Range(0,0.6)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+501" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Side;
                half _TopFade;
                half _BottomHaze;
            CBUFFER_END

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _GH_FogColor;
            float4 _GH_BackdropTint;
            // x: how far the painting has slid, in painting widths (grows as the road turns right, so the city
            //    slides left); y: where the sun sits, in half-arc units from the middle (the far end of the road)
            float4 _GH_BackdropPan;
            // A is the district skyline on screen, B the next one. Painting positions below x or above y (in the
            // same unwrapped painting widths as the pan) belong to B; z is 1 while a change is under way.
            TEXTURE2D(_GH_BackdropA); TEXTURE2D(_GH_BackdropB);
            SAMPLER(sampler_linear_clamp);
            float4 _GH_BackdropSwap;

            #define LOOP_START 0.0643   // the paintings loop over [LOOP_START, 1); must match tools/make-backdrop.ps1
            #define HALF_W     0.5      // painting widths across one half-arc
            #define SWAP_SOFT  0.035    // how soft the edge between two districts is, in painting widths
            // Height of the sun on the painting. The tallest landmarks (the clock tower, the minaret) reach about
            // v = 0.78, so the disc sits just above every roofline and never draws over a building.
            #define SUN_V      0.865
            #define DEG_U      65.0     // degrees across one half-arc
            #define DEG_V      55.7     // degrees from the bottom to the top of the painting

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * 0.000002;
            #else
                o.positionCS.z = o.positionCS.w * 0.999998;
            #endif
                o.uv = v.uv;   // u: 0 at the middle of the view, 1 at this half's outer edge; v: up the painting
                return o;
            }

            // Wraps a painting position into the loop. Explicit gradients keep mip selection steady across the wrap.
            half3 Loop(TEXTURE2D_PARAM(tex, smp), float c, float v, float2 dx, float2 dy)
            {
                float x = LOOP_START + frac((c - LOOP_START) / (1.0 - LOOP_START)) * (1.0 - LOOP_START);
                return SAMPLE_TEXTURE2D_GRAD(tex, smp, float2(x, v), dx, dy).rgb;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float x = i.uv.x * _Side;   // signed: -1 far left, 0 middle, +1 far right
                float v = i.uv.y;
                // one continuous painting across both halves: the left edge of the right half carries on exactly
                // where the right edge of the left half stops
                float c = 0.5 + x * HALF_W + _GH_BackdropPan.x;
                float2 dx = float2(ddx(i.uv.x) * _Side * HALF_W, ddx(v)), dy = float2(ddy(i.uv.x) * _Side * HALF_W, ddy(v));

                half wB = 0;
                if (_GH_BackdropSwap.z > 0.5)
                    wB = (half)max(1.0 - smoothstep(_GH_BackdropSwap.x - SWAP_SOFT, _GH_BackdropSwap.x + SWAP_SOFT, c),
                                   smoothstep(_GH_BackdropSwap.y - SWAP_SOFT, _GH_BackdropSwap.y + SWAP_SOFT, c));
                half3 col = 0;
                if (wB < 0.999h) col = Loop(TEXTURE2D_ARGS(_GH_BackdropA, sampler_linear_clamp), c, v, dx, dy);
                if (wB > 0.001h) col = lerp(col, Loop(TEXTURE2D_ARGS(_GH_BackdropB, sampler_linear_clamp), c, v, dx, dy), wB);

                // the low sun over the far end of the road: a disc, a warm glare and a broad glow over the horizon
                float du = (x - _GH_BackdropPan.y) * DEG_U, dv = (v - SUN_V) * DEG_V;
                float r2 = du * du + dv * dv;
                half disc = (half)(1.0 - smoothstep(1.5, 1.9, sqrt(r2)));
                half glare = (half)exp(-r2 / 18.0);
                half glow = (half)exp(-(du * du / 200.0 + dv * dv / 60.0));
                half3 sun = half3(1.0h, 0.93h, 0.78h);
                col = lerp(col, sun, saturate(disc + glare * 0.7h));
                col += sun * glow * 0.16h;

                col *= (half3)_GH_BackdropTint.rgb;
                half haze = saturate(1.0h - v / max(_BottomHaze, 0.001h));
                col = lerp(col, (half3)_GH_FogColor.rgb, haze * haze * 0.85h);
                half a = saturate((1.0h - v) / _TopFade);
                return half4(col, a * a * (3.0h - 2.0h * a));
            }            ENDHLSL
        }
    }
    Fallback Off
}
