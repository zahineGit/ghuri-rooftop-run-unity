// GHURI lit. Textured, per-pixel wrap lighting from the day-cycle globals, plus a warm sunset rim and
// distance fog. Used by the kid, the Tripo props and the modular rooftop kit (concrete, plaster, facades, cloth).
//
// Knobs:
//   _HueShift / _Sat  recolour one texture into variants, e.g. a pink facade into mint, blue or cream.
//   _Sway             laundry cloth movement, weighted per vertex by uv2.x. Pair with _Cull = 0 for two-sided cloth.
//   uv2.y             corner darkness baked by the kit builder, 0 open to 1 deep corner. Meshes without uv2 read 0.
//   _NORMALMAP        tangent-space relief from _BumpMap.
//   _Spec / _Gloss    a soft sun sheen.
//   _Macro            the albedo resampled at roughly 1/8 scale to break up visible tiling on big floors and walls.
Shader "GHURI/Lit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _HueShift ("Hue shift (turns)", Range(-0.5,0.5)) = 0
        _Sat ("Saturation", Range(0,2)) = 1
        _Sway ("Sway", Float) = 0
        _Emissive ("Emissive (unlit amount)", Range(0,1)) = 0
        _Rim ("Sunset rim", Range(0,2)) = 0.35
        [NoScaleOffset] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0,2)) = 1
        _Spec ("Sun sheen", Range(0,2)) = 0.15
        _Gloss ("Sheen tightness", Range(2,128)) = 18
        _Macro ("Macro variation", Range(0,1)) = 0
        _AO ("Corner darkness", Range(0,1)) = 0.55
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local _NORMALMAP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GhuriBend.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _HueShift;
                half _Sat;
                float _Sway;
                half _Emissive;
                half _Rim;
                float _Cull;
                half _BumpScale;
                half _Spec;
                half _Gloss;
                half _Macro;
                half _AO;
            CBUFFER_END

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            float4 _GH_LightDir;
            float4 _GH_LightColor;
            float4 _GH_AmbSky;
            float4 _GH_AmbGround;
            float4 _GH_FogColor;
            float4 _GH_FogParams;
            float4 _GH_SunColor;
            float4 _GH_SunDir;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float3 viewWS     : TEXCOORD2;
                half   fog        : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                half   ao         : TEXCOORD5;
            #if defined(_NORMALMAP)
                half4  tangentWS  : TEXCOORD6;
            #endif
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                if (_Sway > 0)
                {
                    float w = v.uv2.x * _Sway;
                    ws.z += sin(_Time.y * 3.1 + ws.x * 1.7 + ws.z * 0.6) * 0.12 * w;
                    ws.x += sin(_Time.y * 2.3 + ws.z * 1.3 + ws.x) * 0.05 * w;
                }
                ws = GhuriBend(ws);
                o.positionCS = TransformWorldToHClip(ws);
                o.positionWS = ws;
                o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                o.normalWS = (half3)TransformObjectToWorldNormal(v.normalOS);
                o.ao = (half)saturate(1.0 - v.uv2.y * _AO);
            #if defined(_NORMALMAP)
                o.tangentWS = half4((half3)TransformObjectToWorldDir(v.tangentOS.xyz), (half)(v.tangentOS.w * GetOddNegativeScale()));
            #endif
                o.viewWS = _WorldSpaceCameraPos.xyz - ws;
                float d = length(o.viewWS);
                o.fog = (half)saturate((d - _GH_FogParams.x) / max(_GH_FogParams.y - _GH_FogParams.x, 1.0));
                return o;
            }

            half3 HueSat(half3 c, half turns, half sat)
            {
                // Rotate hue in YIQ space and scale chroma. Cheaper than a trip through HSV and luma stays put.
                half y = dot(c, half3(0.299h, 0.587h, 0.114h));
                half i = dot(c, half3(0.596h, -0.274h, -0.322h));
                half q = dot(c, half3(0.211h, -0.523h, 0.312h));
                half a = turns * 6.2831853h;
                half s = sin(a), k = cos(a);
                half i2 = (i * k - q * s) * sat;
                half q2 = (i * s + q * k) * sat;
                return saturate(half3(y + 0.956h * i2 + 0.621h * q2,
                                      y - 0.272h * i2 - 0.647h * q2,
                                      y - 1.106h * i2 + 1.703h * q2));
            }

            half4 frag (Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                if (_Sway > 0)
                {
                    // Screen-door dissolve for laundry close to the camera, otherwise sliding under a line
                    // fills the screen with cloth. The noise is interleaved gradient noise.
                    float camD = distance(i.positionWS, _WorldSpaceCameraPos.xyz);
                    float keep = saturate((camD - 1.4) / 2.2);
                    float noise = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                    clip(keep - noise);
                }
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb * _Tint.rgb;
                if (_Macro > 0)
                {
                    // same texture, about 8x larger and rotated 90 degrees, used as a slow light/dark and warm/cool variation
                    half3 big = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(i.uv.y, -i.uv.x) * 0.127 + 0.31).rgb;
                    half lum = dot(big, half3(0.33h, 0.34h, 0.33h));
                    albedo *= lerp(1.0h, (lum * 0.9h + 0.6h) * half3(1.04h, 1.0h, 0.95h), _Macro);
                }
                if (_HueShift != 0 || _Sat != 1) albedo = HueSat(albedo, _HueShift, _Sat);

                half3 n = normalize(i.normalWS);
                half flip = IS_FRONT_VFACE(face, 1.0h, -1.0h);
                n *= flip;
            #if defined(_NORMALMAP)
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half3 t = normalize(i.tangentWS.xyz) * flip;
                half3 b = cross(n, t) * i.tangentWS.w;
                n = normalize(t * tn.x + b * tn.y + n * tn.z);
            #endif
                half3 v = (half3)normalize(i.viewWS);
                half3 l = (half3)_GH_LightDir.xyz;

                half wrap = saturate(dot(n, l) * 0.6h + 0.4h);
                half3 amb = lerp((half3)_GH_AmbGround.rgb, (half3)_GH_AmbSky.rgb, n.y * 0.5h + 0.5h);
                half sh = 1.0h;
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                sh = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
            #endif
                // Strong low sun over a weaker sky fill so cast shadows read clearly; the fill gives them their purple tint.
                // Baked AO darkens the fill fully but only takes part of the sun.
                half ao = i.ao;
                half3 lit = albedo * (amb * 0.8h * ao + (half3)_GH_LightColor.rgb * (wrap * wrap * 1.55h) * sh * (0.55h + 0.45h * ao));

                // Blinn sun sheen. With a normal map it breaks up nicely on worn concrete, tiles and painted metal.
                half3 hv = normalize(l + v);
                half spec = pow(saturate(dot(n, hv)), _Gloss) * _Spec * sh * ao;
                lit += (half3)_GH_LightColor.rgb * spec * (0.6h + 0.4h * dot(albedo, half3(0.33h, 0.34h, 0.33h)));

                // warm rim from the low sun ahead of the runner, strongest on silhouettes facing into it
                half fres = 1.0h - saturate(dot(n, v));
                half facingSun = saturate(dot(-v, (half3)_GH_SunDir.xyz) * 0.5h + 0.5h);
                lit += (half3)_GH_SunColor.rgb * (fres * fres * fres) * facingSun * _Rim * (0.4h + 0.6h * sh);

                lit = lerp(lit, albedo, _Emissive);
                half f = i.fog;
                lit = lerp(lit, (half3)_GH_FogColor.rgb, f * (2.0h - f));
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GhuriBend.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _HueShift;
                half _Sat;
                float _Sway;
                half _Emissive;
                half _Rim;
                float _Cull;
                half _BumpScale;
                half _Spec;
                half _Gloss;
                half _Macro;
                half _AO;
            CBUFFER_END

            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = GhuriBend(TransformObjectToWorld(v.positionOS.xyz));
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, n, _LightDirection));
                // clamp to the near plane so casters behind the shadow camera still land in the map
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
