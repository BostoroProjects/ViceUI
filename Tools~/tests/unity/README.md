# Phase 1 · isolated Unity check of the ViceUI working copy

- `Packages/com.bostoroprojects.viceui` — copy of the working copy (branch `claude/viceui-tz`, commit 80dfff7 + test fixture), embedded so Unity compiles exactly this code.
- `Input/` — JSON and atlases compiled by the new `Tools~/viceui.mjs` (Chrome 158, Linux) and Chrome matrices from `Tools~/matrix.mjs`; `Input/format1` — 0.4 JSON (format 1); `Input/future` — the same JSON marked format 99.
- `Assets/Editor/ViceUIPhase1Tests.cs` — Edit Mode and Play Mode checks; results in `Output/phase1-results.json`, matrices in `Output/*-unity-matrix.json`, frames `Output/*-unity.png`.
- Fonts and TMP Essentials are copied from `output/ViceUI/home-render-project` (Play — SIL OFL 1.1, Russo One — OFL).

Run (from the main project, through `Temp/ve_viceui_command.txt`): `run output/ViceUI/phase1-unity/project ViceUIPhase1Tests.Run`
or by hand: `Unity.exe -batchmode -projectPath <this folder> -executeMethod ViceUIPhase1Tests.Run -logFile Logs/run.log`
