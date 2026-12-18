// A do-nothing shader that compiles everywhere, WebGL 2 included. Stands in for three URP shaders WebGL
// cannot run during Web builds (see Editor/WebShaderSwap.cs); nothing ever draws with it on the web.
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
