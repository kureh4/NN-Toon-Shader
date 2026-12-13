# Alpha.92 validation consolidation

- 23 standalone validation/fixture buttons plus selected optimizer comparison replaced by three validation actions: latest, regression, selected optimizer image comparison. Converter and comparison prefab creation remain.
- Latest runs uniform and spatial backlight fixtures. Regression runs the 22 retained fixtures in order (semantic fixture before HDR/toggle diagnostics). Cancel is checked between fixtures. A combined report includes each original report; explicit gates and diagnostics are separately labelled. This is not full shader equivalence or GPU timing.
- Four-emission and four-emission-plus-Pathing fixtures now share one implementation with Pathing explicitly disabled/enabled; retain 8+8 composition cases and original thresholds.
- Retire old standalone Poiyomi sample generator (alpha.42-era manual probe); SemanticFixture still generates source and partial comparison materials and normal fixture assets. No existing generated assets deleted.
- No runtime shader, production material conversion, optimizer or texture asset builder changes. Unity compile and integration tests remain pending until user runs the new buttons.
