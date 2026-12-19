// GHURI effects. Vertex colour, alpha-blended by default or additive via _DstBlend.
// _Soft turns a quad into a soft round dot (blob shadow, dust); _Ribbon softens trails across their width.
Shader "GHURI/Fx"
{
    Properties
    {
        _Soft ("Soft round", Range(0,1)) = 0
        _Ribbon ("Soft across a trail", Range(0,1)) = 0
        _Add ("Additive glow", Range(0,1)) = 0
        [HideInInspector] _DstBlend ("Dst blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GhuriBend.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Soft;
                float _Ribbon;
                float _Add;
            CBUFFER_END

            float4 _GH_FogColor;
            float4 _GH_FogParams;

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                float3 ws = GhuriBend(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(ws);
                o.color = v.color;
                o.uv = v.uv;
                float d = distance(ws, _WorldSpaceCameraPos.xyz);
                o.fog = (half)saturate((d - _GH_FogParams.x) / max(_GH_FogParams.y - _GH_FogParams.x, 1.0));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half4 c = i.color;
                half r = (half)length(i.uv * 2.0 - 1.0);
                half soft = saturate(1.0h - r);
                c.a *= lerp(1.0h, soft * soft * (3.0h - 2.0h * soft), (half)_Soft);
                // trails get a bright core that falls off towards both edges
                half across = saturate(1.0h - abs((half)i.uv.y * 2.0h - 1.0h));
                c.a *= lerp(1.0h, across * across, (half)_Ribbon);
                // Blended effects take on the haze colour with distance. Additive ones would brighten
                // the fog that way, so they just dim out instead.
                c.rgb = lerp(lerp(c.rgb, (half3)_GH_FogColor.rgb, i.fog), c.rgb * (1.0h - i.fog), (half)_Add);
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
