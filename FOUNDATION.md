# NN - Toon Shader v0.2 foundation (draft)

The v0.1.x production listing is intentionally unchanged. This branch replaces the Poiyomi-first package with a candidate based on the complete lilToon 2.4.1 package, pinned to commit e698a2f791bd28dd1aabf227c74f14bedeca3587.

Design constraints: preserve upstream rendering and all material properties; use the original inspector, preset assets, texture baker and shader setting system. Isolate identifiers, GUIDs, asset paths, shader names and property drawers from stock lilToon. Keep NN version notices. Preserve all upstream license notices.

This is NOT a publishable release. No Poiyomi-specific rendering code has been integrated in the new foundation. Before VCC publication: verify all editor scripts and shader variants compile in Unity 2022.3.22f1 with original lilToon and Poiyomi installed; verify all stock feature behavior, serialization, presets, texture baker, build callbacks, settings isolation and material migration. The candidate has separate shader GUIDs; previous NN materials must not be silently reassigned. Next, port Poiyomi-only functions one by one into the original lilToon rendering and inspector extension hooks with default-off behavior and visual parity tests.

The generated foundation-report.json describes static checks only, not runtime compatibility.
