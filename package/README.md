NN - Toon Shader v0.1.2 Alpha / lilToon Inspector port

Install: copy Assets into Unity project and overwrite v0.1.1. Existing NN/Toon Shader materials are retained. No Poiyomi/lilToon package needed for this build.

UI: directly ports lilToon 2.4.1's Foldout, GUIStyle initialization, box textures, texture-single-line methods and main localized labels. Adapted to NN's Poi-based material property schema. Uses lilToon's Advanced/Preset/Shader Settings toolbar. Additional Poi parameters remain accessible through per-feature Advanced settings or search. The original full lilToonInspector cannot be used unmodified with different property names and rendering state. Copy/paste/reset menus, appearance presets, per-property custom drawers, full translation and complete condition dependencies are not ported yet. Shader source and optimization behavior unchanged from v0.1.0. This is not a completed hybrid or a production build. Unity compile/render/VRChat not tested here.

License: lilToon by lilxyzw (MIT), Poiyomi (MIT); see existing LICENSES folder.

0.1.2: nested foldout arrows and labels use bounded rectangles; outer headers no longer expand left. Shader and property schema unchanged. Unity visual validation pending.


0.1.3-alpha.1: VPM package paths, editor assembly, metadata and generated asset output path.
