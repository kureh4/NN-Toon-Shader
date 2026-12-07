#ifndef NN_GLOBAL_MASK_INCLUDED
#define NN_GLOBAL_MASK_INCLUDED
// Static UV0, shared sampler_MainTex. One read per requested slot per invocation.
// Hotfix: only slots 1-3 are sampled; 4R-4A are reserved, not remapped.
// Channel 0, invalid/fractional values and reserved selectors fall back to no masking.
int NNGlobalSelector(float selector)
{
    #if defined(NN_GLOBAL_MASK_ARRAY_PILOT)
        if (!(selector >= 1.0 && selector <= 16.0) || selector != floor(selector)) return 0;
    #else
        if (!(selector >= 1.0 && selector <= 12.0) || selector != floor(selector)) return 0;
    #endif
    return (int)selector;
}
float NNGlobalRead(int selector, float4 a, float4 b, float4 c)
{
    if (selector == 0) return 1.0;
    int index = selector - 1;
    int slot = index < 4 ? 0 : index < 8 ? 1 : 2;
    int channel = index - slot * 4;
    float4 v = slot == 0 ? a : slot == 1 ? b : c;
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
#if defined(NN_GLOBAL_MASK_ARRAY_PILOT)
int NNGlobalArraySlot(int selector)
{
    int index = selector - 1;
    return index < 4 ? 0 : index < 8 ? 1 : index < 12 ? 2 : 3;
}
float NNGlobalArrayChannel(int selector, float4 value)
{
    int channel = selector - 1 - NNGlobalArraySlot(selector) * 4;
    return channel == 0 ? value.r : channel == 1 ? value.g : channel == 2 ? value.b : value.a;
}
float4 NNGlobalArraySample(float2 uv, int slot)
{
    float4 st = slot == 0 ? _NNGlobalMask0_ST : slot == 1 ? _NNGlobalMask1_ST : slot == 2 ? _NNGlobalMask2_ST : _NNGlobalMask3_ST;
    return LIL_SAMPLE_2D_ARRAY(_NNGlobalMaskArray, sampler_MainTex, uv * st.xy + st.zw, slot);
}
#endif
// A fragment-local cache for two emission layers. No texture or uniform is added.
// Both layers use identical UV0/ST and sampler; reuse the whole RGBA sample.
struct NNGlobalEmissionCache
{
    int slot;
    float4 value;
};
float4 NNGlobalEmissionSample(float2 uv, int slot)
{
    #if defined(NN_GLOBAL_MASK_ARRAY_PILOT)
        return NNGlobalArraySample(uv, slot);
    #else
        UNITY_BRANCH
        if (slot == 0) return LIL_SAMPLE_2D(_NNGlobalMask0, sampler_MainTex, uv * _NNGlobalMask0_ST.xy + _NNGlobalMask0_ST.zw);
        if (slot == 1) return LIL_SAMPLE_2D(_NNGlobalMask1, sampler_MainTex, uv * _NNGlobalMask1_ST.xy + _NNGlobalMask1_ST.zw);
        return LIL_SAMPLE_2D(_NNGlobalMask2, sampler_MainTex, uv * _NNGlobalMask2_ST.xy + _NNGlobalMask2_ST.zw);
    #endif
}
float NNGlobalEmissionWeightCached(float localMask, float2 uv, float selector, float blend, inout NNGlobalEmissionCache cache)
{
    UNITY_BRANCH
    if (_NNGlobalMaskEnabled <= 0.5) return localMask;
    int s = NNGlobalSelector(selector);
    UNITY_BRANCH
    if (s == 0) return localMask;
    int slot = (s-1) / 4;
    UNITY_BRANCH
    if (cache.slot != slot)
    {
        cache.value = NNGlobalEmissionSample(uv, slot);
        cache.slot = slot;
    }
    #if defined(NN_GLOBAL_MASK_ARRAY_PILOT)
        float globalMask = NNGlobalArrayChannel(s, cache.value);
    #else
        float globalMask = NNGlobalRead(s, cache.value, cache.value, cache.value);
    #endif
    return NNGlobalBlend(localMask, globalMask, blend);
}
// Preserve the independent entry point for other passes.
float NNGlobalEmissionWeight(float localMask, float2 uv, float selector, float blend)
{
    NNGlobalEmissionCache cache;
    cache.slot = -1;
    cache.value = 1;
    return NNGlobalEmissionWeightCached(localMask, uv, selector, blend, cache);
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
    #if defined(NN_GLOBAL_MASK_ARRAY_PILOT)
    // A single bound array; reuse a sample when both effects select the same slice.
    float4 mA = 1;
    int slotA = -1;
    UNITY_BRANCH
    if (a != 0)
    {
        slotA = NNGlobalArraySlot(a);
        mA = NNGlobalArraySample(uv, slotA);
        chroma = NNGlobalBlend(_NNGlobalMaskChromaLocal, NNGlobalArrayChannel(a,mA), _NNGlobalMaskChromaBlend);
    }
    UNITY_BRANCH
    if (b != 0)
    {
        int slotB = NNGlobalArraySlot(b);
        float4 mB = mA;
        UNITY_BRANCH
        if (slotB != slotA) mB = NNGlobalArraySample(uv,slotB);
        hue = NNGlobalBlend(_NNGlobalMaskHueLocal, NNGlobalArrayChannel(b,mB), _NNGlobalMaskHueBlend);
    }
    #else
    float4 m0 = 1, m1 = 1, m2 = 1;
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,0)) m0 = LIL_SAMPLE_2D(_NNGlobalMask0, sampler_MainTex, uv * _NNGlobalMask0_ST.xy + _NNGlobalMask0_ST.zw);
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,1)) m1 = LIL_SAMPLE_2D(_NNGlobalMask1, sampler_MainTex, uv * _NNGlobalMask1_ST.xy + _NNGlobalMask1_ST.zw);
    UNITY_BRANCH
    if (NNGlobalNeedsSlot(a,b,2)) m2 = LIL_SAMPLE_2D(_NNGlobalMask2, sampler_MainTex, uv * _NNGlobalMask2_ST.xy + _NNGlobalMask2_ST.zw);
    if (a != 0) chroma = NNGlobalBlend(_NNGlobalMaskChromaLocal, NNGlobalRead(a,m0,m1,m2), _NNGlobalMaskChromaBlend);
    if (b != 0) hue = NNGlobalBlend(_NNGlobalMaskHueLocal, NNGlobalRead(b,m0,m1,m2), _NNGlobalMaskHueBlend);
    #endif
}
#endif
