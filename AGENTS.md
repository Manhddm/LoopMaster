# AGENTS.md: Instructions for AI Agents (LoopMaster)

This file is the operating manual for AI coding agents working in this Unity repository. It says **how to work**. What the game is lives in:

| Doc | Content |
|---|---|
| [`GAMEPLAY_RULES.md`](GAMEPLAY_RULES.md) | Current core gameplay rules (units, emission, traffic, completion, win/lose). Source of truth for gameplay behaviour. |
| [`.agent/skills/SKILL.md`](.agent/skills/SKILL.md) | `unity-gamecore-conventions`: architecture and code conventions of the GameCore/MXEngine stack (VContainer, VitalRouter, R3, UniTask, ScreenNavigator, uPools, Stateless). **Read before writing C#.** |

If these docs and this file disagree on *how to work*, **this file wins**. On *what the game does*, the code wins. Fix the doc in the same commit (§1).

## 0. Communication

- **Always reply to the user in Vietnamese.** Code identifiers and technical comments may be English; comments explaining complex logic are Vietnamese.
- Answers that deliver code follow the format: 📌 Mục đích · 💻 Code · ⚙️ Cách sử dụng · ⚠️ Lưu ý.
- When the user says "brainstorm", "note", or "không sửa code", **do not edit files**. Discuss or write notes only.

## Project facts

| Fact | Value |
|---|---|
| Unity version | `2022.3.62f3` (must match `ProjectSettings/ProjectVersion.txt`) |
| Render pipeline | URP · 3D |
| Input | Input System package only (`activeInputHandler: 1`) |
| Scenes (build order) | `Development/Scenes/Splash` (boot) → `LobbyScene` → `Gameplay`. Others (`Editor`, `DebugScene`, `Test`, `Content/Home/HomeScene`, `Scenes/*` prototypes) are not in the build. |
| Content loading | Addressables (`Assets/AddressableAssetsData`) |
| Key packages | VContainer, VitalRouter, R3, UniTask, LitMotion, uPools, Unity Splines, ZBase UnityScreenNavigator, Stateless, Spine, Newtonsoft.Json |
| Assemblies | Game code has **no asmdef**: everything under `Assets/LoopMaster` compiles into `Assembly-CSharp`. Do not add asmdefs (team decision). |
| Tests | Unity Test Framework 1.4.2. EditMode tests go in `Assets/LoopMaster/Tests/Editor/` (→ `Assembly-CSharp-Editor`, which already has `InternalsVisibleTo` via `Core/AssemblyInfo.cs`). |
| Editor automation | Unity MCP (`com.coplaydev.unity-mcp`) |
| Version control | Git + LFS. Base branch **`develop`**; `main` is release. Feature branches: `feature/<area>/<name>` (e.g. `feature/gameplay/booster`). |
| Enter Play Mode Options | Disabled (domain reload on) |

---

## 1. Ground rules

Unity projects break quietly: a lost GUID, a stray scene save, or a serialized value that silently reverts doesn't fail to compile.

**You MUST:**

- **Keep the docs true.** If your change makes a statement in `GAMEPLAY_RULES.md` (or another doc) false, update it **in the same commit**, and say in your report which sections you changed. Known drift to fix when touching those areas: `GAMEPLAY_RULES.md` lists Undo as unsupported (it is implemented), says receiving takes 0.5 s (code: `PuzzleSession.ReceiveDuration = 0.25f`), and links to a `Docs/` folder that does not exist.
- Read the relevant code and docs before writing. Match existing patterns.
- **Prefer the live Editor (Unity MCP) over raw files** for scenes, prefabs and assets. Hand-edit `.unity` / `.prefab` / `.asset` / `.meta` YAML only when no Editor is reachable, and say so.
- Keep every asset's **`.meta` file with it**. Move/rename in the Unity Project window, or `git mv` the `.meta` together with the file.
- Work on a branch created from an up-to-date `develop`. Never commit directly to `main` or `develop`.
- Before every commit: the project compiles, the Console shows **no new errors or warnings**, relevant tests pass, and `git status` shows only the files you meant to change (§6).
- Build new things as **prefabs**. Keep scene edits minimal and list every scene change in your report.
- State assumptions. Ask when the request is ambiguous. Label claims as *verified in code*, *verified in Editor/Play mode*, or *unverified*.

**You MUST NOT, unless the user explicitly asks for that specific action in this conversation:**

- Push, open PRs, merge, delete branches, rebase shared branches or force-push.
- Change the Unity version, or add/remove/upgrade packages (`Packages/manifest.json`, `packages-lock.json`). If a solution needs an external package, ask first and give a pure-Unity alternative.
- Change Project Settings (Player, Quality, Graphics, Input, Tags & Layers, Physics, Time, Script Execution Order, Editor settings, scripting defines).
- Hand-edit `guid`/`fileID`, delete or regenerate `.meta` files, or delete assets/scripts that something may reference.
- Rename or reorder serialized enum members, rename serialized fields without `[FormerlySerializedAs]`, or rename Addressables addresses / asset names used as keys.
- Change values in shared config assets (level data in `Assets/LoopMaster/Databases`, `Development/Levels`, settings ScriptableObjects). Propose the diff instead.
- Edit framework/third-party code: `Assets/Core`, `Assets/MXEngine`, `Assets/Plugins`, `Assets/ThirdParties`, `Assets/Spine`, `Assets/graphy`, `Assets/UP-*`, `Assets/Packages`.
- Save a scene with incidental changes. Disable, skip or weaken a test, `ValidateInvariants` check or `OnValidate` to make something pass.
- Touch `.gitattributes`, `.gitignore`, LFS tracking. Commit `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Build*/`, `*.csproj`, `*.sln`.
- Make, sign or upload builds.

Read-only actions are always fine: `git status/diff/log/show`, reading files, Editor inspection through MCP.

## 2. Machine setup

1. Install Unity **2022.3.62f3**. Opening with another version upgrades the project: don't.
2. Git LFS: `git lfs install && git lfs pull`.
3. **UnityYAMLMerge driver (required).** `.gitattributes` routes scenes/prefabs/assets to `merge=unityyamlmerge`. Without the driver, git silently falls back to a text merge that can corrupt scenes. Configure once per clone:
   ```bash
   git config merge.unityyamlmerge.name "Unity SmartMerge"
   git config merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p %O %B %A %A"
   git config merge.unityyamlmerge.recursive binary
   git config --get merge.unityyamlmerge.driver   # verify
   ```
   If the check prints nothing, warn the user before any merge involving `.unity`/`.prefab`/`.asset`.
4. Editor settings (verified): Visible Meta Files, Force Text serialization. Report if changed; don't change.

## 3. The Editor connection

You usually cannot click the Editor yourself. If Unity MCP doesn't respond, ask the user to open the project and connect it, wait for confirmation, then retry. Don't fall back to YAML edits for scene/prefab work without asking. Batch-mode tests can't run while the project is open in an Editor: use the Test Runner window or MCP instead.

## 4. Project conventions

### Architecture (current decisions)

- **Actors own their state.** `Box`, `Cube`, `Slice` are MonoBehaviours and hold their own runtime state (there are no separate `*Runtime` classes for them; that layer was removed on purpose).
- **Coordination lives in plain C#.** `PuzzleSession` (and the systems being extracted from it) coordinates actors, traffic and rules. It must not own lifecycle (pause/loading): that is the FSM's job (`Development/Scripts/Game/GameFMS`). It only reports the outcome (win/lose).
- **Geometry is pure.** `PathRuntime` (`Core/Actor/Path`) is spline math only and must not reference `Development` types.
- `Assets/LoopMaster/Core` must not `using LoopMaster.Development.*`. Gameplay code that touches MonoBehaviours belongs in `Development/Scripts/Game`.
- DI via VContainer (`Assets/LoopMaster/DI`: `LifetimeScope` + `ModuleInstaller`). Messaging via VitalRouter commands/routes. Reactive state via **R3** (`ReactiveProperty`, prefer it over C# events for observable state).
- Pooling via uPools (`BaseGameObjectPool`, `IReturnable`). Anything spawned repeatedly (slices, cubes, effects) must be pooled.

### C# rules

- `[SerializeField] private` instead of public fields; group with `[Header]`.
- Never `GetComponent`/`Find*` in `Update`/`Tick`; cache in `Awake`/`Start`. No allocations in per-frame paths (`PuzzleSession.Tick`, `BoardController.Tick`, `Slice.UpdatePose`).
- `Awake` = own references, `Start` = depends on others, `OnEnable/OnDisable` = subscribe/unsubscribe.
- **Async: UniTask only.** Never `IEnumerator`/`StartCoroutine`. `async UniTaskVoid` for fire-and-forget, `async UniTask` when awaited, always pass a `CancellationToken` (`this.GetCancellationTokenOnDestroy()` on MonoBehaviours).
- Tweens: LitMotion. Don't add DOTween usage in gameplay code.
- **Fail-Fast (Tuyệt đối không giấu bug bằng null-check):** Không bọc các UI event binding / subscriber bắt buộc trong `if (btn != null) ...` để nuốt lỗi cấu hình Inspector. Hãy để ném `NullReferenceException` hoặc `Debug.Assert` ngay khi thiếu reference để phát hiện bug sớm. Chỉ dùng `if (x != null)` cho các thành phần thực sự **Optional** (kèm comment giải thích lý do).
- Null-check critical runtime references; `Debug.LogWarning` for unusual cases, `Debug.LogError` for real errors; remove stray `Debug.Log` before committing.
- Use `!= null` on Unity objects, never `?.` / `??` (fake null).

### Unity pitfalls (always true)

| Topic | Rule |
|---|---|
| GUIDs and `.meta` | Assets are referenced by GUID. Move/rename in the Editor; never edit/regenerate `.meta`. |
| Serialized data wins | C# initialisers are defaults for *new* instances only. Change the prefab/scene/asset to change a live value. |
| Field renames | `[FormerlySerializedAs("oldName")]`. |
| Enums | Serialized as ints: append only. |
| Inactive objects | Don't run `Awake`/`OnEnable` until activated. |
| ScriptableObjects | Changes in Play mode persist. Never mutate shared SO assets at runtime. |
| Main thread | No Unity API calls off the main thread. |
| Time | Choose scaled vs unscaled time on purpose (undo animations use `UpdateIgnoreTimeScale`). |
| Editor code | `UnityEditor` APIs only in `Editor/` folders or `#if UNITY_EDITOR`. |
| Addressables | Keys are strings: treat them as API. |

## 5. Repository map

```
Assets/
  LoopMaster/
    Core/                 pure data and geometry (BoxData, CubeData, GamePath, PathRuntime, JSON settings)
    Development/
      Scripts/Game/       gameplay: actors (Boxs/, Cubes/, Slice), Map/ (BoardController, MapBuilder),
                          GameFMS/ (state machine), Factory/, Pool/, Command/
      Scripts/Input|Level|Lobby|MapMaker|Pool|Util/
      Prefabs/ Scenes/ Levels/ Content/ Art/
    Databases/            level databases (owned data)
    DI/                   VContainer scopes and module installers
    Tests/Editor/         EditMode tests
  Core/ MXEngine/         shared framework (GameCore/WEngine): don't edit
  Plugins/ ThirdParties/ Spine/ graphy/ UP-*/ Packages/   third-party: don't edit
  AddressableAssetsData/  Addressables config
Packages/manifest.json    packages (don't change unasked)
ProjectSettings/          settings (don't change unasked)
GAMEPLAY_RULES.md         gameplay rules reference
.agent/skills/            agent skills (stack conventions)
.agent/reports/           task reports and evidence
```

## 6. Recipes

### Change gameplay code
```bash
git switch develop && git pull
git switch -c feature/gameplay/<short-description>
```
Let the Editor recompile, read the Console, run EditMode tests, do a Play-mode check (§7). Commit with doc updates. Push/PR only when asked.

### Run tests
- EditMode tests for logic (`PuzzleSession` and extracted systems). Tests that need `Box`/`Slice`/`Cube` create GameObjects in `SetUp` and `DestroyImmediate` them in `TearDown`. Use fakes for `ICubeFactory`, `ISliceFactory`, `ICommandPublisher`.
- Call `PuzzleSession.ValidateInvariants()` after each simulated step in tests.
- With the Editor open: Test Runner window or MCP. Editor closed:
  ```bash
  "<Unity 2022.3.62f3>/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults ./test-results.xml -logFile -
  ```

### Add a component / prefab / ScriptableObject
- One class per file, file name = class name. `[RequireComponent]` for hard dependencies.
- Add components to **prefabs**, not straight into scenes. Prefer prefab variants over copies.
- ScriptableObjects: data only, `[CreateAssetMenu(menuName = "LoopMaster/<Category>/<Name>")]`, created in the Editor, never by writing YAML.

### Rename or move a script or asset
In the Unity Project window (keeps GUIDs), or `git mv` file **and** `.meta`. Then search for string references: Addressables keys, `nameof`, UnityEvent method names in scenes/prefabs.

### Investigate performance
Profile first (Profiler, on device for mobile). Report numbers before and after.

## 7. Verifying your work

Not done until:

1. Compiles; Console shows **no new errors or warnings** after recompile and after a Play-mode run.
2. EditMode tests pass; `ValidateInvariants` never throws during play (it runs every tick in Editor/Development builds).
3. **Play-mode check** from `Splash`, including retry/next level (state must not leak: no orphan slices/cubes after `Clear()`).
4. Gameplay changes: run the manual checklist: send → emit → travel/wrap → receive; multiple boxes on one path (emission order, gate); box completion and color unlock; jam → undo rescue → continue; swap booster freezes slices; extra slot; chuỗi cùng màu boost 1.5x dồn hàng (chuỗi 3 slice cùng màu cách xa nhau; chuỗi bị ngắt bởi slice khác màu; chuỗi gồm slice đang giữ ở miệng khay IsHeldOnPath / ReleaseWait > 0; một slice giữa chuỗi rẽ vào khay giữa lúc đang đuổi; ray vòng wrap không đuổi vô tận); win → `WonState`, lose → `LostState`.
5. `git status` / `git diff --stat` show only intended files; every new asset has its `.meta`.
6. Docs updated (§1).

If you couldn't run a check (no Editor connected), say which and why. A static read is not "tested".

## 8. Workflow and reports

- One branch per feature from `develop`; small focused commits; message says what and why. Describe scene/prefab changes in words.
- Don't fix unrelated bugs inside a feature change: note them for the user.
- **Report** at the end of a task (in Vietnamese): done · files changed (code / prefab / scene / asset) · tests and results · deviations · problems found but not fixed · assumptions · docs updated. Put evidence (screenshots, test output) in `.agent/reports/<task>-<date>/` when useful.

## 9. Troubleshooting

| Symptom | Cause / fix |
|---|---|
| `NullReferenceException` on another object's reference at startup | Read in `Awake` before the other initialised, or the object is inactive. Read in `Start`. |
| `MissingReferenceException` | Destroyed object still referenced (event, `?.` hid fake null). Unsubscribe in `OnDisable`, use `!= null`. |
| "The referenced script (Unknown) is missing" | Script moved without `.meta`, class ≠ file name, or compile error. |
| Value "won't change" in play | Edited the C# default; serialized value wins. |
| `InvalidOperationException` from `ValidateInvariants` | A counter (`Occupied`/`Reserved`/slots) was changed without its pair. Find the state transition that skipped one side. |
| Slices keep moving after win/lose or during swap | `PuzzleSession.Tick` called outside `GameState.Started`, or swap freeze flag not set. |
| Async/tween keeps running after object is gone | Missing `CancellationToken`, or motion not cancelled on return to pool. |
| Scene/prefab merge conflict full of `fileID` noise | UnityYAMLMerge not configured (§2.3). Don't hand-merge: stop and ask. |
| Textures/audio are tiny text files | LFS not pulled. |
| Batch-mode tests fail immediately | Project open in another Editor, or wrong Unity version. |
