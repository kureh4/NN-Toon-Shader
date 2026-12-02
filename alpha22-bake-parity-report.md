# Alpha.22 bake parity work in progress

Base: alpha.21 (14f87f4). This branch is a source-only candidate, not a VCC release.

## Implemented
- Correct G/B/A source texture in Baker packing mode.
- Enable RGBA layer textures in Meta.
- Add Lite Meta color and shared mask emission; add RGBA emission to normal Meta.
- Freeze NN hue rotation in non-animated passes at configured phase.

## Static checks
- packing: PASS
- metaTexture: PASS
- staticHue: PASS
- metaEmission: PASS
- metaInputs: PASS
- liteMaskShared: PASS

## Pending
- Baker main color/texture parity, including copying source properties from Editor, reset/double-application protection, UV transforms and animation exclusions.
- Verify Meta/Gem/Multi/Lite variants compile, and compare render outputs in Unity 2022.3.22f1. Verify no change with all NN options disabled.
- Test four independent textures and channels for packing (including grayscale mode).
- Test alpha/blend/color-space and static hue handling, and verify all GUIDs preserved.
- No Unity or VRChat execution, GPU measurements or VCC release performed.

## Static color baker follow-up
- Opt-in Baker color extension: OKLab chroma, static hue, RGBA tint and independent layer textures. Legacy callers default off.
- Separate experimental editor tool creates a new floating-point texture asset and new material; resets baked NN options only on the copy. Source material/avatar not modified.
- Restricted to normal opaque shader, Linear color space, neutral native color settings, no UV/hue animation, and no concurrent listed incompatible effects. UV 0–1 snapshot; sampling and tiling parity unverified.
- Existing Inspector bake commands are not integrated. Unity compile/render test, animation/material conversion, and VCC release remain pending.

Static checks (source patterns, not runtime tests):
- optInOff: PASS
- bakerOptIn: PASS
- bakerChannels: PASS
- copyReset: PASS
- assetPaths: PASS
- guardAnimation: PASS
- metaGuid: PASS

## Inspector integration and shared layer sampling
- Existing optimization area now exposes the non-destructive NN bake window. Legacy color bake buttons 0–3 remain present, but are disabled when any selected material has active NN color extensions, to avoid silent loss. Other legacy conversion/optimization commands are not yet audited.
- Shared RGBA layer texture sampling macro used by Forward/Meta and opt-in Baker; preserves original calculation.
- Experimental support extended to standard Cutout in addition to opaque. AudioLink and active unsupported features remain excluded; transparent, Lite, outline and special shaders pending.
- Added Unity menu NN焼き込み簡易検証 with five runtime checks (identity, R tint, texture multiplication, legacy opt-out, independent packing sources). This code is not executed in the current environment.

Static pattern checks:
- sharedMacro: PASS
- forward4: PASS
- baker4: PASS
- oldControls: PASS
- guard: PASS
- cutout: PASS
- copyOnly: PASS
- selfTestCases: PASS
