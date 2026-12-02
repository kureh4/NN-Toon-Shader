// Ported from Poiyomi Toon 10.0.31 (Copyright (c) 2026 Poiyomi Labs, MIT).
// Namespaced identifiers only; equations from the original source retained.
#ifndef NN_POI_CHROMATIZE_INCLUDED
#define NN_POI_CHROMATIZE_INCLUDED
float3 NNPoi_linear_srgb_to_oklab(float3 c)
{
	float l = 0.4122214708 * c.x + 0.5363325363 * c.y + 0.0514459929 * c.z;
	float m = 0.2119034982 * c.x + 0.6806995451 * c.y + 0.1073969566 * c.z;
	float s = 0.0883024619 * c.x + 0.2817188376 * c.y + 0.6299787005 * c.z;
	
	float l_ = pow(l, 1.0 / 3.0);
	float m_ = pow(m, 1.0 / 3.0);
	float s_ = pow(s, 1.0 / 3.0);
	
	return float3(
	0.2104542553 * l_ + 0.7936177850 * m_ - 0.0040720468 * s_,
	1.9779984951 * l_ - 2.4285922050 * m_ + 0.4505937099 * s_,
	0.0259040371 * l_ + 0.7827717662 * m_ - 0.8086757660 * s_
	);
}

float3 NNPoi_oklab_to_linear_srgb(float3 c)
{
	float l_ = c.x + 0.3963377774 * c.y + 0.2158037573 * c.z;
	float m_ = c.x - 0.1055613458 * c.y - 0.0638541728 * c.z;
	float s_ = c.x - 0.0894841775 * c.y - 1.2914855480 * c.z;
	
	float l = l_ * l_ * l_;
	float m = m_ * m_ * m_;
	float s = s_ * s_ * s_;
	
	return float3(
	+ 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
	- 1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
	- 0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s
	);
}

half3 NNPoiApplyChromatize(half3 linearColor, half chromatize)
{
	float minRgb = min(linearColor.r, min(linearColor.g, linearColor.b));
	float maxRgb = max(linearColor.r, max(linearColor.g, linearColor.b));
	float rangeRgb = maxRgb - minRgb;
	float3 saturatedRef = (rangeRgb > 0.0001) ? (linearColor - minRgb) / rangeRgb : float3(1, 0, 0);
	float3 saturatedOklab = NNPoi_linear_srgb_to_oklab(saturatedRef);
	float maxChroma = length(saturatedOklab.yz);
	
	float3 oklab = NNPoi_linear_srgb_to_oklab(linearColor);
	float chroma = length(oklab.yz);
	float hue = atan2(oklab.z, oklab.y);
	chroma = min(chroma * (1.0 + chromatize), maxChroma);
	oklab.y = chroma * cos(hue);
	oklab.z = chroma * sin(hue);
	return NNPoi_oklab_to_linear_srgb(oklab);
}

// lilToon adapter: preserve alpha, use existing main color adjustment result.
// Avoid passing negative input to fractional powers. No change at zero.
float3 NNPoiChromatizeMain(float3 rgb, float amount)
{
    if (amount == 0.0) return rgb;
    #if defined(LIL_COLORSPACE_GAMMA)
        float3 linearColor = lilSRGBToLinear(max(rgb, 0.0));
        return lilLinearToSRGB(NNPoiApplyChromatize(linearColor, amount));
    #else
        return NNPoiApplyChromatize(max(rgb, 0.0), amount);
    #endif
}

// Poiyomi Toon 10.0.31: OKLab hue shift/select (source formula, renamed symbols).
half3 NNPoiHueShiftOKLab(half3 color, half shift, half selectOrShift)
{
	float3 oklab = NNPoi_linear_srgb_to_oklab(color);
	float chroma = length(oklab.yz);
	
	oklab.y = selectOrShift > 0.5 ? oklab.y : chroma;
	oklab.z = selectOrShift > 0.5 ? oklab.z : 0;
	float s, c;
	sincos(shift * 6.283185307179586, s, c);
	oklab.yz = float2(c * oklab.y - s * oklab.z, s * oklab.y + c * oklab.z);
	
	return NNPoi_oklab_to_linear_srgb(oklab);
}

// NN adapter: Unity time in seconds; rotation mode with zero shift is an exact no-op.
float3 NNPoiHueMain(float3 rgb, float enabled, float shift, float speed, float selectOrShift)
{
    if (enabled < 0.5) return rgb;
    if (selectOrShift > 0.5 && shift == 0.0 && speed == 0.0) return rgb;
    #if defined(LIL_WITHOUT_ANIMATION)
        float turn = frac(shift);
        if (selectOrShift > 0.5 && turn == 0.0) return rgb;
    #else
        float turn = frac(shift + speed * _Time.y);
    #endif
    #if defined(LIL_COLORSPACE_GAMMA)
        float3 linearColor = lilSRGBToLinear(max(rgb, 0.0));
        return lilLinearToSRGB(max(NNPoiHueShiftOKLab(linearColor, turn, selectOrShift), 0.0));
    #else
        return NNPoiHueShiftOKLab(max(rgb, 0.0), turn, selectOrShift);
    #endif
}

// Poiyomi Toon v10.0.31, RGBABlendColor and customBlend (MIT).
// All nine discrete RGB modes, adapted to lilToon. Existing IDs and outer
// mask * color alpha lerp are preserved. No fractional mode interpolation.
// Poiyomi source blob: 3f8144204f1620d75d8f913858f318d43b1cae86.
float NNPoiOverlayComponent(float b, float c)
{
    return b < 0.5 ? (2.0 * b * c) : (1.0 - 2.0 * (1.0 - b) * (1.0 - c));
}
float3 NNPoiRGBAColor(float3 baseColor, float mask, float4 color, float mode)
{
    float alpha = mask * saturate(color.a);
    if (alpha <= 0.0) return baseColor;
    float3 mixed = color.rgb;
    if (mode == 1.0) mixed = min(baseColor, color.rgb);
    else if (mode == 2.0) mixed = baseColor * color.rgb;
    else if (mode == 5.0) mixed = max(baseColor, color.rgb);
    else if (mode == 6.0) mixed = 1.0 - (1.0 - baseColor) * (1.0 - color.rgb);
    else if (mode == 7.0) mixed = max(baseColor - color.rgb, 0.0);
    else if (mode == 8.0) mixed = baseColor + color.rgb;
    else if (mode == 9.0) mixed = float3(NNPoiOverlayComponent(baseColor.r, color.r), NNPoiOverlayComponent(baseColor.g, color.g), NNPoiOverlayComponent(baseColor.b, color.b));
    else if (mode == 20.0) mixed = baseColor + baseColor * color.rgb;
    return lerp(baseColor, mixed, alpha);
}
// Shared layer sampling for Forward, Meta and opt-in Baker. Keep original arithmetic.
#define NN_POI_LAYER_TINT(tint, mask, tex, st, weight, uv) \
    if (_NNPoiRGBATextureEnabled > 0.5 && (weight) > 0.0 && (mask) > 0.0 && (tint).a > 0.0) { \
        float4 nnSharedLayer = LIL_SAMPLE_2D(tex, sampler_MainTex, (uv) * (st).xy + (st).zw); \
        tint *= lerp(float4(1,1,1,1), nnSharedLayer, saturate(weight)); \
    }
#endif
