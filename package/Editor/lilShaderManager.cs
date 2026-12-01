#if UNITY_EDITOR
using UnityEngine;

namespace NNToon
{
    public class lilShaderManager
    {
        public static Shader lts         = Shader.Find("NN/NNToon Shader");
        public static Shader ltsc        = Shader.Find("Hidden/NNToonCutout");
        public static Shader ltst        = Shader.Find("Hidden/NNToonTransparent");
        public static Shader ltsot       = Shader.Find("Hidden/NNToonOnePassTransparent");
        public static Shader ltstt       = Shader.Find("Hidden/NNToonTwoPassTransparent");

        public static Shader ltso        = Shader.Find("Hidden/NNToonOutline");
        public static Shader ltsco       = Shader.Find("Hidden/NNToonCutoutOutline");
        public static Shader ltsto       = Shader.Find("Hidden/NNToonTransparentOutline");
        public static Shader ltsoto      = Shader.Find("Hidden/NNToonOnePassTransparentOutline");
        public static Shader ltstto      = Shader.Find("Hidden/NNToonTwoPassTransparentOutline");

        public static Shader ltsoo       = Shader.Find("NN/[Optional] NNToonOutlineOnly");
        public static Shader ltscoo      = Shader.Find("NN/[Optional] NNToonOutlineOnlyCutout");
        public static Shader ltstoo      = Shader.Find("NN/[Optional] NNToonOutlineOnlyTransparent");

        public static Shader ltstess     = Shader.Find("Hidden/NNToonTessellation");
        public static Shader ltstessc    = Shader.Find("Hidden/NNToonTessellationCutout");
        public static Shader ltstesst    = Shader.Find("Hidden/NNToonTessellationTransparent");
        public static Shader ltstessot   = Shader.Find("Hidden/NNToonTessellationOnePassTransparent");
        public static Shader ltstesstt   = Shader.Find("Hidden/NNToonTessellationTwoPassTransparent");

        public static Shader ltstesso    = Shader.Find("Hidden/NNToonTessellationOutline");
        public static Shader ltstessco   = Shader.Find("Hidden/NNToonTessellationCutoutOutline");
        public static Shader ltstessto   = Shader.Find("Hidden/NNToonTessellationTransparentOutline");
        public static Shader ltstessoto  = Shader.Find("Hidden/NNToonTessellationOnePassTransparentOutline");
        public static Shader ltstesstto  = Shader.Find("Hidden/NNToonTessellationTwoPassTransparentOutline");

        public static Shader ltsl        = Shader.Find("Hidden/NNToonLite");
        public static Shader ltslc       = Shader.Find("Hidden/NNToonLiteCutout");
        public static Shader ltslt       = Shader.Find("Hidden/NNToonLiteTransparent");
        public static Shader ltslot      = Shader.Find("Hidden/NNToonLiteOnePassTransparent");
        public static Shader ltsltt      = Shader.Find("Hidden/NNToonLiteTwoPassTransparent");

        public static Shader ltslo       = Shader.Find("Hidden/NNToonLiteOutline");
        public static Shader ltslco      = Shader.Find("Hidden/NNToonLiteCutoutOutline");
        public static Shader ltslto      = Shader.Find("Hidden/NNToonLiteTransparentOutline");
        public static Shader ltsloto     = Shader.Find("Hidden/NNToonLiteOnePassTransparentOutline");
        public static Shader ltsltto     = Shader.Find("Hidden/NNToonLiteTwoPassTransparentOutline");

        public static Shader ltsref      = Shader.Find("Hidden/NNToonRefraction");
        public static Shader ltsrefb     = Shader.Find("Hidden/NNToonRefractionBlur");
        public static Shader ltsfur      = Shader.Find("Hidden/NNToonFur");
        public static Shader ltsfurc     = Shader.Find("Hidden/NNToonFurCutout");
        public static Shader ltsfurtwo   = Shader.Find("Hidden/NNToonFurTwoPass");
        public static Shader ltsfuro     = Shader.Find("NN/[Optional] NNToonFurOnlyTransparent");
        public static Shader ltsfuroc    = Shader.Find("NN/[Optional] NNToonFurOnlyCutout");
        public static Shader ltsfurotwo  = Shader.Find("NN/[Optional] NNToonFurOnlyTwoPass");

        public static Shader ltsgem      = Shader.Find("Hidden/NNToonGem");

        public static Shader ltsfs       = Shader.Find("NN/[Optional] NNToonFakeShadow");

        public static Shader ltsover     = Shader.Find("NN/[Optional] NNToonOverlay");
        public static Shader ltsoover    = Shader.Find("NN/[Optional] NNToonOverlayOnePass");
        public static Shader ltslover    = Shader.Find("NN/[Optional] NNToonLiteOverlay");
        public static Shader ltsloover   = Shader.Find("NN/[Optional] NNToonLiteOverlayOnePass");

        public static Shader ltsbaker    = Shader.Find("Hidden/NNToon_ltsother_baker");
        public static Shader ltspo       = Shader.Find("Hidden/NNToon_ltspass_opaque");
        public static Shader ltspc       = Shader.Find("Hidden/NNToon_ltspass_cutout");
        public static Shader ltspt       = Shader.Find("Hidden/NNToon_ltspass_transparent");
        public static Shader ltsptesso   = Shader.Find("Hidden/NNToon_ltspass_tess_opaque");
        public static Shader ltsptessc   = Shader.Find("Hidden/NNToon_ltspass_tess_cutout");
        public static Shader ltsptesst   = Shader.Find("Hidden/NNToon_ltspass_tess_transparent");

        public static Shader ltsm        = Shader.Find("NN/NNToonMulti");
        public static Shader ltsmo       = Shader.Find("Hidden/NNToonMultiOutline");
        public static Shader ltsmref     = Shader.Find("Hidden/NNToonMultiRefraction");
        public static Shader ltsmfur     = Shader.Find("Hidden/NNToonMultiFur");
        public static Shader ltsmgem     = Shader.Find("Hidden/NNToonMultiGem");
        public static Shader mtoon       = Shader.Find("VRM/MToon");

        public static void InitializeShaders()
        {
            lts         = Shader.Find("NN/NNToon Shader");
            ltsc        = Shader.Find("Hidden/NNToonCutout");
            ltst        = Shader.Find("Hidden/NNToonTransparent");
            ltsot       = Shader.Find("Hidden/NNToonOnePassTransparent");
            ltstt       = Shader.Find("Hidden/NNToonTwoPassTransparent");

            ltso        = Shader.Find("Hidden/NNToonOutline");
            ltsco       = Shader.Find("Hidden/NNToonCutoutOutline");
            ltsto       = Shader.Find("Hidden/NNToonTransparentOutline");
            ltsoto      = Shader.Find("Hidden/NNToonOnePassTransparentOutline");
            ltstto      = Shader.Find("Hidden/NNToonTwoPassTransparentOutline");

            ltsoo       = Shader.Find("NN/[Optional] NNToonOutlineOnly");
            ltscoo      = Shader.Find("NN/[Optional] NNToonOutlineOnlyCutout");
            ltstoo      = Shader.Find("NN/[Optional] NNToonOutlineOnlyTransparent");

            ltstess     = Shader.Find("Hidden/NNToonTessellation");
            ltstessc    = Shader.Find("Hidden/NNToonTessellationCutout");
            ltstesst    = Shader.Find("Hidden/NNToonTessellationTransparent");
            ltstessot   = Shader.Find("Hidden/NNToonTessellationOnePassTransparent");
            ltstesstt   = Shader.Find("Hidden/NNToonTessellationTwoPassTransparent");

            ltstesso    = Shader.Find("Hidden/NNToonTessellationOutline");
            ltstessco   = Shader.Find("Hidden/NNToonTessellationCutoutOutline");
            ltstessto   = Shader.Find("Hidden/NNToonTessellationTransparentOutline");
            ltstessoto  = Shader.Find("Hidden/NNToonTessellationOnePassTransparentOutline");
            ltstesstto  = Shader.Find("Hidden/NNToonTessellationTwoPassTransparentOutline");

            ltsl        = Shader.Find("Hidden/NNToonLite");
            ltslc       = Shader.Find("Hidden/NNToonLiteCutout");
            ltslt       = Shader.Find("Hidden/NNToonLiteTransparent");
            ltslot      = Shader.Find("Hidden/NNToonLiteOnePassTransparent");
            ltsltt      = Shader.Find("Hidden/NNToonLiteTwoPassTransparent");

            ltslo       = Shader.Find("Hidden/NNToonLiteOutline");
            ltslco      = Shader.Find("Hidden/NNToonLiteCutoutOutline");
            ltslto      = Shader.Find("Hidden/NNToonLiteTransparentOutline");
            ltsloto     = Shader.Find("Hidden/NNToonLiteOnePassTransparentOutline");
            ltsltto     = Shader.Find("Hidden/NNToonLiteTwoPassTransparentOutline");

            ltsref      = Shader.Find("Hidden/NNToonRefraction");
            ltsrefb     = Shader.Find("Hidden/NNToonRefractionBlur");
            ltsfur      = Shader.Find("Hidden/NNToonFur");
            ltsfurc     = Shader.Find("Hidden/NNToonFurCutout");
            ltsfurtwo   = Shader.Find("Hidden/NNToonFurTwoPass");
            ltsfuro     = Shader.Find("NN/[Optional] NNToonFurOnlyTransparent");
            ltsfuroc    = Shader.Find("NN/[Optional] NNToonFurOnlyCutout");
            ltsfurotwo  = Shader.Find("NN/[Optional] NNToonFurOnlyTwoPass");

            ltsgem      = Shader.Find("Hidden/NNToonGem");

            ltsfs       = Shader.Find("NN/[Optional] NNToonFakeShadow");

            ltsover     = Shader.Find("NN/[Optional] NNToonOverlay");
            ltsoover    = Shader.Find("NN/[Optional] NNToonOverlayOnePass");
            ltslover    = Shader.Find("NN/[Optional] NNToonLiteOverlay");
            ltsloover   = Shader.Find("NN/[Optional] NNToonLiteOverlayOnePass");

            ltsbaker    = Shader.Find("Hidden/NNToon_ltsother_baker");
            ltspo       = Shader.Find("Hidden/NNToon_ltspass_opaque");
            ltspc       = Shader.Find("Hidden/NNToon_ltspass_cutout");
            ltspt       = Shader.Find("Hidden/NNToon_ltspass_transparent");
            ltsptesso   = Shader.Find("Hidden/NNToon_ltspass_tess_opaque");
            ltsptessc   = Shader.Find("Hidden/NNToon_ltspass_tess_cutout");
            ltsptesst   = Shader.Find("Hidden/NNToon_ltspass_tess_transparent");

            ltsm        = Shader.Find("NN/NNToonMulti");
            ltsmo       = Shader.Find("Hidden/NNToonMultiOutline");
            ltsmref     = Shader.Find("Hidden/NNToonMultiRefraction");
            ltsmfur     = Shader.Find("Hidden/NNToonMultiFur");
            ltsmgem     = Shader.Find("Hidden/NNToonMultiGem");

            mtoon       = Shader.Find("VRM/MToon");
        }
    }
}
#endif