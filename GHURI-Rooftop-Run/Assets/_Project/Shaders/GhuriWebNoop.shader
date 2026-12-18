// Empty shader that compiles on every target, WebGL 2 included. During Web builds it temporarily replaces
// three URP shaders that WebGL can't compile (see Editor/WebShaderSwap.cs). Nothing draws with it.
Shader "Hidden/GHURI/WebNoop"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (float4 p : POSITION) : SV_POSITION { return float4(p.xy, 0.5, 1.0); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
