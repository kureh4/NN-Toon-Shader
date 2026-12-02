#ifndef NN_DETAIL_INCLUDED
#define NN_DETAIL_INCLUDED
void NNDetailApplyColor(inout float3 rgb, float2 uv, float mask)
{
    float weight = mask * _NNDetailIntensity;
    if (weight > 0.0)
    {
        float3 detail = LIL_SAMPLE_2D(_NNDetailTex, sampler_MainTex, uv * _NNDetailTex_ST.xy + _NNDetailTex_ST.zw).rgb;
        rgb *= lerp(float3(1,1,1), detail * _NNDetailTint.rgb * _NNDetailBrightness * unity_ColorSpaceDouble.rgb, weight);
    }
}
float3 NNDetailApplyNormal(float3 baseNormal, float2 uv, float mask)
{
    float3 detail = lilUnpackNormalScale(LIL_SAMPLE_2D(_NNDetailNormalMap, sampler_MainTex, uv * _NNDetailNormalMap_ST.xy + _NNDetailNormalMap_ST.zw), mask * _NNDetailNormalScale);
    return lilBlendNormal(baseNormal, detail);
}
#endif
