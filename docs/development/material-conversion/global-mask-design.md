# NN Global Mask — compatibility-first design

Status: design only; no GPU feature has been enabled. Source comparison: Poiyomi Toon v10.0.31, ordinary shader, blob 3f8144204f1620d75d8f913858f318d43b1cae86.

## Contract
- Four RGBA texture slots, channel selector 0=off, 1..16=1R..4A. Preserve Poiyomi selector meaning. Blend IDs: 0 replace, 1 subtract, 2 multiply, 3 divide, 4 min, 5 max, 6 average, 7 add; equations, divide-by-zero and clamp stages require source parity review before certification.
- Existing lilToon masks and _NNPoiRGBAMask remain valid and keep their identities. Global Mask is an optional shared source, not a destructive replacement. Off returns the original local mask unchanged.
- Proposed new names: _NNGlobalMaskEnabled, _NNGlobalMask0..3 (texture plus ST), _NNGlobalMask0..3UV, _NNGlobalMask0..3Pan, and per-feature _NNGlobalMask<Feature>Channel / Blend. Do not ship properties until consumers and conversion rules are implemented.
- Initial scope: standard forward color, normal, PBR and emission consumers, using only verified UV and sampler semantics. Extend Meta/Baker and special passes with explicit tests.
- Existing NN RGBA paths repeat sampling at color, normal, PBR and emission stages. Share one sample per fragment only when texture, UV (including parallax), sampler, derivatives/LOD, and pass match. Current PBR uses a passed sampler; do not assume equivalence to sampler_MainTex. Preserve raw/saturated channel behavior at each consumer.
- Cache only demanded slots. Static specialization must retain animation-driven selectors and activation; no global texture read when disabled. Four shared samples are a design target for four active slots with non-split sampling, not measured performance.
- Poiyomi has split channel sampling, multiple UV spaces, vertex color modifiers, backface, mirror, camera and distance modifiers. All active unsupported modifiers or uncertain activation block automatic conversion; retain originals. Do not reduce split sampling to one sample unless UV and sampler equivalence is proven.
- Stable properties and enum IDs, no existing shader/GUID deletion, no hidden runtime dependencies.

## Source-to-target mapping candidates (not executable)
- _GlobalMaskTexturesEnable -> _NNGlobalMaskEnabled.
- _GlobalMaskTexture0..3 -> _NNGlobalMask0..3 (copy texture and ST).
- _GlobalMaskTexture0..3UV / Pan -> corresponding proposed UV / Pan (only supported modes).
- _MainHueGlobalMask and _MainHueGlobalMaskBlendType -> feature selector / blend for hue; analogous pairs for saturation, brightness, gamma, alpha and other consumers only when their operation stages match.
- Split tiling/panning and all modifier families must be preserved through future compatibility modes or conversion blocked. Default values are not evidence of inactivity; inspect effective settings and animation bindings.

## Acceptance tests
- Disabled identity; all 16 selectors; all 8 blend modes including zero divisor; per-slot ST/pan; UV parity; texture dimensions; missing/mismatched target; active unsupported modifiers; animated selectors; no duplicate sampling for identical sampling keys; no unnecessary reads when off; forward/additional/Meta/Baker/variant parity; GPU timing on same avatar and settings.
- Use versioned preflight rule schema for every supported consumer. Verify Unity 2022.3.22f1 compilation and VRChat builds before release. No performance or rendering certification yet.

## Pilot implementation on alpha.22 development branch
- Standard opaque pass and outline shader's body: four static UV0 textures, ST, 16 selector IDs and eight blend IDs, two consumers (OKLab chroma and hue effect strength). Off maintains the former pipeline. Outline stroke is not affected. Meta code path uses the same main color pipeline, but actual UV/pass parity has not been tested. Uses sampler_MainTex; panning, alternate UV, split channels and modifier families are not implemented.
- Pilot blends the resulting NN color effect, not a certified reproduction of Poiyomi mask evaluation. Six conversion candidates added as review-only, automatic conversion remains blocked. Static Baker blocks active Global Mask. Other legacy conversion paths need audit.
- Same demanded slot sampled once per color-pipeline invocation. This is source-level structure, not a GPU benchmark or sharing across all features/passes.
- Static checks: allProperties=PASS, defaultOff=PASS, oneSamplePerSlot=PASS, selectorGuard=PASS, disabledGuard=PASS, preserveOldPipeline=PASS, guiGuard=PASS, bakerGuard=PASS, rulesReviewOnly=PASS
- Unity compile/render, special variants, compatibility and GPU tests remain pending. No VCC publication.

## Alpha.23 texture-budget hotfix
User Unity 2022.3.22f1 log reports opaque provider 65 texture parameters / 64 supported on D3D11, followed by incompatible keyword space. Remove the fourth Global Mask GPU binding and sample, retain all ShaderLab properties and IDs. 13–16 temporarily fall back to no masking; Inspector exposes 1–12 and warns about saved slot 4 values. Remove signed integer division. Unity retest required; actual reflected texture count and keyword error resolution not yet proven. Full four-slot support needs a budget-aware design (e.g. array packing with explicit compatibility checks). C# transient errors were followed by a successful build in the supplied log.
