# Texture budget / optimizer foundation (alpha.25 development)

Baseline: 0.2.0-alpha.24, Unity 2022.3.22f1 / D3D11 user smoke test. The alpha.22 log reported 65 texture parameters versus a 64 limit in the opaque provider. Alpha.23 disabled the fourth Global Mask GPU binding while retaining ShaderLab data; the reported error disappeared. This is not a universal D3D11 hardware limit and the exact alpha.24 reflected count is unmeasured.

## Inventory
See alpha24-inventory.json for source blobs and the 76 distinct texture names among 83 declarations in lil_common_input.hlsl (64 upstream/engine, 12 NN). The ordinary declaration block contains 59 names. Conditional paths, inactive features, stereo textures, package includes, and Unity's built-ins mean these numbers cannot be equated to a compiled pass's resource count. Literal reference scans cover only listed files and miss token pasting and transitive includes: no reference in that subset does not authorize removal.

The opaque provider enables 100 LIL_FEATURE_ definitions in source. Existing Multi uses 31 distinct local shader_feature declarations and lil_replace_keywords.hlsl maps keywords to LIL_FEATURE macros. Reuse that knowledge, but do not switch existing materials to Multi or assume animation and render state compatibility. Runtime branches do not remove a bound texture.

## Candidate architecture
| Group | Active separate NN bindings in current opaque pilot | Candidate packed bindings | Potential reduction |
|---|---:|---:|---:|
| Global Mask (slots 1–3) | 3 | 1 array with 4 layers | 2, restores fourth layer |
| RGBA Albedo | 4 | 1 array | 3 |
| RGBA Normal | 4 | 1 array | 3 |

These are theoretical reductions if separate bindings are fully eliminated in a compatible generated variant, not observed counts or performance results. Adding an array while retaining every original sample in the same compiled variant does not solve the budget. The existing lil macro layer has TEXTURE2D_ARRAY and LIL_SAMPLE_2D_ARRAY. Preserve original source textures and ST values, channels, color space, normal decoding, mipmaps, precision and sampler semantics. Do not resize/recompress or substitute unsupported defaults silently. Array assets consume memory; benchmark both GPU time and memory.

## Implemented preflight
NNTextureBudgetWindow.cs: read-only selected NN materials/avatar Renderer.sharedMaterials, declared ShaderLab texture property count, assigned references, distinct referenced assets, and conservative array eligibility by dimension, graphics format, mips and sampler settings. This checks data shape only, not true compiled resource count, actual copying, or animation. Unsupported groups stay unmodified. No optimizer-generated assets or shader edits yet.

## Next gates
1. Create isolated Global Mask array sampling proof with four layers, independent UV transforms, both effects and all 16 channel selectors. Compare against three-slot reference and expected fourth-slot values; measure actual compiled resource count.
2. Define variant identity and source-property retention; generated copy only. No local keyword-space changes to existing shaders. Avoid dynamic fallback to original bindings in the optimized variant.
3. Validate texture copy and default semantics; inspect animation clips/material swaps and runtime dependencies. Block unsafe static substitutions. Do not overwrite originals.
4. Test editor rendering and VRChat build/retention; compare reference images, frame GPU timing and memory. Then consider albedo/normal arrays or compile-time feature elimination.
5. Only publish an explicitly labeled Unity validation version after packaging checks; preserve alpha.24.

Status: source inventory and editor preflight committed to development branch only. No Unity compilation, reflected resource count or GPU benchmark performed for new code.
