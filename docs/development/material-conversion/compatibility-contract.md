# NN shader integration and conversion compatibility contract

Status: design requirements, not a completed runtime converter. Applies to new integrations and changes to existing NN features.

## Goals
Preserve material appearance and effective settings when migrating lilToon, Poiyomi (including version-specific variants), and older NN materials. Avoid missing-property errors, invalid keywords, silent data loss and needless GPU overhead.

## Required per-feature contract
- Record upstream version, source feature activation, source properties, types, defaults, units, enum semantics, textures/ST/UV/masks, animation bindings, dependencies, render passes and target properties.
- Define direct, one-to-many, many-to-one and computed mappings with explicit preconditions. Compare equations, not names alone. Preserve effective defaults explicitly.
- Classify as exact candidate, conditional, approximate (explicit opt-in only), unsupported, or inactive. Unknown active state is not inactive.
- Where a feature cannot map faithfully, extend the NN feature with an opt-in compatibility mode if justified. Keep original NN property IDs and enum values stable. Do not remove existing shaders or GUIDs.
- Keep source aliases and migration metadata in Editor-side rules where possible; add runtime properties/branches only for genuinely required rendering or animation semantics.

## Transactional conversion
1. Snapshot source shader identity/version, effective typed values, textures and ST, render queue/state, overrides, keywords, material references, and discoverable animation bindings. Preserve original assets.
2. Preflight every rule: validate source/target shader existence, property existence (HasProperty), actual Shader property type, range/enum, dependencies, animation paths, and supported pass. Do not invoke getters/setters before type checks.
3. Generate a conversion plan with per-feature status and reasons; no arbitrary same-name copying across shader families. Rebuild target keywords and validate pass/render state rather than copying source keywords blindly.
4. If any active/unknown feature is unsupported, block automatic replacement; keep the original material. Optional lossy conversion requires explicit informed opt-in and a report. Locked Poiyomi requires reliable recoverable original metadata or block.
5. Create a new material and duplicate/rewrite only supported animation assets and material references. Preserve original avatar and material; if any application fails, roll back generated changes. Never delete originals.
6. Compare property readback and reference/render results. Clearly distinguish static checks, Unity compilation, runtime visual tests and measured GPU results.

## Integration acceptance
Each newly integrated feature requires a versioned mapping entry, positive and negative preflight tests (missing source/target, wrong type, unsupported variants, unknown enum, conflicting dependencies), default-off regression, animated property tests, and visual parity cases before declaring migration support. Preserve animated features during optimization; do not remove them based solely on current material values. Benchmark equivalent settings separately.

## Current status
Existing JSON tables are candidates, not proof of rendering parity or completed implementation. No automatic conversion is currently certified. Full variant coverage, actual conversion engine, Unity tests and VCC release remain pending.
