// GHURI backdrop. The painted Old Dhaka skyline on two distant half-arcs that follow the camera, one from the
// middle of the view out to the left and one out to the right. As you run, each half streams outward, so new
// city keeps coming out of the vanishing point ahead and slides away to the side. Nothing is ever swapped in
// place: a new district's skyline starts at the middle and pushes the old one outward.
// The paintings loop end to end (tools/make-backdrop.ps1), with their own sun painted out; the sun is drawn
// here instead, fixed at the centre of the horizon, and its glare covers the line where the halves meet.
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
            float _GH_BackdropScroll;   // painting widths streamed out so far, grows with distance run
            // A is the district skyline already on screen, B the next one coming out of the middle.
            // _GH_BackdropSwap.x: the scroll value at which B started; content that left the middle after that is B.
            TEXTURE2D(_GH_BackdropA); TEXTURE2D(_GH_BackdropB);
            SAMPLER(sampler_linear_clamp);
            float4 _GH_BackdropSwap;
            // Following the curved road. x: how far the painting pans sideways, in painting widths, so the city
            // turns with the road; y: where the sun sits, in half-arc units (0 = middle), at the far end of the road.
            // The split between the halves does not move: it stays straight ahead, which is where the rooftops on
            // the outside of the bend stand, so they hide it.
            float4 _GH_BackdropPan;

            #define LOOP_START 0.0643   // the paintings loop over [LOOP_START, 1); must match tools/make-backdrop.ps1
            #define HALF_W     0.5      // painting widths across one half-arc
            #define SEAM       0.02     // half-width of the blend where the halves meet, in half-arc units (about 1.3 deg)
            #define SWAP_SOFT  0.04     // how soft the edge between two districts is, in painting widths
            #define SUN_V      0.62     // height of the sun on the painting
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

            // Wraps a painting coordinate into the loop. Explicit gradients keep mip selection steady across the wrap.
            half3 Loop(TEXTURE2D_PARAM(tex, smp), float c, float v, float2 dx, float2 dy)
            {
                float x = LOOP_START + frac((c - LOOP_START) / (1.0 - LOOP_START)) * (1.0 - LOOP_START);
                return SAMPLE_TEXTURE2D_GRAD(tex, smp, float2(x, v), dx, dy).rgb;
            }

            // One half's painting at signed position x (negative = left of the middle). The left half reads the
            // painting so its content moves left as the scroll grows, the right half so its content moves right.
            // The right half runs half a painting behind the left, so the same building (above all the landmark)
            // isn't on both sides at once. Which district shows depends on when that bit of city came out of the middle.
            half3 Half(bool right, float x, float v, float s, float sky, float2 dx, float2 dy)
            {
                float c = (right ? 1.0 - s * sky + x * HALF_W : 0.5 + s * sky + x * HALF_W) - _GH_BackdropPan.x;
                float emitted = s - abs(x) * HALF_W;
                half wB = (half)smoothstep(_GH_BackdropSwap.x - SWAP_SOFT, _GH_BackdropSwap.x + SWAP_SOFT, emitted);
                half3 a = 0;
                if (wB < 0.999h) a = Loop(TEXTURE2D_ARGS(_GH_BackdropA, sampler_linear_clamp), c, v, dx, dy);
                if (wB > 0.001h) a = lerp(a, Loop(TEXTURE2D_ARGS(_GH_BackdropB, sampler_linear_clamp), c, v, dx, dy), wB);
                return a;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float x = i.uv.x * _Side;   // signed: -1 far left, 0 middle, +1 far right
                float v = i.uv.y;
                float s = _GH_BackdropScroll;
                // one speed for the whole painting: a slower sky band would bend minarets that reach into it
                float sky = 1.0;
                float2 dx = float2(ddx(i.uv.x) * _Side * HALF_W, ddx(v)), dy = float2(ddy(i.uv.x) * _Side * HALF_W, ddy(v));

                // Near the middle each half blends into the other's continuation, so there is no hard line. Narrow
                // where the buildings are (the rooftops of the bend cover that part), very wide up in the clouds,
                // which are never covered and blend softly over a wide band.
                float seam = lerp(SEAM, SEAM * 12.0, smoothstep(0.62, 0.78, v));
                half t = (half)smoothstep(-seam, seam, x);
                half3 c;
                if (t <= 0.001h) c = Half(false, x, v, s, sky, dx, dy);
                else if (t >= 0.999h) c = Half(true, x, v, s, sky, dx, dy);
                else c = lerp(Half(false, x, v, s, sky, dx, dy), Half(true, x, v, s, sky, dx, dy), t);

                // the low sun at the far end of the road: a disc, a warm glare and a broad glow over the horizon
                float du = (x - _GH_BackdropPan.y) * DEG_U, dv = (v - SUN_V) * DEG_V;
                float r2 = du * du + dv * dv;
                half disc = (half)(1.0 - smoothstep(1.5, 1.9, sqrt(r2)));
                half glare = (half)exp(-r2 / 30.0);
                half glow = (half)exp(-(du * du / 200.0 + dv * dv / 60.0));
                half3 sun = half3(1.0h, 0.93h, 0.78h);
                c = lerp(c, sun, saturate(disc + glare * 0.7h));
                c += sun * glow * 0.16h;
                // a little dusty haze over the join at building height, for the moments the road runs straight
                // and no rooftop stands in front of it
                half column = (half)(1.0 - smoothstep(0.0, SEAM * 2.5, abs(x)));
                half nearHorizon = (half)exp(-(v - 0.5) * (v - 0.5) * DEG_V * DEG_V / 45.0);
                c = lerp(c, lerp((half3)_GH_FogColor.rgb, sun, 0.3h), column * nearHorizon * 0.55h);

                c *= (half3)_GH_BackdropTint.rgb;
                half haze = saturate(1.0h - v / max(_BottomHaze, 0.001h));
                c = lerp(c, (half3)_GH_FogColor.rgb, haze * haze * 0.85h);
                half a = saturate((1.0h - v) / _TopFade);
                return half4(c, a * a * (3.0h - 2.0h * a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
