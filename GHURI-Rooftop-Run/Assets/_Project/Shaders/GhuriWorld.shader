// GHURI world shader. Vertex-coloured, untextured low poly, lit per vertex from the day-cycle globals.
// Nearly every model shares this one material. Vertex alpha marks window glass that glows at night.
// Set _Sway above 0 for the laundry cloth; uv.y holds how much each vertex sways.
Shader "GHURI/World"
{
    Properties
    {
        _Sway ("Sway", Float) = 0
        _Emissive ("Emissive (unlit amount)", Range(0,1)) = 0
        _Glow ("HDR glow (blooms)", Range(0,4)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GhuriBend.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Sway;
                float _Emissive;
                float _Glow;
            CBUFFER_END

            float4 _GH_LightDir;
            float4 _GH_LightColor;
            float4 _GH_AmbSky;
            float4 _GH_AmbGround;
            float4 _GH_FogColor;
            float4 _GH_FogParams;   // x = start, y = end
            float4 _GH_WindowColor;
            float  _GH_Night;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3  color      : COLOR;
                half   fog        : TEXCOORD0;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                if (_Sway > 0)
                {
                    float w = v.uv.y * _Sway;
                    ws.z += sin(_Time.y * 3.1 + ws.x * 1.7 + ws.z * 0.6) * 0.10 * w;
                    ws.x += sin(_Time.y * 2.3 + ws.z * 1.3) * 0.05 * w;
                }
                ws = GhuriBend(ws);
                o.positionCS = TransformWorldToHClip(ws);

                half3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                half ndl = saturate(dot(n, (half3)_GH_LightDir.xyz));
                // hemisphere ambient, ground colour below and sky colour above
                half3 amb = lerp((half3)_GH_AmbGround.rgb, (half3)_GH_AmbSky.rgb, n.y * 0.5h + 0.5h);
                half3 lit = v.color.rgb * (amb + (half3)_GH_LightColor.rgb * ndl);
                lit = lerp(lit, v.color.rgb, (half)_Emissive);
                lit *= 1.0h + (half)_Glow;
                lit += v.color.a * (half)_GH_Night * (half3)_GH_WindowColor.rgb;
                o.color = lit;

                float d = distance(ws, _WorldSpaceCameraPos.xyz);
                o.fog = (half)saturate((d - _GH_FogParams.x) / max(_GH_FogParams.y - _GH_FogParams.x, 1.0));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half f = i.fog;
                // ease-out curve so fog builds quickly and then levels off near the far end
                half3 c = lerp(i.color, (half3)_GH_FogColor.rgb, f * (2.0h - f));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
