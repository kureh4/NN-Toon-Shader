#ifndef LIL_PASS_FORWARD_NORMAL_INCLUDED
#define LIL_PASS_FORWARD_NORMAL_INCLUDED

#include "lil_common.hlsl"
#include "lil_common_appdata.hlsl"

//------------------------------------------------------------------------------------------------------------------------------
// Structure
#if !defined(LIL_CUSTOM_V2F_MEMBER)
    #define LIL_CUSTOM_V2F_MEMBER(id0,id1,id2,id3,id4,id5,id6,id7)
#endif

#if defined(LIL_OUTLINE)
    #define LIL_V2F_POSITION_CS
    #define LIL_V2F_PACKED_TEXCOORD01
    #define LIL_V2F_PACKED_TEXCOORD23
    #if defined(LIL_V2F_FORCE_POSITION_OS) || defined(LIL_SHOULD_POSITION_OS) || defined(LIL_FEATURE_IDMASK)
        #define LIL_V2F_POSITION_OS
    #endif
    #define LIL_V2F_POSITION_WS
    #define LIL_V2F_NORMAL_WS
    #if !defined(LIL_PASS_FORWARDADD)
        #define LIL_V2F_LIGHTCOLOR
        #if defined(LIL_FEATURE_OUTLINE_RECEIVE_SHADOW)
            #define LIL_V2F_SHADOW
        #endif
    #endif
    #define LIL_V2F_VERTEXLIGHT_FOG

    struct v2f
    {
        float4 positionCS   : SV_POSITION;
        float4 uv01         : TEXCOORD0;
        float4 uv23         : TEXCOORD1;
        #if defined(LIL_V2F_POSITION_OS)
            float4 positionOSdissolve   : TEXCOORD2;
        #endif
        #if defined(LIL_V2F_POSITION_WS)
            float3 positionWS   : TEXCOORD3;
        #endif
        #if defined(LIL_V2F_NORMAL_WS)
            LIL_VECTOR_INTERPOLATION float3 normalWS     : TEXCOORD4;
        #endif
        LIL_LIGHTCOLOR_COORDS(5)
        LIL_VERTEXLIGHT_FOG_COORDS(6)
        #if defined(LIL_V2F_SHADOW)
            LIL_SHADOW_COORDS(7)
        #endif
        LIL_CUSTOM_V2F_MEMBER(8,9,10,11,12,13,14,15)
        LIL_VERTEX_INPUT_INSTANCE_ID
        LIL_VERTEX_OUTPUT_STEREO
    };
#else
    #define LIL_V2F_POSITION_CS
    #define LIL_V2F_PACKED_TEXCOORD01
    #define LIL_V2F_PACKED_TEXCOORD23
    #if defined(LIL_V2F_FORCE_POSITION_OS) || defined(LIL_SHOULD_POSITION_OS) || defined(LIL_FEATURE_IDMASK)
        #define LIL_V2F_POSITION_OS
    #endif
    #define LIL_V2F_POSITION_WS
    #define LIL_V2F_NORMAL_WS
    #if defined(LIL_V2F_FORCE_TANGENT) || defined(LIL_SHOULD_TBN)
        #define LIL_V2F_TANGENT_WS
    #endif
    #if !defined(LIL_PASS_FORWARDADD)
        #define LIL_V2F_LIGHTCOLOR
        #define LIL_V2F_LIGHTDIRECTION
        #if defined(LIL_BRP) || defined(LIL_HDRP)
            #define LIL_V2F_INDLIGHTCOLOR
        #endif
        #if defined(LIL_FEATURE_SHADOW) || defined(LIL_FEATURE_BACKLIGHT)
            #define LIL_V2F_SHADOW
        #endif
    #endif
    #define LIL_V2F_VERTEXLIGHT_FOG

    struct v2f
    {
        float4 positionCS   : SV_POSITION;
        float4 uv01         : TEXCOORD0;
        float4 uv23         : TEXCOORD1;
        #if defined(LIL_V2F_POSITION_OS)
            float4 positionOSdissolve   : TEXCOORD2;
        #endif
        #if defined(LIL_V2F_POSITION_WS)
            float3 positionWS   : TEXCOORD3;
        #endif
        #if defined(LIL_V2F_NORMAL_WS)
            LIL_VECTOR_INTERPOLATION float3 normalWS     : TEXCOORD4;
        #endif
        #if defined(LIL_V2F_TANGENT_WS)
            LIL_VECTOR_INTERPOLATION float4 tangentWS    : TEXCOORD5;
        #endif
        LIL_LIGHTCOLOR_COORDS(6)
        LIL_LIGHTDIRECTION_COORDS(7)
        LIL_INDLIGHTCOLOR_COORDS(8)
        LIL_VERTEXLIGHT_FOG_COORDS(9)
        #if defined(LIL_V2F_SHADOW)
            LIL_SHADOW_COORDS(10)
        #endif
        LIL_CUSTOM_V2F_MEMBER(11,12,13,14,15,16,17,18)
        LIL_VERTEX_INPUT_INSTANCE_ID
        LIL_VERTEX_OUTPUT_STEREO
    };
#endif

//------------------------------------------------------------------------------------------------------------------------------
// Shader
#include "lil_common_vert.hlsl"
#include "lil_common_frag.hlsl"
#if defined(NN_GLOBAL_EMISSION_SHARED_CACHE) && !defined(LIL_PASS_FORWARDADD) && !defined(NN_OPT_NO_RGBA_NORMAL) && !defined(NN_OPT_NO_RGBA_EMISSION)
    // Hidden diagnostic override: 0 keeps the optimized path, 1 forces independent sampling.
    float _NNRGBAForceSeparateMask;
#endif

// NN alpha.34 pilot: VRChat camera and mirror modes. No texture or sampler bindings.
#if defined(NN_OPAQUE_VISIBILITY_PILOT) && defined(LIL_BRP)
float _VRChatMirrorMode;
float _VRChatCameraMode;
float _NNVisibilityEnabled;
float _NNVisibilityNormal;
float _NNVisibilityMirrorVR;
float _NNVisibilityMirrorDesktop;
float _NNVisibilityCameraVR;
float _NNVisibilityCameraDesktop;
float _NNVisibilityScreenshot;

void NNApplyCameraVisibility()
{
    if (_NNVisibilityEnabled > 0.5)
    {
        bool hidden =
            (_VRChatMirrorMode == 0.0 && _VRChatCameraMode == 0.0 && _NNVisibilityNormal < 0.5) ||
            (_VRChatMirrorMode == 1.0 && _NNVisibilityMirrorVR < 0.5) ||
            (_VRChatMirrorMode == 2.0 && _NNVisibilityMirrorDesktop < 0.5) ||
            (_VRChatCameraMode == 1.0 && _NNVisibilityCameraVR < 0.5) ||
            (_VRChatCameraMode == 2.0 && _NNVisibilityCameraDesktop < 0.5) ||
            (_VRChatCameraMode == 3.0 && _NNVisibilityScreenshot < 0.5);
        if (hidden) clip(-1.0);
    }
}
#endif

float4 frag(v2f input LIL_VFACE(facing)) : SV_Target
{
    //------------------------------------------------------------------------------------------------------------------------------
    // Initialize
    LIL_FORCE_SCENE_LIGHT;
    LIL_SETUP_INSTANCE_ID(input);
    LIL_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    #if defined(NN_OPAQUE_VISIBILITY_PILOT) && defined(LIL_BRP)
        NNApplyCameraVisibility();
    #endif
    lilFragData fd = lilInitFragData();

    // For VRCLV
    #if defined(LIL_BRP) && defined(LIL_PASS_FORWARD) && defined(VRC_LIGHT_VOLUMES_INCLUDED) && (defined(LIL_INPUT_OPTIMIZED) || defined(LIL_MULTI))
        if(_UdonLightVolumeEnabled)
        {
            lilVertexPositionInputs vertexInput = lilGetVertexPositionInputsFromWS(input.positionWS);
            lilVertexNormalInputs vertexNormalInput = lilGetVertexNormalInputsFromWS(input.normalWS);
            LIL_UNPACK_TEXCOORD1(input,fd);
            #define input fd
            LIL_CALC_MAINLIGHT(vertexInput, lightdataInput);
            #undef input
            #if defined(LIL_V2F_LIGHTCOLOR)
                input.lightColor     = lightdataInput.lightColor;
            #endif
            #if defined(LIL_V2F_LIGHTDIRECTION)
                input.lightDirection = lightdataInput.lightDirection;
            #endif
            #if defined(LIL_V2F_INDLIGHTCOLOR)
                input.indLightColor  = lightdataInput.indLightColor;
            #endif
        }
    #endif

    BEFORE_UNPACK_V2F
    OVERRIDE_UNPACK_V2F
    LIL_COPY_VFACE(fd.facing);
    LIL_GET_HDRPDATA(input,fd);
    #if defined(LIL_V2F_SHADOW) || defined(LIL_PASS_FORWARDADD)
        LIL_LIGHT_ATTENUATION(fd.attenuation, input);
    #endif

    LIL_GET_LIGHTING_DATA(input,fd);

    //------------------------------------------------------------------------------------------------------------------------------
    // UDIM Discard
    #if defined(LIL_FEATURE_UDIMDISCARD)
        OVERRIDE_UDIMDISCARD
    #endif
    
    //------------------------------------------------------------------------------------------------------------------------------
    // View Direction
    #if defined(LIL_V2F_POSITION_WS)
        LIL_GET_POSITION_WS_DATA(input,fd);
    #endif
    #if defined(LIL_V2F_NORMAL_WS) && defined(LIL_V2F_TANGENT_WS)
        LIL_GET_TBN_DATA(input,fd);
    #endif
    #if defined(LIL_V2F_NORMAL_WS) && defined(LIL_V2F_TANGENT_WS) && defined(LIL_V2F_POSITION_WS)
        LIL_GET_PARALLAX_DATA(input,fd);
    #endif

    //------------------------------------------------------------------------------------------------------------------------------
    // Apply Matelial & Lighting
    #if defined(LIL_OUTLINE)
        //------------------------------------------------------------------------------------------------------------------------------
        // UV
        BEFORE_ANIMATE_OUTLINE_UV
        OVERRIDE_ANIMATE_OUTLINE_UV
        BEFORE_CALC_DDX_DDY
        OVERRIDE_CALC_DDX_DDY

        //------------------------------------------------------------------------------------------------------------------------------
        // Normal
        #if defined(LIL_V2F_NORMAL_WS)
            fd.N = normalize(input.normalWS);
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Main Color
        BEFORE_OUTLINE_COLOR
        OVERRIDE_OUTLINE_COLOR
        #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)
            if (_NNPoiOutlineEnabled > 0.5)
            {
                NN_POI_MAIN_CHROMATIZE
                NN_POI_MAIN_EXTENSIONS
            }
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Alpha Mask
        BEFORE_ALPHAMASK
        #if defined(LIL_FEATURE_ALPHAMASK) && LIL_RENDER != 0
            OVERRIDE_ALPHAMASK
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Dissolve
        BEFORE_DISSOLVE
        #if defined(LIL_FEATURE_DISSOLVE) && LIL_RENDER != 0
            float dissolveAlpha = 0.0;
            if (fd.dissolveActive)
            {
                float priorAlpha = fd.col.a;
                fd.col.a = 1.0f;
                OVERRIDE_DISSOLVE
                if (fd.dissolveInvert)
                {
                    fd.col.a = 1.0f - fd.col.a;
                }
                
                fd.col.a *= priorAlpha;
            }
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Dither
        BEFORE_DITHER
        #if defined(LIL_FEATURE_DITHER) && LIL_RENDER == 1
            OVERRIDE_DITHER
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Alpha
        #if LIL_RENDER == 0
            // Opaque
            fd.col.a = 1.0;
        #elif LIL_RENDER == 1
            // Cutout
            fd.col.a = saturate((fd.col.a - _Cutoff) / max(fwidth(fd.col.a), 0.0001) + 0.5);
            if(fd.col.a == 0) discard;
        #elif LIL_RENDER == 2 && !defined(LIL_REFRACTION)
            // Transparent
            clip(fd.col.a - _Cutoff);
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Depth Fade
        BEFORE_DEPTH_FADE
        #if defined(LIL_FEATURE_DEPTH_FADE) && LIL_RENDER == 2 && !defined(LIL_REFRACTION)
            OVERRIDE_DEPTH_FADE
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Copy
        fd.albedo = fd.col.rgb;

        //------------------------------------------------------------------------------------------------------------------------------
        // Lighting
        #if defined(LIL_PASS_FORWARDADD)
            fd.col.rgb = fd.col.rgb * fd.lightColor * _OutlineEnableLighting;
        #else
            fd.col.rgb = lerp(fd.col.rgb, fd.col.rgb * min(fd.lightColor + fd.addLightColor, _LightMaxLimit), _OutlineEnableLighting);
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // NN emission on the outline (base light pass only).
        #if !defined(LIL_PASS_FORWARDADD) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER) && !defined(NN_OPT_NO_RGBA_EMISSION)
            if (_NNPoiOutlineEnabled > 0.5 && _NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
            {
                float4 nnOutlineEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                fd.col.rgb += nnOutlineEmissionMask.r * _NNPoiRGBAREmissionColor.rgb * max(0.0, _NNPoiRGBAREmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.g * _NNPoiRGBAGEmissionColor.rgb * max(0.0, _NNPoiRGBAGEmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.b * _NNPoiRGBABEmissionColor.rgb * max(0.0, _NNPoiRGBABEmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.a * _NNPoiRGBAAEmissionColor.rgb * max(0.0, _NNPoiRGBAAEmissionStrength);
            }
        #endif
        // Premultiply
        LIL_PREMULTIPLY
    #else
        //------------------------------------------------------------------------------------------------------------------------------
        // UV
        BEFORE_ANIMATE_MAIN_UV
        OVERRIDE_ANIMATE_MAIN_UV
        BEFORE_CALC_DDX_DDY
        OVERRIDE_CALC_DDX_DDY

        //------------------------------------------------------------------------------------------------------------------------------
        // Parallax
        BEFORE_PARALLAX
        #if defined(LIL_FEATURE_PARALLAX)
            OVERRIDE_PARALLAX
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Main Color
        BEFORE_MAIN
        OVERRIDE_MAIN

        //------------------------------------------------------------------------------------------------------------------------------
        // Normal
        // Cache the already-clamped RGBA mask only where both body effects exist.
        // ForwardAdd, stripped profiles, outlines and other passes keep their original path.
        #if defined(NN_GLOBAL_EMISSION_SHARED_CACHE) && !defined(LIL_PASS_FORWARDADD) && !defined(NN_OPT_NO_RGBA_NORMAL) && !defined(NN_OPT_NO_RGBA_EMISSION)
            #define NN_RGBA_NORMAL_EMISSION_CACHE
            float4 nnSharedRGBAMask = 0;
            float2 nnSharedRGBAUV = 0;
            bool nnSharedRGBAValid = false;
        #endif
        #if defined(LIL_V2F_NORMAL_WS)
            #if defined(LIL_FEATURE_NORMAL_1ST) || defined(LIL_FEATURE_NORMAL_2ND)
                float3 normalmap = float3(0.0,0.0,1.0);

                // 1st
                BEFORE_NORMAL_1ST
                #if defined(LIL_FEATURE_NORMAL_1ST)
                    OVERRIDE_NORMAL_1ST
                #endif

                // 2nd
                BEFORE_NORMAL_2ND
                #if defined(LIL_FEATURE_NORMAL_2ND)
                    OVERRIDE_NORMAL_2ND
                #endif

                #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER) && !defined(NN_OPT_NO_RGBA_NORMAL)
                    #if defined(NN_RGBA_NORMAL_ARRAY_PILOT)
                        #define NN_RGBA_NORMAL_SAMPLE(tex, uv, slice) LIL_SAMPLE_2D_ARRAY(_NNPoiRGBANormalArray, sampler_MainTex, uv, slice)
                    #else
                        #define NN_RGBA_NORMAL_SAMPLE(tex, uv, slice) LIL_SAMPLE_2D(tex, sampler_MainTex, uv)
                    #endif
                    if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBANormalEnabled > 0.5)
                    {
                        float4 nnNormalMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                        #if defined(NN_RGBA_NORMAL_EMISSION_CACHE)
                            nnSharedRGBAMask = nnNormalMask;
                            nnSharedRGBAUV = fd.uvMain;
                            nnSharedRGBAValid = true;
                        #endif
                        float nnRWeight = nnNormalMask.r * max(0.0, _NNPoiRGBARNormalStrength);
                        if (nnRWeight > 0.0)
                        {
                            float3 nnRNormal = lilUnpackNormalScale(NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBARNormalMap, fd.uvMain, 0), nnRWeight);
                            normalmap = lilBlendNormal(normalmap, nnRNormal);
                        }
                        float nnGWeight = nnNormalMask.g * max(0.0, _NNPoiRGBAGNormalStrength);
                        if (nnGWeight > 0.0)
                        {
                            float3 nnGNormal = lilUnpackNormalScale(NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBAGNormalMap, fd.uvMain, 1), nnGWeight);
                            normalmap = lilBlendNormal(normalmap, nnGNormal);
                        }
                        float nnBWeight = nnNormalMask.b * max(0.0, _NNPoiRGBABNormalStrength);
                        if (nnBWeight > 0.0)
                        {
                            float3 nnBNormal = lilUnpackNormalScale(NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBABNormalMap, fd.uvMain, 2), nnBWeight);
                            normalmap = lilBlendNormal(normalmap, nnBNormal);
                        }
                        float nnAWeight = nnNormalMask.a * max(0.0, _NNPoiRGBAANormalStrength);
                        if (nnAWeight > 0.0)
                        {
                            float3 nnANormal = lilUnpackNormalScale(NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBAANormalMap, fd.uvMain, 3), nnAWeight);
                            normalmap = lilBlendNormal(normalmap, nnANormal);
                        }
                    }
                    #undef NN_RGBA_NORMAL_SAMPLE
                #endif

                fd.N = normalize(mul(normalmap, fd.TBN));
                fd.N = fd.facing < (_FlipNormal-1.0) ? -fd.N : fd.N;
            #else
                fd.N = normalize(input.normalWS);
                fd.N = fd.facing < (_FlipNormal-1.0) ? -fd.N : fd.N;
            #endif
            fd.ln = dot(fd.L, fd.N);
            #if defined(LIL_V2F_POSITION_WS)
                fd.nv = saturate(dot(fd.N, fd.V));
                fd.nvabs = abs(dot(fd.N, fd.V));
                fd.uvRim = float2(fd.nvabs,fd.nvabs);
            #endif
            fd.origN = normalize(input.normalWS);
            fd.uvMat = mul(fd.cameraMatrix, fd.N).xy * 0.5 + 0.5;
        #endif
        fd.reflectionN = fd.N;
        fd.matcapN = fd.N;
        fd.matcap2ndN = fd.N;

        #if defined(LIL_BRP) && defined(LIL_PASS_FORWARD) && defined(VRC_LIGHT_VOLUMES_INCLUDED)
        if(_UdonLightVolumeEnabled)
        {
            LIL_CORRECT_LIGHTCOLOR_PS(fd.indLightColor);
            LIL_CORRECT_LIGHTCOLOR_VS(fd.indLightColor);
            float borderMin = _EnvRimBorder - _EnvRimBlur * 0.5;
            float borderMax = _EnvRimBorder + _EnvRimBlur * 0.5;
            float fakerim = saturate((fd.ln - fd.vl - borderMin) / saturate(borderMax - borderMin + fwidth(fd.ln - fd.vl) * _AAStrength));
            fd.lightColor += saturate(fd.indLightColor - fd.lightColor) * fakerim;
            fd.indLightColor = 0;
        }
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // AudioLink
        BEFORE_AUDIOLINK
        #if defined(LIL_FEATURE_AUDIOLINK)
            OVERRIDE_AUDIOLINK
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Layer Color
        #if defined(LIL_V2F_TANGENT_WS)
            fd.isRightHand = input.tangentWS.w > 0.0;
        #endif
        // 2nd
        BEFORE_MAIN2ND
        #if defined(LIL_FEATURE_MAIN2ND)
            float main2ndDissolveAlpha = 0.0;
            float4 color2nd = 1.0;
            OVERRIDE_MAIN2ND
        #endif

        // 3rd
        BEFORE_MAIN3RD
        #if defined(LIL_FEATURE_MAIN3RD)
            float main3rdDissolveAlpha = 0.0;
            float4 color3rd = 1.0;
            OVERRIDE_MAIN3RD
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Alpha Mask
        BEFORE_ALPHAMASK
        #if defined(LIL_FEATURE_ALPHAMASK) && LIL_RENDER != 0
            OVERRIDE_ALPHAMASK
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Dissolve
        BEFORE_DISSOLVE
        #if defined(LIL_FEATURE_DISSOLVE) && LIL_RENDER != 0
            float dissolveAlpha = 0.0;
            if (fd.dissolveActive)
            {
                float priorAlpha = fd.col.a;
                fd.col.a = 1.0f;
                OVERRIDE_DISSOLVE
                if (fd.dissolveInvert)
                {
                    fd.col.a = 1.0f - fd.col.a;
                }
                        
                fd.col.a *= priorAlpha;
            }
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Dither
        BEFORE_DITHER
        #if defined(LIL_FEATURE_DITHER) && LIL_RENDER == 1
            OVERRIDE_DITHER
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Alpha
        #if LIL_RENDER == 0
            // Opaque
            fd.col.a = 1.0;
        #elif LIL_RENDER == 1
            // Cutout
            #if defined(LIL_FEATURE_DITHER)
                if(!_UseDither)
            #endif
            fd.col.a = saturate((fd.col.a - _Cutoff) / max(fwidth(fd.col.a), 0.0001) + 0.5);
            if(fd.col.a == 0) discard;
        #elif LIL_RENDER == 2 && !defined(LIL_REFRACTION)
            // Transparent
            #if defined(LIL_TRANSPARENT_PRE)
                fd.col *= _PreColor;
                clip(fd.col.a - _PreCutoff);
                if(_PreOutType) return _PreOutType == 2 ? _PreColor : fd.col;
            #else
                clip(fd.col.a - _Cutoff);
            #endif
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Depth Fade
        BEFORE_DEPTH_FADE
        #if defined(LIL_FEATURE_DEPTH_FADE) && LIL_RENDER == 2 && !defined(LIL_REFRACTION)
            OVERRIDE_DEPTH_FADE
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Fur AO
        #if defined(LIL_FUR) && LIL_RENDER == 1
            #if defined(LIL_FEATURE_FurMask)
                float furMask = LIL_SAMPLE_2D(_FurMask, sampler_MainTex, fd.uvMain).r;
                float furAO = _FurAO * furMask;
            #else
                float furAO = _FurAO;
            #endif
            fd.col.rgb *= 1.0-furAO;
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Anisotropy
        BEFORE_ANISOTROPY
        #if defined(LIL_FEATURE_ANISOTROPY)
            OVERRIDE_ANISOTROPY
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Copy
        fd.albedo = fd.col.rgb;

        //------------------------------------------------------------------------------------------------------------------------------
        // Lighting
        BEFORE_SHADOW
        #if !defined(LIL_PASS_FORWARDADD)
            #if defined(LIL_FEATURE_SHADOW)
                OVERRIDE_SHADOW
            #else
                fd.col.rgb *= fd.lightColor;
            #endif

            fd.lightColor += fd.addLightColor;
            fd.shadowmix += lilLuminance(fd.addLightColor);
            fd.col.rgb += fd.albedo * fd.addLightColor;

            fd.lightColor = min(fd.lightColor, _LightMaxLimit);
            fd.shadowmix = saturate(fd.shadowmix);
            fd.col.rgb = min(fd.col.rgb, fd.albedo * _LightMaxLimit);

            #if defined(LIL_FEATURE_MAIN2ND)
                if(_UseMain2ndTex) fd.col.rgb = lilBlendColor(fd.col.rgb, color2nd.rgb, color2nd.a - color2nd.a * _Main2ndEnableLighting, _Main2ndTexBlendMode);
            #endif
            #if defined(LIL_FEATURE_MAIN3RD)
                if(_UseMain3rdTex) fd.col.rgb = lilBlendColor(fd.col.rgb, color3rd.rgb, color3rd.a - color3rd.a * _Main3rdEnableLighting, _Main3rdTexBlendMode);
            #endif
        #else
            #if defined(LIL_FEATURE_SHADOW) && defined(LIL_OPTIMIZE_APPLY_SHADOW_FA)
                OVERRIDE_SHADOW
            #else
                fd.col.rgb *= fd.lightColor;
            #endif

            #if defined(LIL_FEATURE_MAIN2ND)
                if(_UseMain2ndTex) fd.col.rgb = lerp(fd.col.rgb, 0, color2nd.a - color2nd.a * _Main2ndEnableLighting);
            #endif
            #if defined(LIL_FEATURE_MAIN3RD)
                if(_UseMain3rdTex) fd.col.rgb = lerp(fd.col.rgb, 0, color3rd.a - color3rd.a * _Main3rdEnableLighting);
            #endif
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Rim Shade
        BEFORE_RIMSHADE
        #if defined(LIL_FEATURE_RIMSHADE)
            OVERRIDE_RIMSHADE
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Backlight
        BEFORE_BACKLIGHT
        #if !defined(LIL_PASS_FORWARDADD)
            #if defined(LIL_FEATURE_BACKLIGHT)
                OVERRIDE_BACKLIGHT
            #endif
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Premultiply
        LIL_PREMULTIPLY

        //------------------------------------------------------------------------------------------------------------------------------
        // Refraction
        BEFORE_REFRACTION
        #if defined(LIL_REFRACTION) && !defined(LIL_PASS_FORWARDADD)
            #if defined(LIL_REFRACTION_BLUR2)
                fd.smoothness = _Smoothness;
                #if defined(LIL_FEATURE_SmoothnessTex)
                    fd.smoothness *= LIL_SAMPLE_2D_ST(_SmoothnessTex, sampler_MainTex, fd.uvMain).r;
                #endif
                #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER) && !defined(NN_OPT_NO_RGBA_PBR)
                    if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAPBREnabled > 0.5)
                    {
                        float4 nnBlurMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                        fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBARSmoothness), saturate(nnBlurMask.r * _NNPoiRGBARSmoothnessWeight));
                        fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBAGSmoothness), saturate(nnBlurMask.g * _NNPoiRGBAGSmoothnessWeight));
                        fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBABSmoothness), saturate(nnBlurMask.b * _NNPoiRGBABSmoothnessWeight));
                        fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBAASmoothness), saturate(nnBlurMask.a * _NNPoiRGBAASmoothnessWeight));
                    }
                #endif
                fd.perceptualRoughness = fd.perceptualRoughness - fd.smoothness * fd.perceptualRoughness;
                fd.roughness = fd.perceptualRoughness * fd.perceptualRoughness;
            #endif
            OVERRIDE_REFRACTION
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Reflection
        BEFORE_REFLECTION
        #if defined(LIL_FEATURE_REFLECTION)
            OVERRIDE_REFLECTION
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // MatCap
        BEFORE_MATCAP
        #if defined(LIL_FEATURE_MATCAP)
            OVERRIDE_MATCAP
        #endif

        BEFORE_MATCAP_2ND
        #if defined(LIL_FEATURE_MATCAP_2ND)
            OVERRIDE_MATCAP_2ND
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Rim light
        BEFORE_RIMLIGHT
        #if defined(LIL_FEATURE_RIMLIGHT)
            OVERRIDE_RIMLIGHT
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Glitter
        BEFORE_GLITTER
        #if defined(LIL_FEATURE_GLITTER)
            OVERRIDE_GLITTER
        #endif

        #ifndef LIL_PASS_FORWARDADD
            //------------------------------------------------------------------------------------------------------------------------------
            // Emission
            #if defined(NN_GLOBAL_EMISSION_SHARED_CACHE)
                NNGlobalEmissionCache nnEmissionCache;
                nnEmissionCache.slot = -1;
                nnEmissionCache.value = 1;
            #endif
            BEFORE_EMISSION_1ST
            #if defined(LIL_FEATURE_EMISSION_1ST)
                OVERRIDE_EMISSION_1ST
            #endif

            // Emission2nd
            BEFORE_EMISSION_2ND
            #if defined(LIL_FEATURE_EMISSION_2ND)
                OVERRIDE_EMISSION_2ND
            #endif

            //------------------------------------------------------------------------------------------------------------------------------
            // Dissolve
            #if defined(LIL_FEATURE_DISSOLVE) && LIL_RENDER != 0
                OVERRIDE_DISSOLVE_ADD
            #endif

            #if defined(LIL_FEATURE_LAYER_DISSOLVE)
                #if defined(LIL_FEATURE_MAIN2ND)
                    fd.emissionColor += _Main2ndDissolveColor.rgb * main2ndDissolveAlpha;
                #endif
                #if defined(LIL_FEATURE_MAIN3RD)
                    fd.emissionColor += _Main3rdDissolveColor.rgb * main3rdDissolveAlpha;
                #endif
            #endif

            #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER) && !defined(NN_OPT_NO_RGBA_EMISSION)
                if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
                {
                    #if defined(NN_RGBA_NORMAL_EMISSION_CACHE)
                        float4 nnEmissionMask;
                        UNITY_BRANCH
                        if (_NNRGBAForceSeparateMask < 0.5 && nnSharedRGBAValid && all(nnSharedRGBAUV == fd.uvMain))
                            nnEmissionMask = nnSharedRGBAMask;
                        else
                            nnEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                    #else
                        float4 nnEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                    #endif
                    fd.emissionColor += nnEmissionMask.r * _NNPoiRGBAREmissionColor.rgb * max(0.0, _NNPoiRGBAREmissionStrength);
                    fd.emissionColor += nnEmissionMask.g * _NNPoiRGBAGEmissionColor.rgb * max(0.0, _NNPoiRGBAGEmissionStrength);
                    fd.emissionColor += nnEmissionMask.b * _NNPoiRGBABEmissionColor.rgb * max(0.0, _NNPoiRGBABEmissionStrength);
                    fd.emissionColor += nnEmissionMask.a * _NNPoiRGBAAEmissionColor.rgb * max(0.0, _NNPoiRGBAAEmissionStrength);
                }
            #endif

            BEFORE_BLEND_EMISSION
            OVERRIDE_BLEND_EMISSION
        #endif

        //------------------------------------------------------------------------------------------------------------------------------
        // Backface Color
        fd.col.rgb = (fd.facing < 0.0) ? lerp(fd.col.rgb, _BackfaceColor.rgb * fd.lightColor, _BackfaceColor.a) : fd.col.rgb;
    #endif

    //------------------------------------------------------------------------------------------------------------------------------
    // Distance Fade
    BEFORE_DISTANCE_FADE
    #if defined(LIL_FEATURE_DISTANCE_FADE)
        OVERRIDE_DISTANCE_FADE
    #endif

    //------------------------------------------------------------------------------------------------------------------------------
    // Fix Color
    LIL_HDRP_DEEXPOSURE(fd.col);

    //------------------------------------------------------------------------------------------------------------------------------
    // Fog
    BEFORE_FOG
    OVERRIDE_FOG

    BEFORE_OUTPUT
    OVERRIDE_OUTPUT
}

#if defined(LIL_TESSELLATION)
    #include "lil_tessellation.hlsl"
#endif

#endif