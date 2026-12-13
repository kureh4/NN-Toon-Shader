# Unreleased depth rim texture-budget candidate

Status: not for VCC installation, no Unity compile or render results. Main remains alpha.95 recovery. User confirmed the avatar is visible again on alpha.95.

The alpha.93/94 depth rim introduced a camera-depth texture reference in the baseline opaque forward pass. The reported log shows 65 texture parameters versus a limit of 64; alpha.95 compiles out the effect. A runtime material toggle cannot eliminate a statically referenced resource.

Candidate: restrict compilation to the existing packed Global Mask + RGBA albedo array + stripped RGBA normal profile. Native, ordinary array, normal-only and unused-profile paths must remain identical to recovery for depth-rim sampling. Do not change source material values, names, GUIDs, package versions or VCC entries. Do not automatically convert or apply materials. This branch intentionally has no publication workflow and retains disabled recovery UI; a later isolated test harness can exercise temporary candidate materials.

Theoretical resource accounting: native 3 Global Mask resources -> one array, plus one Flipbook resource and one camera depth resource; additional savings may come from RGBA albedo array and excluded RGBA normal textures. Exact compiled bindings are not established by counting source declarations.

Release gates in a disposable Unity 2022.3.22f1 DX11 project: check actual compiled resource counts for forward directional, lightmap, shadow, fog, instancing and supported stereo variants; ensure no texture budget or incompatible keyword-space diagnostics; verify recovery baseline unchanged with rim off, independent depth rim reference on, source material state and renderer references unchanged, no avatar disappearance, and safe fallback without depth. Confirm real avatar in a duplicate project, not the user's working project. Keep VR/mirror exclusions and explicitly label GPU timing and VR certification pending. Stop on first shader compilation error. Do not ship until these gates have evidence.
