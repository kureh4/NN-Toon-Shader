#ifndef NN_GLOBAL_MASK_INCLUDED
#define NN_GLOBAL_MASK_INCLUDED
// Static UV0, shared sampler_MainTex. One read per requested slot per invocation.
// Channel 0 is disabled. Invalid/fractional values also fall back to disabled.
int NNGlobalSelector(float selector)
{
    if (!(selector >= 1.0 && selector <= 16.0) || selector != floor(selector)) return 0;
    return (int)selector;
}
float NNGlobalRead(int selector, float4 a, float4 b, float4 c, float4 d)
{
    if (selector == 0) return 1.0;
    int index = selector - 1;
    int slot = index / 4;
    int channel = index - slot * 4;
    float4 v = slot == 0 ? a : slot == 1 ? b : slot == 2 ? c : d;
    return channel == 0 ? v.r : channel == 1 ? v.g : channel == 2 ? v.b : v.a;
}
float NNGlobalBlend(float localMask, float globalMask, float mode)
{
    float v = localMask;
    if (mode == 0.0) v = globalMask;
    else if (mode == 1.0) v = localMask - globalMask;
    else if (mode == 2.0) v = localMask * globalMask;
    else if (mode == 3.0) v = globalMask > 0.00001 ? localMask / globalMask : localMask;
    else if (mode == 4.0) v = min(localMask, globalMask);
    else if (mode == 5.0) v = max(localMask, globalMask);
    else if (mode == 6.0) v = (localMask + globalMask) * 0.5;
    else if (mode == 7.0) v = localMask + globalMask;
    return saturate(v);
}
bool NNGlobalNeedsSlot(int a, int b, int slot)
{
    return (a > slot * 4 && a <= slot * 4 + 4) || (b > slot * 4 && b <= slot * 4 + 4);
}
void NNGlobalColorWeights(float2 uv, out float chroma, out float hue)
{
    chroma = 1.0;
    hue = 1.0;
    UNITY_BRANCH
    if (_NNGlobalMaskEnabled <= 0.5) return;
    int a = _NNPoiChromatize != 0.0 ? NNGlobalSelector(_NNGlobalMaskChromaChannel) : 0;
    int b = _NNPoiHueEnabled > 0.5 ? NNGlobalSelector(_NNGlobalMaskHueChannel) : 0;
    float4 m0 = 1, m1 = 1, m2 = 1, m3 = 1;
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,0)) m0 = LIL_SAMPLE_2D(_NNGlobalMask0, sampler_MainTex, uv * _NNGlobalMask0_ST.xy + _NNGlobalMask0_ST.zw);
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,1)) m1 = LIL_SAMPLE_2D(_NNGlobalMask1, sampler_MainTex, uv * _NNGlobalMask1_ST.xy + _NNGlobalMask1_ST.zw);
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,2)) m2 = LIL_SAMPLE_2D(_NNGlobalMask2, sampler_MainTex, uv * _NNGlobalMask2_ST.xy + _NNGlobalMask2_ST.zw);
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,3)) m3 = LIL_SAMPLE_2D(_NNGlobalMask3, sampler_MainTex, uv * _NNGlobalMask3_ST.xy + _NNGlobalMask3_ST.zw);
    if (a != 0) chroma = NNGlobalBlend(_NNGlobalMaskChromaLocal, NNGlobalRead(a,m0,m1,m2,m3), _NNGlobalMaskChromaBlend);
    if (b != 0) hue = NNGlobalBlend(_NNGlobalMaskHueLocal, NNGlobalRead(b,m0,m1,m2,m3), _NNGlobalMaskHueBlend);
}
#endif
