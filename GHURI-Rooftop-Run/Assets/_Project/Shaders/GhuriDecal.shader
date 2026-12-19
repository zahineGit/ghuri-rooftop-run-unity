// GHURI decal, used for wall graffiti and the rooftop grime layer (moss, stains, dirt, tinted by vertex colour).
// Blended over the surface and lit by the same day-cycle sun and sky as GHURI/Lit, but without normal
// mapping since the wall underneath already has the relief. Fogged, and takes the sun's shadow.
Shader "GHURI/Decal"
{
    Properties
    {
        _MainTex ("Decal (alpha)", 2D) = "white" {}
        _Fade ("Paint fade", Range(0,1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GhuriBend.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Fade;
            CBUFFER_END

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            float4 _GH_LightDir;
            float4 _GH_LightColor;
            float4 _GH_AmbSky;
            float4 _GH_AmbGround;
            float4 _GH_FogColor;
            float4 _GH_FogParams;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fog : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = GhuriBend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(ws);
                o.positionWS = ws;
                o.uv = v.uv;
                o.color = v.color;
                o.normalWS = (half3)TransformObjectToWorldNormal(v.normalOS);
                float d = length(_WorldSpaceCameraPos.xyz - ws);
                o.fog = (half)saturate((d - _GH_FogParams.x) / max(_GH_FogParams.y - _GH_FogParams.x, 1.0));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                half3 n = normalize(i.normalWS);
                // wrapped diffuse so paint on walls angled away from the sun doesn't go flat black
                half wrap = saturate(dot(n, (half3)_GH_LightDir.xyz) * 0.6h + 0.4h);
                half3 amb = lerp((half3)_GH_AmbGround.rgb, (half3)_GH_AmbSky.rgb, n.y * 0.5h + 0.5h);
                half sh = 1.0h;
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                sh = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
            #endif
                half3 lit = c.rgb * (amb * 0.8h + (half3)_GH_LightColor.rgb * (wrap * wrap * 1.55h) * sh);
                half f = i.fog;
                lit = lerp(lit, (half3)_GH_FogColor.rgb, f * (2.0h - f));
                return half4(lit, c.a * _Fade);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
