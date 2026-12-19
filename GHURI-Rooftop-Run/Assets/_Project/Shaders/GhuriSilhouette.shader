// GHURI skyline silhouettes. Unlit and tinted by the day cycle, all done per vertex.
// Vertex colour r is layer depth (0 near, 1 far) and a masks the windows that light up at night.
Shader "GHURI/Silhouette"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+400" }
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
            CBUFFER_END

            float4 _GH_SilColor;
            float4 _GH_FogColor;
            float4 _GH_WindowColor;
            float  _GH_Night;

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : COLOR; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(GhuriBend(TransformObjectToWorld(v.positionOS.xyz)));
                half depth = (half)v.color.r;
                // farther layers sink further into the fog colour, and their windows glow less
                half3 c = lerp((half3)_GH_SilColor.rgb, (half3)_GH_FogColor.rgb, 0.18h + depth * 0.55h);
                c += (half)v.color.a * (half)_GH_Night * (half3)_GH_WindowColor.rgb * (1.0h - depth * 0.6h);
                o.color = c;
                return o;
            }

            half4 frag (Varyings i) : SV_Target { return half4(i.color, 1); }
            ENDHLSL
        }
    }
    Fallback Off
}
