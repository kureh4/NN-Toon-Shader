Shader "Hidden/NNToon/RenderProbeControl"
{
    Properties { _ProbeValue ("Known raw RGBA", Vector) = (0.125, 0.375, 2, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _ProbeValue;
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            float4 frag() : SV_Target { return _ProbeValue; }
            ENDCG
        }
    }
    Fallback Off
}
