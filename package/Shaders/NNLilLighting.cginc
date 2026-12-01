// Adapted from lilToon 2.4.1, MIT, lil_common_functions.hlsl and lil_common_macro.hlsl. See LICENSES.
float _NNLilLighting, _NNLightMinLimit, _NNLightMaxLimit, _NNMonochromeLighting, _NNAsUnlit;
float NNLilGray(float3 rgb)
{
    return dot(rgb, float3(1.0/3.0, 1.0/3.0, 1.0/3.0));
}
float3 NNCorrectLilLight(float3 lightColor)
{
    lightColor = clamp(lightColor, _NNLightMinLimit, _NNLightMaxLimit); 
        lightColor = lerp(lightColor, NNLilGray(lightColor), _NNMonochromeLighting); 
        lightColor = lerp(lightColor, 1.0, _NNAsUnlit);
    return lightColor;
}
