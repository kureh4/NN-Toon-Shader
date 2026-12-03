# NN - Toon Shader parallel development roadmap

Status at alpha.52 (implementation; Unity validation pending unless stated).

| Workstream | Current evidence | Next steps |
|---|---|---|
| Shader feature comparison | Existing conversion schema, partial upstream comparisons | Version-specific full lilToon/Poiyomi inventory, compare overlapping equations, add missing features and regression cases |
| lilToon converter | alpha.40 user log: 9 generated, 0 held, 4 already NN; six registered preview variants | alpha.41 user reported no visible VRChat breakage after 9 materials / 33 slots; alpha.42 enables 11 registered preview variants; restore and remaining variant tests |
| Poiyomi converter | 63 conditional/review rules; diagnostics for nondefault unclassified properties | alpha.42 opt-in base color/texture/cutoff comparison samples only; no automatic apply; establish activation and full mappings; locked materials remain unsupported |
| Cross-shader conversion | alpha.43 independent six-route opaque basic-value comparison and Poiyomi test fixture; no auto-apply | alpha.43 six base routes user-verified; alpha.44 explicit state/normal data mappings; validate and extend semantic mapping, render modes, loss reports, guarded apply/restore |
| Animation | Same-name property checks, conservative material-swap hold, alpha.42 independent clip previews | Duplicate/rewrite supported clips/controllers/references, including descriptor layers and build-generated data; preserve originals |
| Optimizer | alpha.38 user reported successful applied avatar upload; alpha.42 late read-only audit with copy readback and hold reasons | Establish isolated build stage and safe opt-in replacement, restore/regression, variant expansion |
| UI | lilToon-derived inspector and separate preview/optimizer tools | Consolidate navigation and improve controls, localization, layout |
| Compatibility | alpha.36 preservation guard; partial animation checks | MA, VRCFury, Avatar Optimizer and VRChat build order verification |
| Performance | No measured GPU savings or complete visual parity | Matched render tests, GPU timings, texture memory, shader resource counts |
| Distribution | VCC and verified ZIP workflow | Unity compilation and VRChat regression, release notes, stable release |

Do not treat a typed copy or successful upload as proof of visual equivalence.
No automatic build mutation until isolated execution and animation safety are validated.
Do not drop a workstream from each release report simply because it has no change.

## Alpha.42 inventory baseline
Existing Poiyomi 10.0.31 inventory only, not current upstream or semantic equivalence. Groups overlap. 3522 remaining property entries; 1907 distinct properties in inventoried groups.

| Group | Property IDs |
|---|---:|
| GlobalMask | 448 |
| Theme | 126 |
| Decal | 359 |
| MatCap | 280 |
| Flipbook | 118 |
| Pathing | 9 |
| ClearCoat | 40 |
| Detail | 52 |
| AudioLink | 239 |
| Dissolve | 135 |
| Lighting | 74 |
| Emission | 289 |
| RGBA | 51 |

Next: verify each group against NN shader equations and active feature conditions before implementation.

## Unclosed alpha.42 verification (separate from alpha.43)

- [ ] Unity compilation and UI for alpha.42 changes
- [ ] Lite, Fur, Gem, Multi, Refraction material conversion
- [x] Existing Poiyomi-to-NN partial preview: user log confirmed 63 declaration rules, 0 blocked, 4588 unclassified, 1 partial copy; no full conversion or visual proof
- [ ] Independent material-swap clip preview and key verification
- [ ] Restore previously converted 33 renderer slots; original assets retained
- [ ] VRChat build audit with exact hold reasons, preview copy checks and isolated build-stage evidence

## Alpha.43 independent pilot

- Six routes between lilToon, unlocked Poiyomi and NN: ordinary Opaque base color, main texture and UV ST only. No semantic or render parity claim. No preset editing, automatic application or animation changes.
- Poiyomi fixture uses a newly created default Opaque material with a synthetic checker texture and distinctive values. It is not an avatar and does not certify complex Poiyomi features.
- All six self-test routes require the actual shaders installed in Unity. Missing shaders or unexpected preset state are held, not passed.
- [x] Unity self-tests and fixture generation: user log PASS 6 / HOLD 0, fixture generated
- [x] Fixture used to close alpha.42 partial preview test (not full Poiyomi conversion)
- [ ] Extend common semantic mapping in both directions; preserve original material and classify unsupported features

Full Poiyomi conversion, full bidirectional conversion, automatic optimizer, and shader feature integration are still unfinished. Do not merge verification statuses across versions.

## Alpha.44 independent pilot (Unity test pending)

- Ordinary Opaque only. 15 explicitly registered render-state values plus render queue, primary normal texture/ST/strength. Range, enum and typed readback checks. No claims of identical effective passes or keyword state.
- Normal enable value copied only between lilToon and NN. Poiyomi-related activation remains HOLD; no assumption that a texture implies effective activation. Negative strength rejected when destination range disallows it.
- Existing NN converter unchanged. Full conversion, automatic application, shader integration, optimizer and earlier unresolved validations remain open.
- [x] Six-route expanded data tests and negative case: user report 6/6, negative strength rejected; normal switch data 2 PASS / 4 HOLD
- [ ] Effective normal activation and render comparisons

## Alpha.45 (pending Unity validation)

- Cross converter copies primary emission and MatCap color/texture/ST; lilToon-family switch/blend values only. Poiyomi strength/UV/masks/blend semantics and keywords remain HOLD.
- Exact audited Poiyomi 10.0.31 shader blob 3f8144204f1620d75d8f913858f318d43b1cae86: unlocked applyMainNormal samples the primary bump map directly; no primary enable property. Candidate mapping restricted to version label, UV0, zero pan, stochastic off, explicitly imported normal texture; source lilToon switch must be enabled for conversion to Poi. Version label is not cryptographic source verification. Normal decoding and rendered equivalence still pending.
- Poiyomi emission uses independent strength, mask, theme, base color mixing. NN lil_common_frag.hlsl uses alpha-scaled blend and separate blend mode. Do not treat strength as blend. Poi MatCap intensity multiplies RGB, whereas NN uses blend times alpha and mask; do not treat intensity as blend. Only data copies certified by readback.
- Comparison prefab: two spheres with original/partial material, created in temporary preview scene; no automatic avatar replacement or image-difference measurement.
- [x] Expanded six-route data self-test: user report 6/6, normal activation 2 PASS / 4 HOLD, emission/MatCap data 6/6
- [ ] Comparison prefab and imported-normal activation candidates
- [ ] Feature equations and actual rendering comparison, full semantic conversion

Earlier open items remain separate. No automatic build optimizer implementation or shader feature integration in this release.

## Alpha.46 (pending Unity validation)

- Dedicated imported NormalMap PNG fixture, six pairs of persistent materials, enabled additive emission samples (Poi strength 2.5, lil blend 0.65). Counts distinguish candidates from data copies. No avatar mutation.
- Audited additive term: Poi RGB * map RGB * color alpha * map alpha * strength (nonnegative), NN mode 1 additive lerp equals RGB * map RGB * alpha * blend when additional effects disabled. Poi strength >1 encoded into HDR RGB; reverse uses blend as strength. Restricted condition and source keyword checks; actual lighting stage, texture sampling, precision and output remain unverified. General emission conversion still open.
- MatCap: Poi samples color then scales RGB by intensity and combines independent replace/add/multiply/mixed/screen/unlit-add factors; NN computes a different view UV and a single blend mode with alpha/mask. No safe general conversion yet, do not map intensity to blend.
- Shadow: typed three-layer color/texture/ST/border/blur data only, gate on audited Poi multilayer mode 1; do not alter target lighting preset. Lighting cap enable, minimum and grayscale formulas remain review; no lighting conversion claim.
- [x] Dedicated fixture test: user log 6/6 data routes, 4/4 imported-normal candidates, 4/4 additive-emission candidates; shadow Poi default mode held
- [ ] Render comparison
- [ ] MatCap and lighting semantic mappings and broader conversion

Earlier alpha.41/42 restoration, special variants, clip tests and automatic optimizer remain open. No new shader feature integration or optimizer mutation in alpha.46.

## Alpha.47 (Unity validation pending)

- Built-in pipeline automatic capture of the latest semantic fixture (6 material pairs, two light directions, source repeat control). 256px LDR readback, central disk mean/RMS/max channel error, changed pixels, foreground and pink heuristic; three-panel PNG and text report. This is a diagnostic, not HDR/VRChat parity or performance measurement.
- Poiyomi multilayer source fixture sets mode 1 and its exact local keyword on a transient material, tests only Poi -> lil/NN data. No automatic target preset conversion or shadow equation certification.
- MatCap single operator weights (replace/add/screen/multiply) candidate, only one supported operator; destination activation remains unchanged. Poiyomi operates on baseColor before lighting, NN uses fd.col and distinct view UV/masks; no equivalence certification. Multi-op and special settings remain open.
- Optimizer: selected saved material eligibility and isolated transient optimized copy render probe, no avatar/build replacement; existing build audit untouched. Actual GPU timing and safe build mutation pending.
- [x] alpha.47 user log: 12/12 captures; uploaded PNGs confirm white saturation for lil/NN and near cyan for Poi. All parity conclusions invalid; capture pipeline requires correction.
- [x] Multilayer source data 2/2 user-verified
- [ ] MatCap candidate fixture verification
- [ ] Optimizer comparison, existing restore/clip/variant/build checks

No new shader feature port or automatic optimizer mutation in this release; all earlier workstreams remain open.

## Alpha.48 (Unity validation pending)

- Retire alpha.47 LDR/Blit comparisons as evidence of parity. Reopened uploaded PNGs: central disk averages lil/NN 255,255,255 and Poi 0.35,255,255, identical across both lighting directions. Exact cause not established.
- Explicit isolated preview scene Camera.scene, Camera.Render into ARGBFloat, RGBAFloat readback without PreviewRenderUtility or Graphics.Blit. Editor-only known-value shader .125/.375/2 verifies readback and repeat; Standard material light response verifies light changes. Fail closed before conversion measurements if controls fail.
- Base, imported normal, additive emission, multilayer shadow separately, six routes each. Source light-response diagnostic, nonfinite/flat/pinned channels/black/pink/foreground/repeat checks. Float EXR source and target, tone-mapped PNG and metrics. No automatic parity certification.
- Reverse multilayer target preset only in transient shadow probe, not general converter. Optimizer render probe uses same calibrated HDR capture. No automatic build replacement or shader feature port in this release.
- [x] User alpha.48 control exact, Standard light response .11179; 24 captures, only 1 usable (NN -> Poi shadow mean .02012); 23 held; lilToon cyan, other flat renders
- [ ] Revalidate shader compilation and feature response
- [ ] Prior outstanding optimizer, restore, variant, clip, MatCap and full feature integration checks

## Alpha.49 (Unity validation pending)

- Unity 2022.2 asynchronous shader compilation documentation identifies solid cyan dummy shader during compilation. Alpha.48 exact cyan is consistent with this, not definitive causal proof. Disable ShaderUtil.allowAsyncCompilation around Camera.Render and restore in finally; reject cyan in comparison. Optimizer capture inherits the same guard.
- Dedicated same-shader ON/OFF diagnosis on transient lit baseline: normal, additive emission, shadow/preset; log pass names, keywords, switches and image differences. Poi shadow test uses multilayer vs flat preset, not a boolean toggle. Raw EXR and tone mapped PNG. No shader asset changes.
- Preserve _UseShadow and _ShadowStrength between lil and NN; retain cross-family semantic holds.
- [x] User alpha.49: 9/9 toggle responses, cyan=0; HDR controls exact; 24/24 captures, 4 usable (shadow lil/NN bidirectional exact, lil/NN -> Poi mean .02012). Flat tests held. Sync correction effective; definitive root-cause instrumentation not performed.
- [ ] Prior optimizer, restore, special variants, animation and feature integration remain open

## Alpha.50 (Unity validation pending)

- Baseline shadow enabled for normal/emission/MatCap probes, transient reverse multilayer test preset retained. Audited Poiyomi mode 1 and matching local keyword -> lil/NN _UseShadow=1 candidate; no general lighting equivalence claim.
- Explicit expected-flat Base only can be measured if both captures flat and valid, cyan/pink/nonfinite/repeat/visibility guards retained. Lit comparisons still require nonflat. Optimizer probe still conservative, logs validity.
- 30 cross-route comparisons: Base, Normal, Emission, Shadow, MatCap. Signed per-pixel ON minus OFF feature contribution difference removes baseline color offset for Normal, Emission, MatCap; independent nonzero response check. Not full parity. MatCap activation on target only in diagnostic, single operator candidate; UV/mask/lighting differences remain.
- Copy lil-family min/max/monochrome/unlit data. Cross-family min/max values diagnostic only; Poi cap enable, luminance and light equations differ. No arbitrary numerical compensation.
- [x] User alpha.50: 30/30 usable captures, 18/18 signed feature deltas. Lil/NN all 10 full-image tests zero to reported precision; Poi-related full mean Base .02021, Normal .01849, Emission/Shadow .02012, MatCap .03532. Feature delta Normal .00499, Emission .00000, MatCap .01654. Reverse shadow activation candidate verified in fixture; MatCap destination activation diagnostic only.
- [ ] Optimizer render comparison, restore, five variants, animation, shader feature integration and automatic build optimization remain open

## Alpha.51 (Unity validation pending)

- Native first-emission HDR RGB gain 0..20, default 1, guarded opaque BRP forward path, including three optimized opaque profiles. No additional texture samples; no second emission/Meta/other variant claim. UI placed in existing NN extension foldout area. Cross-shader preview explicitly holds source gain !=1 until mapping verified. No change to existing HDR RGB folding for Poi conversion.
- Add EmissionHDR strength 2.5 case to six routes (36 comparisons); preserve alpha. Mask/channel mapping and second emission remain open; no arbitrary brightness correction.
- Transient native gain vs RGB-folded reference, then two optimizer profiles with gain readback, animation eligibility and calibrated render comparison. No GPU timing, build mutation or automatic application.
- Lighting/normal/MatCap remaining cross-family differences recorded, not corrected by a single scene's fitted coefficient. No full semantic equivalence claim.
- [x] User alpha.51: 36/36 usable, HDR signed deltas 6/6 zero; native gain 2.5 reference and NoRGBANormal/UnusedProfile captures zero to reported precision. No GPU timing.
- [ ] Mask/multiple emission, MatCap projection, full shadow and lighting mapping, other variants, restore, clips, UI and automatic optimization

## Alpha.52 (Unity validation pending)

- Independent second emission gain 0..20 default 1, same guarded opaque BRP paths and optimized profile declarations as first. Both sliders exposed. Native test now first 2.5, second 3 vs RGB-folded reference and both optimizer profiles.
- Native first gain mapping: NN to lil folds RGB for restricted additive, NN to Poi combines gain and blend in strength, Poi to NN uses native gain with blend. Unsupported non-neutral source gain holds. Second additive layer mapping uses audited Poi layer 1 / lil second names, white-mask restricted cross-family subset; actual draw semantics require verification. First and second lil-family mask/ST data copied in supported cases; no claim of arbitrary masked cross-family conversion. No third/fourth layer, advanced modifiers or animation conversion.
- Six dual-emission route tests with independent signed feature deltas; existing 36-case suite retained. No automatic application or GPU timing.
- Lighting, normal and MatCap error corrections and automated build mutation remain open. No new claim of coverage beyond this subset.
- [ ] Unity compile, dual native and optimizer reference tests, six dual-emission routes
