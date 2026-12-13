Shader "Hidden/NNToon_ltspass_opaque_normal_array_pilot"
{
    Properties
    {
        _NNEmissionGain ("NN Emission HDR Gain", Range(0,20)) = 1
        [HideInInspector] _NNRGBAForceSeparateMask ("RGBA Mask Cache Reference Bypass", Float) = 0
        _NNEmission2ndGain ("NN Second Emission HDR Gain", Range(0,20)) = 1
        [Enum(Off,0,Dark,1,Bright,2)] _NNEmissionLightMode ("First Emission Light Mode", Float) = 0
        _NNEmissionLightThreshold ("First Emission Light Threshold", Range(0.01,2)) = 1
        [Enum(Off,0,Dark,1,Bright,2)] _NNEmission2ndLightMode ("Second Emission Light Mode", Float) = 0
        _NNEmission2ndLightThreshold ("Second Emission Light Threshold", Range(0.01,2)) = 1
        _NNEmissionLightStart ("First Emission Light Range Start", Range(0,2)) = 0
        _NNEmission2ndLightStart ("Second Emission Light Range Start", Range(0,2)) = 0
        [HideInInspector] _NNEmission3rdEnabled ("Extra Emission 3rd Enabled", Float) = 0
        [HideInInspector][HDR] _NNEmission3rdColor ("Extra Emission 3rd HDR Color", Color) = (1,1,1,1)
        [HideInInspector] _NNEmission3rdGain ("Extra Emission 3rd Gain", Range(0,20)) = 1
        [HideInInspector] _NNGlobalMaskEmission3rdChannel ("Extra Emission 3rd Mask Channel", Range(0,16)) = 0
        [HideInInspector][ToggleUI] _NNGlobalMaskEmission3rdInvert ("Extra Emission 3rd Mask Invert", Float) = 0
        [HideInInspector] _NNGlobalMaskEmission3rdStrength ("Extra Emission 3rd Mask Strength", Range(0,1)) = 1
        [HideInInspector] _NNEmission4thEnabled ("Extra Emission 4th Enabled", Float) = 0
        [HideInInspector][HDR] _NNEmission4thColor ("Extra Emission 4th HDR Color", Color) = (1,1,1,1)
        [HideInInspector] _NNEmission4thGain ("Extra Emission 4th Gain", Range(0,20)) = 1
        [HideInInspector] _NNGlobalMaskEmission4thChannel ("Extra Emission 4th Mask Channel", Range(0,16)) = 0
        [HideInInspector][ToggleUI] _NNGlobalMaskEmission4thInvert ("Extra Emission 4th Mask Invert", Float) = 0
        [HideInInspector] _NNGlobalMaskEmission4thStrength ("Extra Emission 4th Mask Strength", Range(0,1)) = 1
        [HideInInspector][Enum(Off,0,Dark,1,Bright,2)] _NNEmission3rdLightMode ("Extra Emission 3rd Light Mode", Float) = 0
        [HideInInspector] _NNEmission3rdLightStart ("Extra Emission 3rd Light Range Start", Range(0,2)) = 0
        [HideInInspector] _NNEmission3rdLightThreshold ("Extra Emission 3rd Light Range End", Range(0.01,2)) = 1
        [HideInInspector][NNlilBlink] _NNEmission3rdBlink ("sBlinkSettings", Vector) = (0,0,3.141593,0)
        [HideInInspector][Enum(Off,0,Dark,1,Bright,2)] _NNEmission4thLightMode ("Extra Emission 4th Light Mode", Float) = 0
        [HideInInspector] _NNEmission4thLightStart ("Extra Emission 4th Light Range Start", Range(0,2)) = 0
        [HideInInspector] _NNEmission4thLightThreshold ("Extra Emission 4th Light Range End", Range(0.01,2)) = 1
        [HideInInspector][NNlilBlink] _NNEmission4thBlink ("sBlinkSettings", Vector) = (0,0,3.141593,0)
        [HideInInspector][ToggleUI] _NNPathEnabled ("Pathing Enabled", Float) = 0
        [HideInInspector][Enum(UV X,0,UV Y,1,Global Gradient,2)] _NNPathSource ("Path Source", Float) = 0
        [HideInInspector] _NNGlobalMaskPathGradient ("Path Gradient Channel", Range(0,16)) = 0
        [HideInInspector] _NNGlobalMaskPathMask ("Path Area Mask Channel", Range(0,16)) = 0
        [HideInInspector][HDR] _NNPathColor ("Path HDR Color", Color) = (1,1,1,1)
        [HideInInspector] _NNPathGain ("Path Gain", Range(0,20)) = 1
        [HideInInspector] _NNPathWidth ("Path Width", Range(0,1)) = 0.2
        [HideInInspector] _NNPathSoftness ("Path Edge Softness", Range(0,1)) = 0.25
        [HideInInspector] _NNPathSpeed ("Path Cycles Per Second", Range(-5,5)) = 0.5
        [HideInInspector] _NNPathPhase ("Path Phase", Range(0,1)) = 0
        [HideInInspector] _NNGlobalMaskBacklightChannel ("Backlight Transmission Channel", Range(0,16)) = 0
        [HideInInspector][ToggleUI] _NNBacklightInvert ("Backlight Thickness Invert", Float) = 0
        [HideInInspector] _NNBacklightBias ("Backlight Transmission Bias", Range(-1,1)) = 0
        [HideInInspector] _NNBacklightMaskStrength ("Backlight Mask Strength", Range(0,1)) = 1
        [HideInInspector][ToggleUI] _NNDepthRimEnabled ("Depth Rim Enabled", Float) = 0
        [HideInInspector][HDR] _NNDepthRimColor ("Depth Rim HDR Color", Color) = (1,1,1,1)
        [HideInInspector] _NNDepthRimWidth ("Depth Rim Width Pixels", Range(1,12)) = 3
        [HideInInspector] _NNDepthRimThreshold ("Depth Rim Depth Gap", Range(0.005,1)) = 0.05
        [HideInInspector] _NNDepthRimSoftness ("Depth Rim Softness Meters", Range(0.001,1)) = 0.05
        [HideInInspector] _NNDepthRimGain ("Depth Rim Gain", Range(0,5)) = 1
        [Enum(Legacy RGBA,0,R,1,G,2,B,3,A,4)] _NNEmissionMaskChannel ("Emission Mask Channel", Float) = 0
        [ToggleUI] _NNEmissionMaskInvert ("Invert Selected Mask Channel", Float) = 0
        [Enum(Legacy RGBA,0,R,1,G,2,B,3,A,4)] _NNEmission2ndMaskChannel ("Second Emission Mask Channel", Float) = 0
        [ToggleUI] _NNEmission2ndMaskInvert ("Invert Second Selected Mask Channel", Float) = 0
        [Enum(Off,0,On,1)] _NNVisibilityEnabled ("Camera/Mirror Visibility", Float) = 0
        [Enum(Hide,0,Show,1)] _NNVisibilityNormal ("Normal View", Float) = 1
        [Enum(Hide,0,Show,1)] _NNVisibilityMirrorVR ("VR Mirror", Float) = 1
        [Enum(Hide,0,Show,1)] _NNVisibilityMirrorDesktop ("Desktop Mirror", Float) = 1
        [Enum(Hide,0,Show,1)] _NNVisibilityCameraVR ("VR Camera", Float) = 1
        [Enum(Hide,0,Show,1)] _NNVisibilityCameraDesktop ("Desktop Camera", Float) = 1
        [Enum(Hide,0,Show,1)] _NNVisibilityScreenshot ("Screenshot", Float) = 1
        [Enum(Off,0,On,1)] _NNGlobalMaskEnabled ("NN Global Mask", Float) = 0
        [HideInInspector] _NNGlobalMaskArray ("NN Global Mask Array (pilot)", 2DArray) = "" {}
        [HideInInspector][ToggleUI] _NNFlipbookEnabled ("Flipbook Enabled", Float) = 0
        [HideInInspector] _NNFlipbookArray ("Flipbook Frames", 2DArray) = "" {}
        [HideInInspector] _NNFlipbookFrameCount ("Flipbook Frame Count", Range(0,128)) = 0
        [HideInInspector][Enum(Manual,0,Loop,1)] _NNFlipbookMode ("Flipbook Mode", Float) = 0
        [HideInInspector][ToggleUI] _NNFlipbookInterpolate ("Flipbook Frame Interpolation", Float) = 0
        [HideInInspector][Enum(Emission,0,Lit Decal,1)] _NNFlipbookBlendMode ("Flipbook Surface Mode", Float) = 0
        [HideInInspector] _NNFlipbookFrame ("Flipbook Frame", Range(0,127)) = 0
        [HideInInspector] _NNFlipbookFPS ("Flipbook FPS", Range(-60,60)) = 12
        [HideInInspector][HDR] _NNFlipbookColor ("Flipbook HDR Color", Color) = (1,1,1,1)
        [HideInInspector] _NNFlipbookGain ("Flipbook Gain", Range(0,20)) = 1
        [HideInInspector] _NNFlipbookUV ("Flipbook UV Scale XY Offset ZW", Vector) = (1,1,0,0)
        _NNGlobalMask0 ("Global Mask 1", 2D) = "white" {}
        _NNGlobalMask1 ("Global Mask 2", 2D) = "white" {}
        _NNGlobalMask2 ("Global Mask 3", 2D) = "white" {}
        _NNGlobalMask3 ("Global Mask 4", 2D) = "white" {}
        _NNGlobalMaskChromaChannel ("Chroma Mask Channel", Range(0,16)) = 0
        _NNGlobalMaskChromaBlend ("Chroma Mask Blend", Range(0,7)) = 0
        _NNGlobalMaskChromaLocal ("Chroma Local Weight", Range(0,1)) = 1
        _NNGlobalMaskHueChannel ("Hue Mask Channel", Range(0,16)) = 0
        _NNGlobalMaskHueBlend ("Hue Mask Blend", Range(0,7)) = 0
        _NNGlobalMaskHueLocal ("Hue Local Weight", Range(0,1)) = 1
        _NNGlobalMaskEmissionChannel ("First Emission Global Mask Channel", Range(0,16)) = 0
        _NNGlobalMaskEmissionBlend ("First Emission Global Mask Blend", Range(0,7)) = 2
        _NNGlobalMaskEmission2ndChannel ("Second Emission Global Mask Channel", Range(0,16)) = 0
        _NNGlobalMaskEmission2ndBlend ("Second Emission Global Mask Blend", Range(0,7)) = 2
        [Enum(Off,0,On,1)] _NNPoiOutlineEnabled ("NN Outline Extensions", Float) = 0

        [Enum(Off,0,On,1)] _NNPoiRGBATextureEnabled ("RGBA Texture Enabled", Float) = 0
        [HideInInspector] _NNPoiRGBAAlbedoArray ("NN RGBA Albedo Array (pilot)", 2DArray) = "" {}
        _NNPoiRGBARAlbedoTex ("RGBA R Albedo Texture", 2D) = "white" {}
        _NNPoiRGBARTextureWeight ("RGBA R Texture Influence", Range(0,1)) = 0
        _NNPoiRGBAGAlbedoTex ("RGBA G Albedo Texture", 2D) = "white" {}
        _NNPoiRGBAGTextureWeight ("RGBA G Texture Influence", Range(0,1)) = 0
        _NNPoiRGBABAlbedoTex ("RGBA B Albedo Texture", 2D) = "white" {}
        _NNPoiRGBABTextureWeight ("RGBA B Texture Influence", Range(0,1)) = 0
        _NNPoiRGBAAAlbedoTex ("RGBA A Albedo Texture", 2D) = "white" {}
        _NNPoiRGBAATextureWeight ("RGBA A Texture Influence", Range(0,1)) = 0

        [Enum(Off,0,On,1)] _NNPoiRGBAPBREnabled ("RGBA PBR Enabled", Float) = 0
        _NNPoiRGBARMetallic ("RGBA R Metallic ", Range(0,1)) = 0
        _NNPoiRGBARMetallicWeight ("RGBA R Metallic Weight", Range(0,1)) = 0
        _NNPoiRGBARSmoothness ("RGBA R Smoothness ", Range(0,1)) = 0.5
        _NNPoiRGBARSmoothnessWeight ("RGBA R Smoothness Weight", Range(0,1)) = 0
        _NNPoiRGBAGMetallic ("RGBA G Metallic ", Range(0,1)) = 0
        _NNPoiRGBAGMetallicWeight ("RGBA G Metallic Weight", Range(0,1)) = 0
        _NNPoiRGBAGSmoothness ("RGBA G Smoothness ", Range(0,1)) = 0.5
        _NNPoiRGBAGSmoothnessWeight ("RGBA G Smoothness Weight", Range(0,1)) = 0
        _NNPoiRGBABMetallic ("RGBA B Metallic ", Range(0,1)) = 0
        _NNPoiRGBABMetallicWeight ("RGBA B Metallic Weight", Range(0,1)) = 0
        _NNPoiRGBABSmoothness ("RGBA B Smoothness ", Range(0,1)) = 0.5
        _NNPoiRGBABSmoothnessWeight ("RGBA B Smoothness Weight", Range(0,1)) = 0
        _NNPoiRGBAAMetallic ("RGBA A Metallic ", Range(0,1)) = 0
        _NNPoiRGBAAMetallicWeight ("RGBA A Metallic Weight", Range(0,1)) = 0
        _NNPoiRGBAASmoothness ("RGBA A Smoothness ", Range(0,1)) = 0.5
        _NNPoiRGBAASmoothnessWeight ("RGBA A Smoothness Weight", Range(0,1)) = 0

        [Enum(Off,0,On,1)] _NNPoiRGBANormalEnabled ("RGBA Normal Enabled", Float) = 0
        [HideInInspector] _NNPoiRGBANormalArray ("NN RGBA Normal Array (pilot)", 2DArray) = "" {}
        [Normal][NoScaleOffset] _NNPoiRGBARNormalMap ("RGBA R Normal Map", 2D) = "bump" {}
        _NNPoiRGBARNormalStrength ("RGBA R Normal Strength", Range(0,2)) = 0
        [Normal][NoScaleOffset] _NNPoiRGBAGNormalMap ("RGBA G Normal Map", 2D) = "bump" {}
        _NNPoiRGBAGNormalStrength ("RGBA G Normal Strength", Range(0,2)) = 0
        [Normal][NoScaleOffset] _NNPoiRGBABNormalMap ("RGBA B Normal Map", 2D) = "bump" {}
        _NNPoiRGBABNormalStrength ("RGBA B Normal Strength", Range(0,2)) = 0
        [Normal][NoScaleOffset] _NNPoiRGBAANormalMap ("RGBA A Normal Map", 2D) = "bump" {}
        _NNPoiRGBAANormalStrength ("RGBA A Normal Strength", Range(0,2)) = 0

        [Enum(Off,0,On,1)] _NNPoiRGBAEmissionEnabled ("RGBA Emission Enabled", Float) = 0
        [HDR] _NNPoiRGBAREmissionColor ("RGBA R Emission Color", Color) = (0,0,0,1)
        _NNPoiRGBAREmissionStrength ("RGBA R Emission Strength", Range(0,10)) = 0
        [HDR] _NNPoiRGBAGEmissionColor ("RGBA G Emission Color", Color) = (0,0,0,1)
        _NNPoiRGBAGEmissionStrength ("RGBA G Emission Strength", Range(0,10)) = 0
        [HDR] _NNPoiRGBABEmissionColor ("RGBA B Emission Color", Color) = (0,0,0,1)
        _NNPoiRGBABEmissionStrength ("RGBA B Emission Strength", Range(0,10)) = 0
        [HDR] _NNPoiRGBAAEmissionColor ("RGBA A Emission Color", Color) = (0,0,0,1)
        _NNPoiRGBAAEmissionStrength ("RGBA A Emission Strength", Range(0,10)) = 0

        [Enum(Off,0,On,1)] _NNPoiHueEnabled ("Poiyomi Hue Enabled", Float) = 0
        [Enum(Select,0,Shift,1)] _NNPoiHueMode ("Poiyomi Hue Mode", Float) = 1
        _NNPoiHue ("Poiyomi OKLab Hue", Range(0,1)) = 0
        _NNPoiHueSpeed ("Poiyomi Hue Speed", Range(-5,5)) = 0
        [Enum(Off,0,On,1)] _NNPoiRGBAEnabled ("Poiyomi RGBA Enabled", Float) = 0
        [NoScaleOffset] _NNPoiRGBAMask ("Poiyomi RGBA Mask", 2D) = "black" {}
        _NNPoiRGBARColor ("Poiyomi RGBA R Color", Color) = (1,1,1,0)
        _NNPoiRGBARBlend ("Poiyomi RGBA R Blend", Float) = 0
        _NNPoiRGBAGColor ("Poiyomi RGBA G Color", Color) = (1,1,1,0)
        _NNPoiRGBAGBlend ("Poiyomi RGBA G Blend", Float) = 0
        _NNPoiRGBABColor ("Poiyomi RGBA B Color", Color) = (1,1,1,0)
        _NNPoiRGBABBlend ("Poiyomi RGBA B Blend", Float) = 0
        _NNPoiRGBAAColor ("Poiyomi RGBA A Color", Color) = (1,1,1,0)
        _NNPoiRGBAABlend ("Poiyomi RGBA A Blend", Float) = 0

        _NNPoiChromatize ("Poiyomi OKLab Chromatize", Range(-1,10)) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Dummy
        _DummyProperty ("If you are seeing this, some script is broken.", Float) = 0
        _DummyProperty ("This also happens if something other than NNToon is broken.", Float) = 0
        _DummyProperty ("You need to check the error on the console and take appropriate action, such as reinstalling the relevant tool.", Float) = 0
        _DummyProperty (" ", Float) = 0
        _DummyProperty ("これが表示されている場合、なんらかのスクリプトが壊れています。", Float) = 0
        _DummyProperty ("これはNNToon以外のものが壊れている場合にも発生します。", Float) = 0
        _DummyProperty ("コンソールでエラーを確認し、該当するツールを入れ直すなどの対処を行う必要があります。", Float) = 0
        [Space(1000)]
        _DummyProperty ("", Float) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Base
        [NNlilToggle]     _Invisible                  ("sInvisible", Int) = 0
                        _AsUnlit                    ("sAsUnlit", Range(0, 1)) = 0
                        _Cutoff                     ("sCutoff", Range(-0.001,1.001)) = 0.5
                        _SubpassCutoff              ("sSubpassCutoff", Range(0,1)) = 0.5
        [NNlilToggle]     _FlipNormal                 ("sFlipBackfaceNormal", Int) = 0
        [NNlilToggle]     _ShiftBackfaceUV            ("sShiftBackfaceUV", Int) = 0
                        _BackfaceForceShadow        ("sBackfaceForceShadow", Range(0,1)) = 0
        [NNlilHDR]        _BackfaceColor              ("sColor", Color) = (0,0,0,0)
                        _VertexLightStrength        ("sVertexLightStrength", Range(0,1)) = 0
                        _LightMinLimit              ("sLightMinLimit", Range(0,1)) = 0.05
                        _LightMaxLimit              ("sLightMaxLimit", Range(0,10)) = 1
                        _BeforeExposureLimit        ("sBeforeExposureLimit", Float) = 10000
                        _MonochromeLighting         ("sMonochromeLighting", Range(0,1)) = 0
                        _AlphaBoostFA               ("sAlphaBoostFA", Range(1,100)) = 10
                        _lilDirectionalLightStrength ("sDirectionalLightStrength", Range(0,1)) = 1
        [NNlilVec3B]      _LightDirectionOverride     ("sLightDirectionOverrides", Vector) = (0.001,0.002,0.001,0)
                        _AAStrength                 ("sAAShading", Range(0, 1)) = 1
        [NNlilToggle]     _UseDither                  ("sDither", Int) = 0
        [NoScaleOffset] _DitherTex                  ("Dither", 2D) = "white" {}
                        _DitherMaxValue             ("Max Value", Float) = 255
                        _EnvRimBorder               ("[VRCLV] Rim Border", Range(0, 3)) = 3.0
                        _EnvRimBlur                 ("[VRCLV] Rim Blur", Range(0, 1)) = 0.35

        //----------------------------------------------------------------------------------------------------------------------
        // Main
        [NNlilHDR] [MainColor] _Color                 ("sColor", Color) = (1,1,1,1)
        [MainTexture]   _MainTex                    ("Texture", 2D) = "white" {}
        [NNlilUVAnim]     _MainTex_ScrollRotate       ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilHSVG]       _MainTexHSVG                ("sHSVGs", Vector) = (0,1,1,1)
                        _MainGradationStrength      ("Gradation Strength", Range(0, 1)) = 0
        [NoScaleOffset] _MainGradationTex           ("Gradation Map", 2D) = "white" {}
        [NoScaleOffset] _MainColorAdjustMask        ("Adjust Mask", 2D) = "white" {}

        //----------------------------------------------------------------------------------------------------------------------
        // Main2nd
        [NNlilToggleLeft] _UseMain2ndTex              ("sMainColor2nd", Int) = 0
        [NNlilHDR]        _Color2nd                   ("sColor", Color) = (1,1,1,1)
                        _Main2ndTex                 ("Texture", 2D) = "white" {}
        [NNlilAngle]      _Main2ndTexAngle            ("sAngle", Float) = 0
        [NNlilUVAnim]     _Main2ndTex_ScrollRotate    ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _Main2ndTex_UVMode          ("UV Mode|UV0|UV1|UV2|UV3|MatCap", Int) = 0
        [NNlilEnum]       _Main2ndTex_Cull            ("sCullModes", Int) = 0
        [NNlilDecalAnim]  _Main2ndTexDecalAnimation   ("sDecalAnimations", Vector) = (1,1,1,30)
        [NNlilDecalSub]   _Main2ndTexDecalSubParam    ("sDecalSubParams", Vector) = (1,1,0,1)
        [NNlilToggle]     _Main2ndTexIsDecal          ("sAsDecal", Int) = 0
        [NNlilToggle]     _Main2ndTexIsLeftOnly       ("Left Only", Int) = 0
        [NNlilToggle]     _Main2ndTexIsRightOnly      ("Right Only", Int) = 0
        [NNlilToggle]     _Main2ndTexShouldCopy       ("Copy", Int) = 0
        [NNlilToggle]     _Main2ndTexShouldFlipMirror ("Flip Mirror", Int) = 0
        [NNlilToggle]     _Main2ndTexShouldFlipCopy   ("Flip Copy", Int) = 0
        [NNlilToggle]     _Main2ndTexIsMSDF           ("sAsMSDF", Int) = 0
        [NoScaleOffset] _Main2ndBlendMask           ("Mask", 2D) = "white" {}
        [NNlilEnum]       _Main2ndTexBlendMode        ("sBlendModes", Int) = 0
        [NNlilEnum]       _Main2ndTexAlphaMode        ("sAlphaModes", Int) = 0
                        _Main2ndEnableLighting      ("sEnableLighting", Range(0, 1)) = 1
                        _Main2ndDissolveMask        ("Dissolve Mask", 2D) = "white" {}
                        _Main2ndDissolveNoiseMask   ("Dissolve Noise Mask", 2D) = "gray" {}
        [NNlilUVAnim]     _Main2ndDissolveNoiseMask_ScrollRotate ("Scroll", Vector) = (0,0,0,0)
                        _Main2ndDissolveNoiseStrength ("Dissolve Noise Strength", float) = 0.1
        [NNlilHDR]        _Main2ndDissolveColor       ("sColor", Color) = (1,1,1,1)
        [NNlilDissolve]   _Main2ndDissolveParams      ("sDissolveParams", Vector) = (0,0,0.5,0.1)
        [NNlilDissolveP]  _Main2ndDissolvePos         ("Dissolve Position", Vector) = (0,0,0,0)
        [NNlilFFFB]       _Main2ndDistanceFade        ("sDistanceFadeSettings", Vector) = (0.1,0.01,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // Main3rd
        [NNlilToggleLeft] _UseMain3rdTex              ("sMainColor3rd", Int) = 0
        [NNlilHDR]        _Color3rd                   ("sColor", Color) = (1,1,1,1)
                        _Main3rdTex                 ("Texture", 2D) = "white" {}
        [NNlilAngle]      _Main3rdTexAngle            ("sAngle", Float) = 0
        [NNlilUVAnim]     _Main3rdTex_ScrollRotate    ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _Main3rdTex_UVMode          ("UV Mode|UV0|UV1|UV2|UV3|MatCap", Int) = 0
        [NNlilEnum]       _Main3rdTex_Cull            ("sCullModes", Int) = 0
        [NNlilDecalAnim]  _Main3rdTexDecalAnimation   ("sDecalAnimations", Vector) = (1,1,1,30)
        [NNlilDecalSub]   _Main3rdTexDecalSubParam    ("sDecalSubParams", Vector) = (1,1,0,1)
        [NNlilToggle]     _Main3rdTexIsDecal          ("sAsDecal", Int) = 0
        [NNlilToggle]     _Main3rdTexIsLeftOnly       ("Left Only", Int) = 0
        [NNlilToggle]     _Main3rdTexIsRightOnly      ("Right Only", Int) = 0
        [NNlilToggle]     _Main3rdTexShouldCopy       ("Copy", Int) = 0
        [NNlilToggle]     _Main3rdTexShouldFlipMirror ("Flip Mirror", Int) = 0
        [NNlilToggle]     _Main3rdTexShouldFlipCopy   ("Flip Copy", Int) = 0
        [NNlilToggle]     _Main3rdTexIsMSDF           ("sAsMSDF", Int) = 0
        [NoScaleOffset] _Main3rdBlendMask           ("Mask", 2D) = "white" {}
        [NNlilEnum]       _Main3rdTexBlendMode        ("sBlendModes", Int) = 0
        [NNlilEnum]       _Main3rdTexAlphaMode        ("sAlphaModes", Int) = 0
                        _Main3rdEnableLighting      ("sEnableLighting", Range(0, 1)) = 1
                        _Main3rdDissolveMask        ("Dissolve Mask", 2D) = "white" {}
                        _Main3rdDissolveNoiseMask   ("Dissolve Noise Mask", 2D) = "gray" {}
        [NNlilUVAnim]     _Main3rdDissolveNoiseMask_ScrollRotate ("Scroll", Vector) = (0,0,0,0)
                        _Main3rdDissolveNoiseStrength ("Dissolve Noise Strength", float) = 0.1
        [NNlilHDR]        _Main3rdDissolveColor       ("sColor", Color) = (1,1,1,1)
        [NNlilDissolve]   _Main3rdDissolveParams      ("sDissolveParams", Vector) = (0,0,0.5,0.1)
        [NNlilDissolveP]  _Main3rdDissolvePos         ("Dissolve Position", Vector) = (0,0,0,0)
        [NNlilFFFB]       _Main3rdDistanceFade        ("sDistanceFadeSettings", Vector) = (0.1,0.01,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // Alpha Mask
        [NNlilEnumLabel]  _AlphaMaskMode              ("sAlphaMaskModes", Int) = 0
                        _AlphaMask                  ("AlphaMask", 2D) = "white" {}
                        _AlphaMaskScale             ("Scale", Float) = 1
                        _AlphaMaskValue             ("Offset", Float) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // NormalMap
        [NNlilToggleLeft] _UseBumpMap                 ("sNormalMap", Int) = 0
        [Normal]        _BumpMap                    ("Normal Map", 2D) = "bump" {}
                        _BumpScale                  ("Scale", Range(-10,10)) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // NormalMap 2nd
        [NNlilToggleLeft] _UseBump2ndMap              ("sNormalMap2nd", Int) = 0
        [Normal]        _Bump2ndMap                 ("Normal Map", 2D) = "bump" {}
        [NNlilEnum]       _Bump2ndMap_UVMode          ("UV Mode|UV0|UV1|UV2|UV3", Int) = 0
                        _Bump2ndScale               ("Scale", Range(-10,10)) = 1
        [NoScaleOffset] _Bump2ndScaleMask           ("Mask", 2D) = "white" {}

        //----------------------------------------------------------------------------------------------------------------------
        // Anisotropy
        [NNlilToggleLeft] _UseAnisotropy              ("sAnisotropy", Int) = 0
        [Normal]        _AnisotropyTangentMap       ("Tangent Map", 2D) = "bump" {}
                        _AnisotropyScale            ("Scale", Range(-1,1)) = 1
        [NoScaleOffset] _AnisotropyScaleMask        ("Scale Mask", 2D) = "white" {}
                        _AnisotropyTangentWidth     ("sTangentWidth", Range(0,10)) = 1
                        _AnisotropyBitangentWidth   ("sBitangentWidth", Range(0,10)) = 1
                        _AnisotropyShift            ("sOffset", Range(-10,10)) = 0
                        _AnisotropyShiftNoiseScale  ("sNoiseStrength", Range(-1,1)) = 0
                        _AnisotropySpecularStrength ("sStrength", Range(0,10)) = 1
                        _Anisotropy2ndTangentWidth  ("sTangentWidth", Range(0,10)) = 1
                        _Anisotropy2ndBitangentWidth ("sBitangentWidth", Range(0,10)) = 1
                        _Anisotropy2ndShift         ("sOffset", Range(-10,10)) = 0
                        _Anisotropy2ndShiftNoiseScale ("sNoiseStrength", Range(-1,1)) = 0
                        _Anisotropy2ndSpecularStrength ("sStrength", Range(0,10)) = 0
                        _AnisotropyShiftNoiseMask   ("sNoise", 2D) = "white" {}
        [NNlilToggle]     _Anisotropy2Reflection      ("sReflection", Int) = 0
        [NNlilToggle]     _Anisotropy2MatCap          ("sMatCap", Int) = 0
        [NNlilToggle]     _Anisotropy2MatCap2nd       ("sMatCap2nd", Int) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Backlight
        [NNlilToggleLeft] _UseBacklight               ("sBacklight", Int) = 0
        [NNlilHDR]        _BacklightColor             ("sColor", Color) = (0.85,0.8,0.7,1.0)
        [NoScaleOffset] _BacklightColorTex          ("Texture", 2D) = "white" {}
                        _BacklightMainStrength      ("sMainColorPower", Range(0, 1)) = 0
                        _BacklightNormalStrength    ("sNormalStrength", Range(0, 1)) = 1.0
                        _BacklightBorder            ("Border", Range(0, 1)) = 0.35
                        _BacklightBlur              ("sBlur", Range(0, 1)) = 0.05
                        _BacklightDirectivity       ("sDirectivity", Float) = 5.0
                        _BacklightViewStrength      ("sViewDirectionStrength", Range(0, 1)) = 1
        [NNlilToggle]     _BacklightReceiveShadow     ("sReceiveShadow", Int) = 1
        [NNlilToggle]     _BacklightBackfaceMask      ("sBackfaceMask", Int) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // Shadow
        [NNlilToggleLeft] _UseShadow                  ("sShadow", Int) = 0
                        _ShadowStrength             ("sStrength", Range(0, 1)) = 1
        [NoScaleOffset] _ShadowStrengthMask         ("sStrength", 2D) = "white" {}
        [NNlilLOD]        _ShadowStrengthMaskLOD      ("LOD", Range(0, 1)) = 0
        [NoScaleOffset] _ShadowBorderMask           ("sBorder", 2D) = "white" {}
        [NNlilLOD]        _ShadowBorderMaskLOD        ("LOD", Range(0, 1)) = 0
        [NoScaleOffset] _ShadowBlurMask             ("sBlur", 2D) = "white" {}
        [NNlilLOD]        _ShadowBlurMaskLOD          ("LOD", Range(0, 1)) = 0
        [NNlilFFFF]       _ShadowAOShift              ("1st Scale|1st Offset|2nd Scale|2nd Offset", Vector) = (1,0,1,0)
        [NNlilFF]         _ShadowAOShift2             ("3rd Scale|3rd Offset", Vector) = (1,0,1,0)
        [NNlilToggle]     _ShadowPostAO               ("sIgnoreBorderProperties", Int) = 0
        [NNlilEnum]       _ShadowColorType            ("sShadowColorTypes", Int) = 0
                        _ShadowColor                ("Shadow Color", Color) = (0.82,0.76,0.85,1.0)
        [NoScaleOffset] _ShadowColorTex             ("Shadow Color", 2D) = "black" {}
                        _ShadowNormalStrength       ("sNormalStrength", Range(0, 1)) = 1.0
                        _ShadowBorder               ("sBorder", Range(0, 1)) = 0.5
                        _ShadowBlur                 ("sBlur", Range(0, 1)) = 0.1
                        _ShadowReceive              ("sReceiveShadow", Range(0, 1)) = 0
                        _Shadow2ndColor             ("2nd Color", Color) = (0.68,0.66,0.79,1)
        [NoScaleOffset] _Shadow2ndColorTex          ("2nd Color", 2D) = "black" {}
                        _Shadow2ndNormalStrength    ("sNormalStrength", Range(0, 1)) = 1.0
                        _Shadow2ndBorder            ("sBorder", Range(0, 1)) = 0.15
                        _Shadow2ndBlur              ("sBlur", Range(0, 1)) = 0.1
                        _Shadow2ndReceive           ("sReceiveShadow", Range(0, 1)) = 0
                        _Shadow3rdColor             ("3rd Color", Color) = (0,0,0,0)
        [NoScaleOffset] _Shadow3rdColorTex          ("3rd Color", 2D) = "black" {}
                        _Shadow3rdNormalStrength    ("sNormalStrength", Range(0, 1)) = 1.0
                        _Shadow3rdBorder            ("sBorder", Range(0, 1)) = 0.25
                        _Shadow3rdBlur              ("sBlur", Range(0, 1)) = 0.1
                        _Shadow3rdReceive           ("sReceiveShadow", Range(0, 1)) = 0
                        _ShadowBorderColor          ("sShadowBorderColor", Color) = (1,0.1,0,1)
                        _ShadowBorderRange          ("sShadowBorderRange", Range(0, 1)) = 0.08
                        _ShadowMainStrength         ("sContrast", Range(0, 1)) = 0
                        _ShadowEnvStrength          ("sShadowEnvStrength", Range(0, 1)) = 0
        [NNlilEnum]       _ShadowMaskType             ("sShadowMaskTypes", Int) = 0
                        _ShadowFlatBorder           ("sBorder", Range(-2, 2)) = 1
                        _ShadowFlatBlur             ("sBlur", Range(0.001, 2)) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // Rim Shade
        [NNlilToggleLeft] _UseRimShade                ("RimShade", Int) = 0
                        _RimShadeColor              ("sColor", Color) = (0.5,0.5,0.5,1.0)
        [NoScaleOffset] _RimShadeMask               ("Mask", 2D) = "white" {}
                        _RimShadeNormalStrength     ("sNormalStrength", Range(0, 1)) = 1.0
                        _RimShadeBorder             ("sBorder", Range(0, 1)) = 0.5
                        _RimShadeBlur               ("sBlur", Range(0, 1)) = 1.0
        [PowerSlider(3.0)]_RimShadeFresnelPower     ("sFresnelPower", Range(0.01, 50)) = 1.0

        //----------------------------------------------------------------------------------------------------------------------
        // Reflection
        [NNlilToggleLeft] _UseReflection              ("sReflection", Int) = 0
        // Smoothness
                        _Smoothness                 ("Smoothness", Range(0, 1)) = 1
        [NoScaleOffset] _SmoothnessTex              ("Smoothness", 2D) = "white" {}
        // Metallic
        [Gamma]         _Metallic                   ("Metallic", Range(0, 1)) = 0
        [NoScaleOffset] _MetallicGlossMap           ("Metallic", 2D) = "white" {}
        // Reflectance
        [Gamma]         _Reflectance                ("sReflectance", Range(0, 1)) = 0.04
        // Reflection
                        _GSAAStrength               ("GSAA", Range(0, 1)) = 0
        [NNlilToggle]     _ApplySpecular              ("Apply Specular", Int) = 1
        [NNlilToggle]     _ApplySpecularFA            ("sMultiLightSpecular", Int) = 1
        [NNlilToggle]     _SpecularToon               ("Specular Toon", Int) = 1
                        _SpecularNormalStrength     ("sNormalStrength", Range(0, 1)) = 1.0
                        _SpecularBorder             ("sBorder", Range(0, 1)) = 0.5
                        _SpecularBlur               ("sBlur", Range(0, 1)) = 0.0
        [NNlilToggle]     _ApplyReflection            ("sApplyReflection", Int) = 0
                        _ReflectionNormalStrength   ("sNormalStrength", Range(0, 1)) = 1.0
        [NNlilHDR]        _ReflectionColor            ("sColor", Color) = (1,1,1,1)
        [NoScaleOffset] _ReflectionColorTex         ("sColor", 2D) = "white" {}
        [NNlilToggle]     _ReflectionApplyTransparency ("sApplyTransparency", Int) = 1
        [NoScaleOffset] _ReflectionCubeTex          ("Cubemap Fallback", Cube) = "black" {}
        [NNlilHDR]        _ReflectionCubeColor        ("sColor", Color) = (0,0,0,1)
        [NNlilToggle]     _ReflectionCubeOverride     ("Override", Int) = 0
                        _ReflectionCubeEnableLighting ("sEnableLighting+ (Fallback)", Range(0, 1)) = 1
        [NNlilEnum]       _ReflectionBlendMode        ("sBlendModes", Int) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // MatCap
        [NNlilToggleLeft] _UseMatCap                  ("sMatCap", Int) = 0
        [NNlilHDR]        _MatCapColor                ("sColor", Color) = (1,1,1,1)
                        _MatCapTex                  ("Texture", 2D) = "white" {}
                        _MatCapMainStrength         ("sMainColorPower", Range(0, 1)) = 0
        [NNlilVec2R]      _MatCapBlendUV1             ("sBlendUV1", Vector) = (0,0,0,0)
        [NNlilToggle]     _MatCapZRotCancel           ("sMatCapZRotCancel", Int) = 1
        [NNlilToggle]     _MatCapPerspective          ("sFixPerspective", Int) = 1
                        _MatCapVRParallaxStrength   ("sVRParallaxStrength", Range(0, 1)) = 1
                        _MatCapBlend                ("Blend", Range(0, 1)) = 1
        [NoScaleOffset] _MatCapBlendMask            ("Mask", 2D) = "white" {}
                        _MatCapEnableLighting       ("sEnableLighting", Range(0, 1)) = 1
                        _MatCapShadowMask           ("sShadowMask", Range(0, 1)) = 0
        [NNlilToggle]     _MatCapBackfaceMask         ("sBackfaceMask", Int) = 0
                        _MatCapLod                  ("sBlur", Range(0, 10)) = 0
        [NNlilEnum]       _MatCapBlendMode            ("sBlendModes", Int) = 1
        [NNlilToggle]     _MatCapApplyTransparency    ("sApplyTransparency", Int) = 1
                        _MatCapNormalStrength       ("sNormalStrength", Range(0, 1)) = 1.0
        [NNlilToggle]     _MatCapCustomNormal         ("sMatCapCustomNormal", Int) = 0
        [Normal]        _MatCapBumpMap              ("Normal Map", 2D) = "bump" {}
                        _MatCapBumpScale            ("Scale", Range(-10,10)) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // MatCap 2nd
        [NNlilToggleLeft] _UseMatCap2nd               ("sMatCap2nd", Int) = 0
        [NNlilHDR]        _MatCap2ndColor             ("sColor", Color) = (1,1,1,1)
                        _MatCap2ndTex               ("Texture", 2D) = "white" {}
                        _MatCap2ndMainStrength      ("sMainColorPower", Range(0, 1)) = 0
        [NNlilVec2R]      _MatCap2ndBlendUV1          ("sBlendUV1", Vector) = (0,0,0,0)
        [NNlilToggle]     _MatCap2ndZRotCancel        ("sMatCapZRotCancel", Int) = 1
        [NNlilToggle]     _MatCap2ndPerspective       ("sFixPerspective", Int) = 1
                        _MatCap2ndVRParallaxStrength ("sVRParallaxStrength", Range(0, 1)) = 1
                        _MatCap2ndBlend             ("Blend", Range(0, 1)) = 1
        [NoScaleOffset] _MatCap2ndBlendMask         ("Mask", 2D) = "white" {}
                        _MatCap2ndEnableLighting    ("sEnableLighting", Range(0, 1)) = 1
                        _MatCap2ndShadowMask        ("sShadowMask", Range(0, 1)) = 0
        [NNlilToggle]     _MatCap2ndBackfaceMask      ("sBackfaceMask", Int) = 0
                        _MatCap2ndLod               ("sBlur", Range(0, 10)) = 0
        [NNlilEnum]       _MatCap2ndBlendMode         ("sBlendModes", Int) = 1
        [NNlilToggle]     _MatCap2ndApplyTransparency ("sApplyTransparency", Int) = 1
                        _MatCap2ndNormalStrength    ("sNormalStrength", Range(0, 1)) = 1.0
        [NNlilToggle]     _MatCap2ndCustomNormal      ("sMatCapCustomNormal", Int) = 0
        [Normal]        _MatCap2ndBumpMap           ("Normal Map", 2D) = "bump" {}
                        _MatCap2ndBumpScale         ("Scale", Range(-10,10)) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // Rim
        [NNlilToggleLeft] _UseRim                     ("sRimLight", Int) = 0
        [NNlilHDR]        _RimColor                   ("sColor", Color) = (0.66,0.5,0.48,1)
        [NoScaleOffset] _RimColorTex                ("Texture", 2D) = "white" {}
                        _RimMainStrength            ("sMainColorPower", Range(0, 1)) = 0
                        _RimNormalStrength          ("sNormalStrength", Range(0, 1)) = 1.0
                        _RimBorder                  ("sBorder", Range(0, 1)) = 0.5
                        _RimBlur                    ("sBlur", Range(0, 1)) = 0.65
        [PowerSlider(3.0)]_RimFresnelPower          ("sFresnelPower", Range(0.01, 50)) = 3.5
                        _RimEnableLighting          ("sEnableLighting", Range(0, 1)) = 1
                        _RimShadowMask              ("sShadowMask", Range(0, 1)) = 0.5
        [NNlilToggle]     _RimBackfaceMask            ("sBackfaceMask", Int) = 1
                        _RimVRParallaxStrength      ("sVRParallaxStrength", Range(0, 1)) = 1
        [NNlilToggle]     _RimApplyTransparency       ("sApplyTransparency", Int) = 1
                        _RimDirStrength             ("sRimLightDirection", Range(0, 1)) = 0
                        _RimDirRange                ("sRimDirectionRange", Range(-1, 1)) = 0
                        _RimIndirRange              ("sRimIndirectionRange", Range(-1, 1)) = 0
        [NNlilHDR]        _RimIndirColor              ("sColor", Color) = (1,1,1,1)
                        _RimIndirBorder             ("sBorder", Range(0, 1)) = 0.5
                        _RimIndirBlur               ("sBlur", Range(0, 1)) = 0.1
        [NNlilEnum]       _RimBlendMode               ("sBlendModes", Int) = 1

        //----------------------------------------------------------------------------------------------------------------------
        // Glitter
        [NNlilToggleLeft] _UseGlitter                 ("sGlitter", Int) = 0
        [NNlilEnum]       _GlitterUVMode              ("UV Mode|UV0|UV1", Int) = 0
        [NNlilHDR]        _GlitterColor               ("sColor", Color) = (1,1,1,1)
                        _GlitterColorTex            ("Texture", 2D) = "white" {}
        [NNlilEnum]       _GlitterColorTex_UVMode     ("UV Mode|UV0|UV1|UV2|UV3", Int) = 0
                        _GlitterMainStrength        ("sMainColorPower", Range(0, 1)) = 0
                        _GlitterNormalStrength      ("sNormalStrength", Range(0, 1)) = 1.0
                        _GlitterScaleRandomize      ("sRandomize+ (Size)", Range(0, 1)) = 0
        [NNlilToggle]     _GlitterApplyShape          ("Shape", Int) = 0
                        _GlitterShapeTex            ("Texture", 2D) = "white" {}
        [NNlilVec2]       _GlitterAtras               ("Atras", Vector) = (1,1,0,0)
        [NNlilToggle]     _GlitterAngleRandomize      ("sRandomize+ (+sAngle+)", Int) = 0
        [NNlilGlitParam1] _GlitterParams1             ("Tiling|Particle Size|Contrast", Vector) = (256,256,0.16,50)
        [NNlilGlitParam2] _GlitterParams2             ("sGlitterParams2", Vector) = (0.25,0,0,0)
                        _GlitterPostContrast        ("sPostContrast", Float) = 1
                        _GlitterSensitivity         ("Sensitivity", Float) = 0.25
                        _GlitterEnableLighting      ("sEnableLighting", Range(0, 1)) = 1
                        _GlitterShadowMask          ("sShadowMask", Range(0, 1)) = 0
        [NNlilToggle]     _GlitterBackfaceMask        ("sBackfaceMask", Int) = 0
        [NNlilToggle]     _GlitterApplyTransparency   ("sApplyTransparency", Int) = 1
                        _GlitterVRParallaxStrength  ("sVRParallaxStrength", Range(0, 1)) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Emmision
        [NNlilToggleLeft] _UseEmission                ("sEmission", Int) = 0
        [HDR][NNlilHDR]   _EmissionColor              ("sColor", Color) = (1,1,1,1)
                        _EmissionMap                ("Texture", 2D) = "white" {}
        [NNlilUVAnim]     _EmissionMap_ScrollRotate   ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _EmissionMap_UVMode         ("UV Mode|UV0|UV1|UV2|UV3|Rim", Int) = 0
                        _EmissionMainStrength       ("sMainColorPower", Range(0, 1)) = 0
                        _EmissionBlend              ("Blend", Range(0,1)) = 1
                        _EmissionBlendMask          ("Mask", 2D) = "white" {}
        [NNlilUVAnim]     _EmissionBlendMask_ScrollRotate ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _EmissionBlendMode          ("sBlendModes", Int) = 1
        [NNlilBlink]      _EmissionBlink              ("sBlinkSettings", Vector) = (0,0,3.141593,0)
        [NNlilToggle]     _EmissionUseGrad            ("sGradation", Int) = 0
        [NoScaleOffset] _EmissionGradTex            ("Gradation Texture", 2D) = "white" {}
                        _EmissionGradSpeed          ("Gradation Speed", Float) = 1
                        _EmissionParallaxDepth      ("sParallaxDepth", float) = 0
                        _EmissionFluorescence       ("sFluorescence", Range(0,1)) = 0
        // Gradation
        [HideInInspector] _egci ("", Int) = 2
        [HideInInspector] _egai ("", Int) = 2
        [HideInInspector] _egc0 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc1 ("", Color) = (1,1,1,1)
        [HideInInspector] _egc2 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc3 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc4 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc5 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc6 ("", Color) = (1,1,1,0)
        [HideInInspector] _egc7 ("", Color) = (1,1,1,0)
        [HideInInspector] _ega0 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega1 ("", Color) = (1,0,0,1)
        [HideInInspector] _ega2 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega3 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega4 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega5 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega6 ("", Color) = (1,0,0,0)
        [HideInInspector] _ega7 ("", Color) = (1,0,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // Emmision2nd
        [NNlilToggleLeft] _UseEmission2nd             ("sEmission2nd", Int) = 0
        [HDR][NNlilHDR]   _Emission2ndColor           ("sColor", Color) = (1,1,1,1)
                        _Emission2ndMap             ("Texture", 2D) = "white" {}
        [NNlilUVAnim]     _Emission2ndMap_ScrollRotate ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _Emission2ndMap_UVMode      ("UV Mode|UV0|UV1|UV2|UV3|Rim", Int) = 0
                        _Emission2ndMainStrength    ("sMainColorPower", Range(0, 1)) = 0
                        _Emission2ndBlend           ("Blend", Range(0,1)) = 1
                        _Emission2ndBlendMask       ("Mask", 2D) = "white" {}
        [NNlilUVAnim]     _Emission2ndBlendMask_ScrollRotate ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _Emission2ndBlendMode       ("sBlendModes", Int) = 1
        [NNlilBlink]      _Emission2ndBlink           ("sBlinkSettings", Vector) = (0,0,3.141593,0)
        [NNlilToggle]     _Emission2ndUseGrad         ("sGradation", Int) = 0
        [NoScaleOffset] _Emission2ndGradTex         ("Gradation Texture", 2D) = "white" {}
                        _Emission2ndGradSpeed       ("Gradation Speed", Float) = 1
                        _Emission2ndParallaxDepth   ("sParallaxDepth", float) = 0
                        _Emission2ndFluorescence    ("sFluorescence", Range(0,1)) = 0
        // Gradation
        [HideInInspector] _e2gci ("", Int) = 2
        [HideInInspector] _e2gai ("", Int) = 2
        [HideInInspector] _e2gc0 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc1 ("", Color) = (1,1,1,1)
        [HideInInspector] _e2gc2 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc3 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc4 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc5 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc6 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2gc7 ("", Color) = (1,1,1,0)
        [HideInInspector] _e2ga0 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga1 ("", Color) = (1,0,0,1)
        [HideInInspector] _e2ga2 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga3 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga4 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga5 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga6 ("", Color) = (1,0,0,0)
        [HideInInspector] _e2ga7 ("", Color) = (1,0,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // Parallax
        [NNlilToggleLeft] _UseParallax                ("sParallax", Int) = 0
        [NNlilToggle]     _UsePOM                     ("sPOM", Int) = 0
        [NoScaleOffset] _ParallaxMap                ("Parallax Map", 2D) = "gray" {}
                        _Parallax                   ("Parallax Scale", float) = 0.02
                        _ParallaxOffset             ("sParallaxOffset", float) = 0.5

        //----------------------------------------------------------------------------------------------------------------------
        // Distance Fade
        [NNlilHDR]        _DistanceFadeColor          ("sColor", Color) = (0,0,0,1)
        [NNlilFFFB]       _DistanceFade               ("sDistanceFadeSettings", Vector) = (0.1,0.01,0,0)
        [NNlilEnum]       _DistanceFadeMode           ("sDistanceFadeModes", Int) = 0
        [NNlilHDR]        _DistanceFadeRimColor       ("sColor", Color) = (0,0,0,0)
        [PowerSlider(3.0)]_DistanceFadeRimFresnelPower ("sFresnelPower", Range(0.01, 50)) = 5.0

        //----------------------------------------------------------------------------------------------------------------------
        // AudioLink
        [NNlilToggleLeft] _UseAudioLink               ("sAudioLink", Int) = 0
        [NNlilFRFR]       _AudioLinkDefaultValue      ("Strength|Blink Strength|Blink Speed|Blink Threshold", Vector) = (0.0,0.0,2.0,0.75)
        [NNlilEnum]       _AudioLinkUVMode            ("sAudioLinkUVModes", Int) = 1
        [NNlilALUVParams] _AudioLinkUVParams          ("Scale|Offset|sAngle|Band|Bass|Low Mid|High Mid|Treble", Vector) = (0.25,0,0,0.125)
        [NNlilVec3]       _AudioLinkStart             ("sAudioLinkStartPosition", Vector) = (0.0,0.0,0.0,0.0)
                        _AudioLinkMask              ("Mask", 2D) = "blue" {}
        [NNlilUVAnim]     _AudioLinkMask_ScrollRotate ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilEnum]       _AudioLinkMask_UVMode       ("UV Mode|UV0|UV1|UV2|UV3", Int) = 0
        [NNlilToggle]     _AudioLink2Main2nd          ("sMainColor2nd", Int) = 0
        [NNlilToggle]     _AudioLink2Main3rd          ("sMainColor3rd", Int) = 0
        [NNlilToggle]     _AudioLink2Emission         ("sEmission", Int) = 0
        [NNlilToggle]     _AudioLink2EmissionGrad     ("sEmission+sGradation", Int) = 0
        [NNlilToggle]     _AudioLink2Emission2nd      ("sEmission2nd", Int) = 0
        [NNlilToggle]     _AudioLink2Emission2ndGrad  ("sEmission2nd+sGradation", Int) = 0
        [NNlilToggle]     _AudioLink2Vertex           ("sVertex", Int) = 0
        [NNlilEnum]       _AudioLinkVertexUVMode      ("sAudioLinkVertexUVModes", Int) = 1
        [NNlilALUVParams] _AudioLinkVertexUVParams    ("Scale|Offset|sAngle|Band|Bass|Low Mid|High Mid|Treble", Vector) = (0.25,0,0,0.125)
        [NNlilVec3]       _AudioLinkVertexStart       ("sAudioLinkStartPosition", Vector) = (0.0,0.0,0.0,0.0)
        [NNlilVec3Float]  _AudioLinkVertexStrength    ("sAudioLinkVertexStrengths", Vector) = (0.0,0.0,0.0,1.0)
        [NNlilToggle]     _AudioLinkAsLocal           ("sAudioLinkAsLocal", Int) = 0
        [NoScaleOffset] _AudioLinkLocalMap          ("Local Map", 2D) = "black" {}
        [NNlilALLocal]    _AudioLinkLocalMapParams    ("sAudioLinkLocalMapParams", Vector) = (120,1,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // Dissolve
                        _DissolveMask               ("Dissolve Mask", 2D) = "white" {}
                        _DissolveNoiseMask          ("Dissolve Noise Mask", 2D) = "gray" {}
        [NNlilUVAnim]     _DissolveNoiseMask_ScrollRotate ("Scroll", Vector) = (0,0,0,0)
                        _DissolveNoiseStrength      ("Dissolve Noise Strength", float) = 0.1
        [NNlilHDR]        _DissolveColor              ("sColor", Color) = (1,1,1,1)
        [NNlilDissolve]   _DissolveParams             ("sDissolveParamsModes", Vector) = (0,0,0.5,0.1)
        [NNlilDissolveP]  _DissolvePos                ("Dissolve Position", Vector) = (0,0,0,0)

        //----------------------------------------------------------------------------------------------------------------------
        // ID Mask
        // _IDMaskCompile will enable compilation of IDMask-related systems. For compatibility, setting certain
        // parameters to non-zero values will also enable the IDMask feature, but this enable switch ensures that
        // animator-controlled IDMasked meshes will be compiled correctly. Note that this _only_ controls compilation,
        // and is ignored at runtime.
        [ToggleUI]      _IDMaskCompile              ("_IDMaskCompile", Int) = 0
        [NNlilEnum]       _IDMaskFrom                 ("_IDMaskFrom|0: UV0|1: UV1|2: UV2|3: UV3|4: UV4|5: UV5|6: UV6|7: UV7|8: VertexID", Int) = 8
        [ToggleUI]      _IDMask1                    ("_IDMask1", Int) = 0
        [ToggleUI]      _IDMask2                    ("_IDMask2", Int) = 0
        [ToggleUI]      _IDMask3                    ("_IDMask3", Int) = 0
        [ToggleUI]      _IDMask4                    ("_IDMask4", Int) = 0
        [ToggleUI]      _IDMask5                    ("_IDMask5", Int) = 0
        [ToggleUI]      _IDMask6                    ("_IDMask6", Int) = 0
        [ToggleUI]      _IDMask7                    ("_IDMask7", Int) = 0
        [ToggleUI]      _IDMask8                    ("_IDMask8", Int) = 0
        [ToggleUI]      _IDMaskIsBitmap             ("_IDMaskIsBitmap", Int) = 0
                        _IDMaskIndex1               ("_IDMaskIndex1", Int) = 0
                        _IDMaskIndex2               ("_IDMaskIndex2", Int) = 0
                        _IDMaskIndex3               ("_IDMaskIndex3", Int) = 0
                        _IDMaskIndex4               ("_IDMaskIndex4", Int) = 0
                        _IDMaskIndex5               ("_IDMaskIndex5", Int) = 0
                        _IDMaskIndex6               ("_IDMaskIndex6", Int) = 0
                        _IDMaskIndex7               ("_IDMaskIndex7", Int) = 0
                        _IDMaskIndex8               ("_IDMaskIndex8", Int) = 0

        [ToggleUI]      _IDMaskControlsDissolve     ("_IDMaskControlsDissolve", Int) = 0
        [ToggleUI]      _IDMaskPrior1               ("_IDMaskPrior1", Int) = 0
        [ToggleUI]      _IDMaskPrior2               ("_IDMaskPrior2", Int) = 0
        [ToggleUI]      _IDMaskPrior3               ("_IDMaskPrior3", Int) = 0
        [ToggleUI]      _IDMaskPrior4               ("_IDMaskPrior4", Int) = 0
        [ToggleUI]      _IDMaskPrior5               ("_IDMaskPrior5", Int) = 0
        [ToggleUI]      _IDMaskPrior6               ("_IDMaskPrior6", Int) = 0
        [ToggleUI]      _IDMaskPrior7               ("_IDMaskPrior7", Int) = 0
        [ToggleUI]      _IDMaskPrior8               ("_IDMaskPrior8", Int) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // UDIM Discard
        [NNlilToggleLeft] _UDIMDiscardCompile         ("sUDIMDiscard", Int) = 0
        [NNlilEnum]       _UDIMDiscardUV              ("sUDIMDiscardUV|0: UV0|1: UV1|2: UV2|3: UV3", Int) = 0
        [NNlilEnum]       _UDIMDiscardMode            ("sUDIMDiscardMode|0: Vertex|1: Pixel (slower)", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow3_3          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow3_2          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow3_1          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow3_0          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow2_3          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow2_2          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow2_1          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow2_0          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow1_3          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow1_2          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow1_1          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow1_0          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow0_3          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow0_2          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow0_1          ("", Int) = 0
        [NNlilToggle]     _UDIMDiscardRow0_0          ("", Int) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Outline
        [NNlilHDR]        _OutlineColor               ("sColor", Color) = (0.6,0.56,0.73,1)
                        _OutlineTex                 ("Texture", 2D) = "white" {}
        [NNlilUVAnim]     _OutlineTex_ScrollRotate    ("sScrollRotates", Vector) = (0,0,0,0)
        [NNlilHSVG]       _OutlineTexHSVG             ("sHSVGs", Vector) = (0,1,1,1)
        [NNlilHDR]        _OutlineLitColor            ("sColor", Color) = (1.0,0.2,0,0)
        [NNlilToggle]     _OutlineLitApplyTex         ("sColorFromMain", Int) = 0
                        _OutlineLitScale            ("Scale", Float) = 10
                        _OutlineLitOffset           ("Offset", Float) = -8
        [NNlilToggle]     _OutlineLitShadowReceive    ("sReceiveShadow", Int) = 0
        [NNlilOLWidth]    _OutlineWidth               ("Width", Range(0,1)) = 0.08
        [NoScaleOffset] _OutlineWidthMask           ("Width", 2D) = "white" {}
                        _OutlineFixWidth            ("sFixWidth", Range(0,1)) = 0.5
        [NNlilEnum]       _OutlineVertexR2Width       ("sOutlineVertexColorUsages", Int) = 0
        [NNlilToggle]     _OutlineDeleteMesh          ("sDeleteMesh0", Int) = 0
        [NoScaleOffset][Normal] _OutlineVectorTex   ("Vector", 2D) = "bump" {}
        [NNlilEnum]       _OutlineVectorUVMode        ("UV Mode|UV0|UV1|UV2|UV3", Int) = 0
                        _OutlineVectorScale         ("Vector scale", Range(-10,10)) = 1
                        _OutlineEnableLighting      ("sEnableLighting", Range(0, 1)) = 1
                        _OutlineZBias               ("Z Bias", Float) = 0
        [NNlilToggle]     _OutlineDisableInVR         ("sDisableInVR", Int) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Tessellation
                        _TessEdge                   ("sTessellationEdge", Range(1, 100)) = 10
                        _TessStrength               ("sStrength", Range(0, 1)) = 0.5
                        _TessShrink                 ("sTessellationShrink", Range(0, 1)) = 0.0
        [IntRange]      _TessFactorMax              ("sTessellationFactor", Range(1, 8)) = 3

        //----------------------------------------------------------------------------------------------------------------------
        // For Multi
        [NNlilToggleLeft] _UseOutline                 ("Use Outline", Int) = 0
        [NNlilEnum]       _TransparentMode            ("Rendering Mode|Opaque|Cutout|Transparent|Refraction|Fur|FurCutout|Gem", Int) = 0
        [NNlilToggle]     _UseClippingCanceller       ("sSettingClippingCanceller", Int) = 0
        [NNlilToggle]     _AsOverlay                  ("sAsOverlay", Int) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Save (Unused)
        [HideInInspector]                               _BaseColor          ("sColor", Color) = (1,1,1,1)
        [HideInInspector]                               _BaseMap            ("Texture", 2D) = "white" {}
        [HideInInspector]                               _BaseColorMap       ("Texture", 2D) = "white" {}
        [HideInInspector]                               _lilToonVersion     ("Version", Int) = 45

        //----------------------------------------------------------------------------------------------------------------------
        // VRChat
        _Ramp ("Shadow Ramp", 2D) = "white" {}

        //----------------------------------------------------------------------------------------------------------------------
        // Advanced
        [NNlilEnum]                                       _Cull               ("sCullModes", Int) = 2
        [Enum(UnityEngine.Rendering.BlendMode)]         _SrcBlend           ("sSrcBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _DstBlend           ("sDstBlendRGB", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _SrcBlendAlpha      ("sSrcBlendAlpha", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _DstBlendAlpha      ("sDstBlendAlpha", Int) = 10
        [Enum(UnityEngine.Rendering.BlendOp)]           _BlendOp            ("sBlendOpRGB", Int) = 0
        [Enum(UnityEngine.Rendering.BlendOp)]           _BlendOpAlpha       ("sBlendOpAlpha", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _SrcBlendFA         ("sSrcBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _DstBlendFA         ("sDstBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _SrcBlendAlphaFA    ("sSrcBlendAlpha", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _DstBlendAlphaFA    ("sDstBlendAlpha", Int) = 1
        [Enum(UnityEngine.Rendering.BlendOp)]           _BlendOpFA          ("sBlendOpRGB", Int) = 4
        [Enum(UnityEngine.Rendering.BlendOp)]           _BlendOpAlphaFA     ("sBlendOpAlpha", Int) = 4
        [NNlilToggle]                                     _ZClip              ("sZClip", Int) = 1
        [NNlilToggle]                                     _ZWrite             ("sZWrite", Int) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)]   _ZTest              ("sZTest", Int) = 4
        [IntRange]                                      _StencilRef         ("Ref", Range(0, 255)) = 0
        [IntRange]                                      _StencilReadMask    ("ReadMask", Range(0, 255)) = 255
        [IntRange]                                      _StencilWriteMask   ("WriteMask", Range(0, 255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)]   _StencilComp        ("Comp", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)]         _StencilPass        ("Pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)]         _StencilFail        ("Fail", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)]         _StencilZFail       ("ZFail", Float) = 0
                                                        _OffsetFactor       ("sOffsetFactor", Float) = 0
                                                        _OffsetUnits        ("sOffsetUnits", Float) = 0
        [NNlilColorMask]                                  _ColorMask          ("sColorMask", Int) = 15
        [NNlilToggle]                                     _AlphaToMask        ("sAlphaToMask", Int) = 0
                                                        _lilShadowCasterBias ("Shadow Caster Bias", Float) = 0

        //----------------------------------------------------------------------------------------------------------------------
        // Outline Advanced
        [NNlilEnum]                                       _OutlineCull                ("sCullModes", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineSrcBlend            ("sSrcBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineDstBlend            ("sDstBlendRGB", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineSrcBlendAlpha       ("sSrcBlendAlpha", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineDstBlendAlpha       ("sDstBlendAlpha", Int) = 10
        [Enum(UnityEngine.Rendering.BlendOp)]           _OutlineBlendOp             ("sBlendOpRGB", Int) = 0
        [Enum(UnityEngine.Rendering.BlendOp)]           _OutlineBlendOpAlpha        ("sBlendOpAlpha", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineSrcBlendFA          ("sSrcBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineDstBlendFA          ("sDstBlendRGB", Int) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineSrcBlendAlphaFA     ("sSrcBlendAlpha", Int) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]         _OutlineDstBlendAlphaFA     ("sDstBlendAlpha", Int) = 1
        [Enum(UnityEngine.Rendering.BlendOp)]           _OutlineBlendOpFA           ("sBlendOpRGB", Int) = 4
        [Enum(UnityEngine.Rendering.BlendOp)]           _OutlineBlendOpAlphaFA      ("sBlendOpAlpha", Int) = 4
        [NNlilToggle]                                     _OutlineZClip               ("sZClip", Int) = 1
        [NNlilToggle]                                     _OutlineZWrite              ("sZWrite", Int) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)]   _OutlineZTest               ("sZTest", Int) = 2
        [IntRange]                                      _OutlineStencilRef          ("Ref", Range(0, 255)) = 0
        [IntRange]                                      _OutlineStencilReadMask     ("ReadMask", Range(0, 255)) = 255
        [IntRange]                                      _OutlineStencilWriteMask    ("WriteMask", Range(0, 255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)]   _OutlineStencilComp         ("Comp", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)]         _OutlineStencilPass         ("Pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)]         _OutlineStencilFail         ("Fail", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)]         _OutlineStencilZFail        ("ZFail", Float) = 0
                                                        _OutlineOffsetFactor        ("sOffsetFactor", Float) = 0
                                                        _OutlineOffsetUnits         ("sOffsetUnits", Float) = 0
        [NNlilColorMask]                                  _OutlineColorMask           ("sColorMask", Int) = 15
        [NNlilToggle]                                     _OutlineAlphaToMask         ("sAlphaToMask", Int) = 0
    }

    HLSLINCLUDE
        #define LIL_RENDER 0
        #define NN_GLOBAL_MASK_COLOR_SUPPORTED
        #define NN_GLOBAL_MASK_ARRAY_PILOT
        #define NN_RGBA_ALBEDO_ARRAY_PILOT
        #define NN_RGBA_NORMAL_ARRAY_PILOT
    ENDHLSL

    SubShader
    {
        HLSLINCLUDE
            #define LIL_FEATURE_ANIMATE_MAIN_UV
            #define LIL_FEATURE_MAIN_TONE_CORRECTION
            #define LIL_FEATURE_MAIN_GRADATION_MAP
            #define LIL_FEATURE_MAIN2ND
            #define LIL_FEATURE_MAIN3RD
            #define LIL_FEATURE_DECAL
            #define LIL_FEATURE_ANIMATE_DECAL
            #define LIL_FEATURE_LAYER_DISSOLVE
            #define LIL_FEATURE_ALPHAMASK
            #define LIL_FEATURE_SHADOW
            #define LIL_FEATURE_RECEIVE_SHADOW
            #define LIL_FEATURE_SHADOW_3RD
            #define LIL_FEATURE_SHADOW_LUT
            #define LIL_FEATURE_RIMSHADE
            #define LIL_FEATURE_EMISSION_1ST
            #define LIL_FEATURE_EMISSION_2ND
            #define LIL_FEATURE_ANIMATE_EMISSION_UV
            #define LIL_FEATURE_ANIMATE_EMISSION_MASK_UV
            #define LIL_FEATURE_EMISSION_GRADATION
            #define LIL_FEATURE_NORMAL_1ST
            #define LIL_FEATURE_NORMAL_2ND
            #define LIL_FEATURE_ANISOTROPY
            #define LIL_FEATURE_REFLECTION
            #define LIL_FEATURE_MATCAP
            #define LIL_FEATURE_MATCAP_2ND
            #define LIL_FEATURE_RIMLIGHT
            #define LIL_FEATURE_RIMLIGHT_DIRECTION
            #define LIL_FEATURE_GLITTER
            #define LIL_FEATURE_BACKLIGHT
            #define LIL_FEATURE_PARALLAX
            #define LIL_FEATURE_POM
            #define LIL_FEATURE_DISTANCE_FADE
            #define LIL_FEATURE_AUDIOLINK
            #define LIL_FEATURE_AUDIOLINK_VERTEX
            #define LIL_FEATURE_AUDIOLINK_LOCAL
            #define LIL_FEATURE_DISSOLVE
            #define LIL_FEATURE_DITHER
            #define LIL_FEATURE_IDMASK
            #define LIL_FEATURE_UDIMDISCARD
            #define LIL_FEATURE_OUTLINE_TONE_CORRECTION
            #define LIL_FEATURE_OUTLINE_RECEIVE_SHADOW
            #define LIL_FEATURE_ANIMATE_OUTLINE_UV
            #define LIL_FEATURE_FUR_COLLISION
            #define LIL_FEATURE_MainGradationTex
            #define LIL_FEATURE_MainColorAdjustMask
            #define LIL_FEATURE_Main2ndTex
            #define LIL_FEATURE_Main2ndBlendMask
            #define LIL_FEATURE_Main2ndDissolveMask
            #define LIL_FEATURE_Main2ndDissolveNoiseMask
            #define LIL_FEATURE_Main3rdTex
            #define LIL_FEATURE_Main3rdBlendMask
            #define LIL_FEATURE_Main3rdDissolveMask
            #define LIL_FEATURE_Main3rdDissolveNoiseMask
            #define LIL_FEATURE_AlphaMask
            #define LIL_FEATURE_BumpMap
            #define LIL_FEATURE_Bump2ndMap
            #define LIL_FEATURE_Bump2ndScaleMask
            #define LIL_FEATURE_AnisotropyTangentMap
            #define LIL_FEATURE_AnisotropyScaleMask
            #define LIL_FEATURE_AnisotropyShiftNoiseMask
            #define LIL_FEATURE_ShadowBorderMask
            #define LIL_FEATURE_ShadowBlurMask
            #define LIL_FEATURE_ShadowStrengthMask
            #define LIL_FEATURE_ShadowColorTex
            #define LIL_FEATURE_Shadow2ndColorTex
            #define LIL_FEATURE_Shadow3rdColorTex
            #define LIL_FEATURE_RimShadeMask
            #define LIL_FEATURE_BacklightColorTex
            #define LIL_FEATURE_SmoothnessTex
            #define LIL_FEATURE_MetallicGlossMap
            #define LIL_FEATURE_ReflectionColorTex
            #define LIL_FEATURE_ReflectionCubeTex
            #define LIL_FEATURE_MatCapTex
            #define LIL_FEATURE_MatCapBlendMask
            #define LIL_FEATURE_MatCapBumpMap
            #define LIL_FEATURE_MatCap2ndTex
            #define LIL_FEATURE_MatCap2ndBlendMask
            #define LIL_FEATURE_MatCap2ndBumpMap
            #define LIL_FEATURE_RimColorTex
            #define LIL_FEATURE_GlitterColorTex
            #define LIL_FEATURE_GlitterShapeTex
            #define LIL_FEATURE_EmissionMap
            #define LIL_FEATURE_EmissionBlendMask
            #define LIL_FEATURE_EmissionGradTex
            #define LIL_FEATURE_Emission2ndMap
            #define LIL_FEATURE_Emission2ndBlendMask
            #define LIL_FEATURE_Emission2ndGradTex
            #define LIL_FEATURE_ParallaxMap
            #define LIL_FEATURE_AudioLinkMask
            #define LIL_FEATURE_AudioLinkLocalMap
            #define LIL_FEATURE_DissolveMask
            #define LIL_FEATURE_DissolveNoiseMask
            #define LIL_FEATURE_OutlineTex
            #define LIL_FEATURE_OutlineWidthMask
            #define LIL_FEATURE_OutlineVectorTex
            #define LIL_FEATURE_FurNoiseMask
            #define LIL_FEATURE_FurMask
            #define LIL_FEATURE_FurLengthMask
            #define LIL_FEATURE_FurVectorTex
            #define LIL_OPTIMIZE_APPLY_SHADOW_FA
            #define LIL_OPTIMIZE_USE_FORWARDADD
            #define LIL_OPTIMIZE_USE_VERTEXLIGHT
            #define LIL_FEATURE_VRCLIGHTVOLUMES_WITHOUTPACKAGE
            #pragma skip_variants LIGHTMAP_ON DYNAMICLIGHTMAP_ON LIGHTMAP_SHADOW_MIXING SHADOWS_SHADOWMASK DIRLIGHTMAP_COMBINED _MIXED_LIGHTING_SUBTRACTIVE
            #pragma target 3.5
            #pragma fragmentoption ARB_precision_hint_fastest

            #pragma skip_variants DECALS_OFF DECALS_3RT DECALS_4RT DECAL_SURFACE_GRADIENT _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma skip_variants _ADDITIONAL_LIGHT_SHADOWS
            #pragma skip_variants PROBE_VOLUMES_OFF PROBE_VOLUMES_L1 PROBE_VOLUMES_L2
            #pragma skip_variants _SCREEN_SPACE_OCCLUSION
        ENDHLSL


        // Forward
        Pass
        {
            Name "FORWARD"
            Tags {"LightMode" = "ForwardBase"}

            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            Cull [_Cull]
            ZClip [_ZClip]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            ColorMask [_ColorMask]
            Offset [_OffsetFactor], [_OffsetUnits]
            BlendOp [_BlendOp], [_BlendOpAlpha]
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_vertex _ FOG_LINEAR FOG_EXP FOG_EXP2
            #pragma multi_compile_instancing
            #define LIL_PASS_FORWARD
            #define NN_OPAQUE_VISIBILITY_PILOT

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_forward.hlsl"

            ENDHLSL
        }

        // Forward Outline
        Pass
        {
            Name "FORWARD_OUTLINE"
            Tags {"LightMode" = "ForwardBase"}

            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
            Cull [_OutlineCull]
            ZClip [_OutlineZClip]
            ZWrite [_OutlineZWrite]
            ZTest [_OutlineZTest]
            ColorMask [_OutlineColorMask]
            Offset [_OutlineOffsetFactor], [_OutlineOffsetUnits]
            BlendOp [_OutlineBlendOp], [_OutlineBlendOpAlpha]
            Blend [_OutlineSrcBlend] [_OutlineDstBlend], [_OutlineSrcBlendAlpha] [_OutlineDstBlendAlpha]
            AlphaToMask [_OutlineAlphaToMask]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_vertex _ FOG_LINEAR FOG_EXP FOG_EXP2
            #pragma multi_compile_instancing
            #define LIL_PASS_FORWARD
            #define NN_OPAQUE_VISIBILITY_PILOT

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #define LIL_OUTLINE
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_forward.hlsl"

            ENDHLSL
        }

        //----------------------------------------------------------------------------------------------------------------------
        // ForwardAdd Start
        //

        // ForwardAdd
        Pass
        {
            Name "FORWARD_ADD"
            Tags {"LightMode" = "ForwardAdd"}

            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            Cull [_Cull]
            ZClip [_ZClip]
            ZWrite Off
            ZTest LEqual
            ColorMask [_ColorMask]
            Offset [_OffsetFactor], [_OffsetUnits]
            Blend [_SrcBlendFA] [_DstBlendFA], Zero One
            BlendOp [_BlendOpFA], [_BlendOpAlphaFA]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment POINT DIRECTIONAL SPOT POINT_COOKIE DIRECTIONAL_COOKIE
            #pragma multi_compile_vertex _ FOG_LINEAR FOG_EXP FOG_EXP2
            #pragma multi_compile_instancing
            #define LIL_PASS_FORWARDADD
            #define NN_OPAQUE_VISIBILITY_PILOT

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_forward.hlsl"

            ENDHLSL
        }

        // ForwardAdd Outline
        Pass
        {
            Name "FORWARD_ADD_OUTLINE"
            Tags {"LightMode" = "ForwardAdd"}

            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
            Cull [_OutlineCull]
            ZClip [_OutlineZClip]
            ZWrite Off
            ZTest LEqual
            ColorMask [_OutlineColorMask]
            Offset [_OutlineOffsetFactor], [_OutlineOffsetUnits]
            Blend [_OutlineSrcBlendFA] [_OutlineDstBlendFA], Zero One
            BlendOp [_OutlineBlendOpFA], [_OutlineBlendOpAlphaFA]
            AlphaToMask [_OutlineAlphaToMask]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment POINT DIRECTIONAL SPOT POINT_COOKIE DIRECTIONAL_COOKIE
            #pragma multi_compile_vertex _ FOG_LINEAR FOG_EXP FOG_EXP2
            #pragma multi_compile_instancing
            #define LIL_PASS_FORWARDADD
            #define NN_OPAQUE_VISIBILITY_PILOT

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #define LIL_OUTLINE
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_forward.hlsl"

            ENDHLSL
        }

        //
        // ForwardAdd End

        // ShadowCaster
        Pass
        {
            Name "SHADOW_CASTER"
            Tags {"LightMode" = "ShadowCaster"}

            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            Offset 1, 1
            Cull [_Cull]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #define LIL_PASS_SHADOWCASTER

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_shadowcaster.hlsl"

            ENDHLSL
        }

        // ShadowCaster Outline
        Pass
        {
            Name "SHADOW_CASTER_OUTLINE"
            Tags {"LightMode" = "ShadowCaster"}

            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            Offset 1, 1
            Cull [_Cull]

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #define LIL_PASS_SHADOWCASTER

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #define LIL_OUTLINE
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_shadowcaster.hlsl"

            ENDHLSL
        }

        // Meta
        Pass
        {
            Name "META"
            Tags {"LightMode" = "Meta"}
            Cull Off

            HLSLPROGRAM

            //----------------------------------------------------------------------------------------------------------------------
            // Build Option
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #define LIL_PASS_META

            //----------------------------------------------------------------------------------------------------------------------
            // Pass
            #include "Includes/lil_pipeline_brp.hlsl"
            #include "Includes/lil_common.hlsl"
            // Insert functions and includes that depend on Unity here

            #include "Includes/lil_pass_meta.hlsl"

            ENDHLSL
        }

    }
    Fallback "Unlit/Texture"
}

