# NN - Toon Shader parallel development roadmap

Status at alpha.42 (implementation; Unity validation pending unless stated).

| Workstream | Current evidence | Next steps |
|---|---|---|
| Shader feature comparison | Existing conversion schema, partial upstream comparisons | Version-specific full lilToon/Poiyomi inventory, compare overlapping equations, add missing features and regression cases |
| lilToon converter | alpha.40 user log: 9 generated, 0 held, 4 already NN; six registered preview variants | alpha.41 user reported no visible VRChat breakage after 9 materials / 33 slots; alpha.42 enables 11 registered preview variants; restore and remaining variant tests |
| Poiyomi converter | 63 conditional/review rules; diagnostics for nondefault unclassified properties | alpha.42 opt-in base color/texture/cutoff comparison samples only; no automatic apply; establish activation and full mappings; locked materials remain unsupported |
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
