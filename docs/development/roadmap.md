# NN - Toon Shader parallel development roadmap

Status at alpha.41 (implementation; Unity validation pending unless stated).

| Workstream | Current evidence | Next steps |
|---|---|---|
| Shader feature comparison | Existing conversion schema, partial upstream comparisons | Version-specific full lilToon/Poiyomi inventory, compare overlapping equations, add missing features and regression cases |
| lilToon converter | alpha.40 user log: 9 generated, 0 held, 4 already NN; six registered preview variants | alpha.41 explicit apply/restore and animation guards; visual parity, all variants and migration tests |
| Poiyomi converter | 63 conditional/review rules; diagnostics for nondefault unclassified properties | Establish activation and mapping semantics, build version-specific preview converter; locked materials remain unsupported |
| Animation | Same-name property checks and conservative material-swap hold | Duplicate/rewrite supported clips/controllers/references, including descriptor layers and build-generated data; preserve originals |
| Optimizer | alpha.38 user reported successful applied avatar upload; alpha.41 late read-only audit | Establish isolated build stage and safe opt-in replacement, restore/regression, variant expansion |
| UI | lilToon-derived inspector and separate preview/optimizer tools | Consolidate navigation and improve controls, localization, layout |
| Compatibility | alpha.36 preservation guard; partial animation checks | MA, VRCFury, Avatar Optimizer and VRChat build order verification |
| Performance | No measured GPU savings or complete visual parity | Matched render tests, GPU timings, texture memory, shader resource counts |
| Distribution | VCC and verified ZIP workflow | Unity compilation and VRChat regression, release notes, stable release |

Do not treat a typed copy or successful upload as proof of visual equivalence.
No automatic build mutation until isolated execution and animation safety are validated.
Do not drop a workstream from each release report simply because it has no change.
