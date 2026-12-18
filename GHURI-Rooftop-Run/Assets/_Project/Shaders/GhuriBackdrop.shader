// GHURI backdrop. The painted Old Dhaka skyline on a distant cylinder arc that follows the camera.
// The centre (sun, mosque, minaret) holds still while the left side of the city streams left and the
// right side streams right, so the view seems to open up as you run towards it. tools/make-backdrop.ps1
// makes both side strips tile, and the upper sky scrolls slower than the buildings.
// Like the sky it's pushed to the far plane. The top fades into the sky dome, the bottom into haze,
// and the day cycle tints it towards sunset and night.
Shader "GHURI/Backdrop"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "white" {}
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
                half _TopFade;
                half _BottomHaze;
            CBUFFER_END

TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _GH_FogColor;
            float4 _GH_BackdropTint;
            float _GH_BackdropScroll;   // in painting widths, grows with distance run
            // Two district skylines: A is current and B fades in over it on a district change.
            // _GH_BackdropSwap: x = fade 0..1, y = A's zoom, z = B's zoom.
            TEXTURE2D(_GH_BackdropA); TEXTURE2D(_GH_BackdropB);
            SAMPLER(sampler_linear_clamp);
            float4 _GH_BackdropSwap;
            #define GROW_CENTRE float2(0.53, 0.42)   // the landmark at the horizon: what you run towards

            // strip boundaries as fractions of the painting width; must match tools/make-backdrop.ps1
            #define STRIP_L_END   0.27729   // left strip loops over [0, STRIP_L_END)
            #define SPLIT_L       0.32016   // still centre starts here (crossfade over [STRIP_L_END, SPLIT_L])
            #define SPLIT_R       0.64032   // still centre ends here (crossfade over [SPLIT_R, STRIP_R_START])
            #define STRIP_R_START 0.68319   // right strip loops over [STRIP_R_START, 1)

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
                o.uv = v.uv;
                return o;
            }

            // Samples one painting, zoomed in on its landmark by `grow`. Explicit gradients keep mip
            // selection stable across the frac() wrap in the side strips, which would otherwise show a seam.
            half3 Painting(TEXTURE2D_PARAM(tex, smp), float2 uv0, float grow)
            {
                float2 uv = GROW_CENTRE + (uv0 - GROW_CENTRE) / grow;
                float2 dx = ddx(uv), dy = ddy(uv);
                half3 still = SAMPLE_TEXTURE2D_GRAD(tex, smp, uv, dx, dy).rgb;

                // upper sky moves at about a third of the city speed, as it's much farther away
                float s = _GH_BackdropScroll * lerp(1.0, 0.35, smoothstep(0.70, 0.86, uv.y));
                float wStill = smoothstep(STRIP_L_END, SPLIT_L, uv.x) * (1.0 - smoothstep(SPLIT_R, STRIP_R_START, uv.x));
                half3 c = still;
                if (wStill < 0.999)
                {
                    float2 m;
                    if (uv.x < 0.5)
                        m = float2(frac((uv.x + s) / STRIP_L_END) * STRIP_L_END, uv.y);
                    else
                    {
                        float w = 1.0 - STRIP_R_START;
                        m = float2(STRIP_R_START + frac((uv.x - STRIP_R_START - s) / w) * w, uv.y);
                    }
                    half3 moving = SAMPLE_TEXTURE2D_GRAD(tex, smp, m, dx, dy).rgb;
                    c = lerp(moving, still, (half)wStill);
                }
                return c;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half3 c = Painting(TEXTURE2D_ARGS(_GH_BackdropA, sampler_linear_clamp), i.uv, _GH_BackdropSwap.y);
                half fade = (half)_GH_BackdropSwap.x;
                if (fade > 0.001h)
                {
                    half3 b = Painting(TEXTURE2D_ARGS(_GH_BackdropB, sampler_linear_clamp), i.uv, _GH_BackdropSwap.z);
                    c = lerp(c, b, fade);
                    // bump the haze mid-swap so it reads as the air changing rather than a plain cross-dissolve
                    c = lerp(c, (half3)_GH_FogColor.rgb, sin(fade * 3.14159h) * 0.3h);
                }
                c *= (half3)_GH_BackdropTint.rgb;
                half haze = saturate(1.0h - i.uv.y / max(_BottomHaze, 0.001h));
                c = lerp(c, (half3)_GH_FogColor.rgb, haze * haze * 0.85h);
                half a = saturate((1.0h - i.uv.y) / _TopFade);
                return half4(c, a * a * (3.0h - 2.0h * a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
