# Alpha.95 recovery hotfix

User Editor log reports `Hidden/NNToon_ltspass_opaque` using 65 texture parameters where 64 are supported, in the vicinity of FORWARD / DIRECTIONAL compilation. It also reports repeated SceneView LocalKeyword.cpp:564 mismatches. The captured suite summaries are alpha.93, not alpha.94; exact onset and causal relation between the two errors are not proven.

Suspend all depth-rim sampling at compile time; saved shader properties, shader names, GUIDs and normal rim remain. Disable cross-converter batch and optimizer render validation UI and replace latest action with read-only material/renderer audit. No asset edits or preview render in recovery audit. The depth-rim implementation is retained behind a disabled compile guard for future budget-safe redesign.

Package validation is not Unity compilation. Visual recovery and absence of 65/64 and keyword-space errors require confirmation in Unity. Avoid running other rendering diagnostics in the affected project until confirmed.
