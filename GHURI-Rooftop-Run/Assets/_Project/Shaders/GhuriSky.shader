// GHURI sky: a dome that follows the camera. Gradient from horizon to top, plus a soft sun glow.
Shader "GHURI/Sky"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+500" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            CBUFFER_END

            float4 _GH_SkyTop;
            float4 _GH_SkyHorizon;
            float4 _GH_FogColor;
            float4 _GH_SunDir;
            float4 _GH_SunColor;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * 0.000001;
            #else
                o.positionCS.z = o.positionCS.w * 0.999999;
            #endif
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half t = (half)saturate(d.y);
                half3 c = lerp((half3)_GH_SkyHorizon.rgb, (half3)_GH_SkyTop.rgb, pow(t, 0.55h));
                c = lerp((half3)_GH_FogColor.rgb, c, (half)saturate(d.y * 6.0 + 0.6));
                half s = (half)saturate(dot(d, _GH_SunDir.xyz));
                c += (half3)_GH_SunColor.rgb * (pow(s, 400.0h) * 2.0h + pow(s, 12.0h) * 0.35h);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
