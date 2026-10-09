using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.DI;
using LoopMaster.Scripts.Input;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Splines;
using UnityEngine.SceneManagement;
using VContainer;
using VitalRouter;
using Debug = UnityEngine.Debug;

namespace LoopMaster.Development.Tests
{
    /// <summary>Runs production actors in Unity; separate fixtures and real-scene/input checks are reported.</summary>
    [InitializeOnLoad]
    public static class CoreGameplayValidation
    {
        private const string PendingKey = "LoopMaster.CoreGameplayValidation.Pending";
        private const string ReportPath = "Tests/GameplayCore/UnityCoreGameplayValidation.json";
        private static bool _running;
        private static double _deadline;
        private static Report _report;
        private static double _nextRequestCheck;
        private static bool _previousRunInBackground;
        private static string _lastClick;
        private static readonly MethodInfo InputUpdate = typeof(InputSystem).GetMethod("Update",
            BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null);
        private static readonly object[] DynamicUpdate = { InputUpdateType.Dynamic };

        [Serializable]
        private sealed class Report
        {
            public bool success;
            public int assertions, catalogLevels, secretLevels, colorLockLevels, framesAdvanced, actualInputTransfers;
            public int unityErrors;
            public string firstUnityError = "";
            public int circulationSlices;
            public long circulationAllocatedBytes;
            public long productionTransferAllocatedBytes;
            public int productionTransferTicks;
            public double circulationMillisecondsPerTick;
            public string error = "", completedUtc = "";
        }

        static CoreGameplayValidation()
        {
            EditorApplication.update += WatchRunRequest;
            if (SessionState.GetBool(PendingKey, false))
            {
                _deadline = EditorApplication.timeSinceStartup + 120;
                EditorApplication.update += StartWhenReady;
            }
        }

        private static void WatchRunRequest()
        {
            if (SessionState.GetBool(PendingKey, false)) EditorApplication.QueuePlayerLoopUpdate();
            if (_running || EditorApplication.timeSinceStartup < _nextRequestCheck) return;
            _nextRequestCheck = EditorApplication.timeSinceStartup + .5;
            const string request = "Tools/GameplayImplementation/run-validation.request";
            if (!File.Exists(request) || EditorApplication.isCompiling) return;
            File.Delete(request);
            Run();
        }

        [MenuItem("Tools/LoopMaster/Validate Core Gameplay (Play Mode)")]
        public static void Run()
        {
            if (_running) return;
            SessionState.SetBool(PendingKey, true);
            _deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update -= StartWhenReady;
            EditorApplication.update += StartWhenReady;
            if (!EditorApplication.isPlaying)
            {
                const string scenePath = "Assets/LoopMaster/Development/Scenes/Gameplay.unity";
                if (SceneManager.GetActiveScene().path != scenePath)
                {
                    // Keep any unsaved scene loaded. Validation changes only runtime objects.
                    var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                }
                EditorApplication.EnterPlaymode();
            }
        }

        private static void StartWhenReady()
        {
            if (_running) return;
            if (EditorApplication.timeSinceStartup > _deadline)
            {
                EditorApplication.update -= StartWhenReady;
                Finish(new TimeoutException("Gameplay scene did not become ready."));
                return;
            }
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            var scope = UnityEngine.Object.FindObjectOfType<GameLifeTimeScope>();
            if (scope == null || scope.Container == null) return;
            var flow = scope.Container.Resolve<GameStateController>();
            if (!flow.IsBusy && flow.Context.LastLoadError != null)
            { EditorApplication.update -= StartWhenReady; Finish(flow.Context.LastLoadError); return; }
            if (flow.IsBusy || flow.State == GameState.Ended) return;
            _running = true;
            EditorApplication.update -= StartWhenReady;
            RunAllAsync(scope, flow).Forget(Finish);
        }

        private static async UniTask RunAllAsync(GameLifeTimeScope scope, GameStateController flow)
        {
            _report = new Report();
            Application.logMessageReceived += OnUnityLog;
            _previousRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            ValidateActors();
            await ValidateSceneAsync(scope, flow);
            Finish(null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            _report.assertions++;
        }

        private static BoxData Data(params int[] colors)
        {
            var data = new BoxData { Cubes = new List<CubeData>() };
            foreach (int color in colors) data.Cubes.Add(new CubeData { Type = color });
            return data;
        }

        private static void ValidateActors()
        {
            var secret = Data(1, 2); secret.Cubes[0].IsSecret = 1;
            using (var f = new Fixture(100, secret, Data(2)))
            {
                Check(f.Boxes[0].Cubes[0].IsSecret.Value, "Buried secret must remain hidden.");
                Check(!f.Session.HasUnsupportedRules, "Secret must not disable loss detection.");
                Check(f.Session.TrySend(0) == MoveResult.Accepted, "Exposed color can be sent.");
                Check(f.Session.TrySend(0) == MoveResult.Blocked && f.Path.Reserved == 10, "Repeated tap must not reserve twice.");
                f.Until(() => f.Boxes[0].PendingEmission == 0);
                Check(!f.Boxes[0].TopCube.IsSecret.Value, "Removing the top cube must reveal its successor.");
                f.Session.ValidateInvariants();
            }
            using (var f = new Fixture(5, Data(1)))
            {
                Check(f.Session.TrySend(0) == MoveResult.PathFull, "An oversized batch must be rejected atomically.");
                Check(f.Path.Reserved == 0 && f.Boxes[0].StoredSlices == 10, "Rejected move must leave ownership unchanged.");
            }
            using (var f = new Fixture(100, Data(2, 1, 1, 1), Data(1, 1, 1)))
            {
                Check(f.Session.TrySend(0) == MoveResult.Accepted && f.Path.Reserved == 10, "Partial send reserves receiver capacity only.");
                f.Until(() => f.Session.CompletedBoxes == 1);
                Check(f.Session.CompletedUnits == 40 && f.Boxes[0].StoredSlices == 30, "Partial fill must conserve the unsent group.");
            }
            using (var f = new Fixture(100, Data(1), Data(2), Data()))
            {
                f.Session.TrySend(0); f.Session.TrySend(1); f.Session.Tick(.025f);
                Check(f.Path.EmittingBox == f.Boxes[0], "Emission gate must follow command order.");
                int pending = f.Boxes[0].PendingEmission, reserved = f.Path.Reserved;
                f.Session.IsPaused = true; f.Session.Tick(3f);
                Check(f.Boxes[0].PendingEmission == pending && f.Path.Reserved == reserved, "Pause must freeze pending transfers.");
                Check(f.Session.TrySend(2) == MoveResult.NotPlaying, "Pause must reject commands.");
                f.Session.IsPaused = false;
                f.Until(() => f.Boxes[2].ReservedSlices > 0);
                int reservedColor = f.Boxes[2].ReservedColor;
                Check((reservedColor == 1 || reservedColor == 2) &&
                    !f.Boxes[2].CanReceiveColor(reservedColor == 1 ? 2 : 1), "First arrival reservation owns an empty box's color.");
                f.Session.Tick(.5f); f.CheckSpacing();
            }
            var a = Data(3, 1); a.Cubes[0].IsSecret = 1;
            using (var f = new Fixture(20, a, Data(3, 2)))
            {
                int outcomes = 0; f.Session.StateChanged += state => { if (state == PuzzleState.Failed) outcomes++; };
                f.Session.TrySend(0); f.Session.TrySend(1);
                f.Until(() => f.Session.State == PuzzleState.Failed);
                Check(f.Path.Reserved == 0 && f.Path.Occupied == 20, "Loss requires a settled full path with no drain.");
                f.Session.Tick(10); Check(outcomes == 1, "Loss must be emitted once.");
            }
            var lockedB = Data(2, 2, 2, 2); lockedB.LockColor = 1;
            var lockedC = Data(3, 3, 3, 3); lockedC.LockColor = 2;
            using (var f = new Fixture(100, Data(1, 1, 1, 1), lockedB, lockedC))
            {
                Check(f.Session.State == PuzzleState.Won && f.Session.CompletedBoxes == 3 && f.Session.CompletedUnits == 120,
                    "A completion must unlock and complete the entire color chain without a board/effect handler.");
                Check(f.Cubes.Returned == 12, "Completed cubes must return exactly once.");
                f.Session.Clear(); int returned = f.Cubes.Returned + f.Slices.Returned;
                f.Session.Clear(); Check(returned == f.Cubes.Returned + f.Slices.Returned, "Double clear must not double-return actors.");
            }
            using (var f = new Fixture(60, Data(1, 2, 3), Data(3, 1, 2), Data(2, 3, 1), Data()))
            {
                var random = new System.Random(731);
                for (int i = 0; i < 800 && f.Session.State == PuzzleState.Playing; i++)
                {
                    f.Session.TrySend(random.Next(f.Boxes.Length));
                    f.Session.Tick(.016f + (float)random.NextDouble() * .07f);
                    f.Session.ValidateInvariants(); f.CheckSpacing();
                }
                Check(true, "Random traffic conserves ownership and spacing.");
            }
            using (var f = new Fixture(200, Data(3, 1, 1, 1), Data(3, 2, 2, 2)))
            {
                f.Session.TrySend(0); f.Session.TrySend(1);
                f.Until(() => f.Path.Reserved == 0);
                _report.circulationSlices = f.Path.Occupied;
                for (int i = 0; i < 32; i++) f.Session.Tick(.016f);
                var timer = Stopwatch.StartNew();
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 240; i++) f.Session.Tick(.016f);
                _report.circulationAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - before;
                timer.Stop(); _report.circulationMillisecondsPerTick = timer.Elapsed.TotalMilliseconds / 240;
                Check(_report.circulationSlices == 60, "Profiling must run with active traffic.");
                Check(_report.circulationAllocatedBytes == 0, "Warmed circulation must allocate zero managed bytes.");
            }
        }

        private static async UniTask ValidateSceneAsync(GameLifeTimeScope scope, GameStateController flow)
        {
            var resolver = scope.Container;
            var board = resolver.Resolve<BoardController>();
            var map = resolver.Resolve<MapBuilder>();
            var input = resolver.Resolve<InputController>();
            var camera = resolver.Resolve<Camera>();
            int frame = Time.frameCount;
            await UniTask.NextFrame(); await UniTask.NextFrame();
            _report.framesAdvanced = Time.frameCount - frame;
            Check(_report.framesAdvanced >= 2, "Unity PlayerLoop must advance during validation.");
            var firstLoad = flow.LoadLevelAsync(1);
            Check(!await flow.LoadLevelAsync(2), "Concurrent load must be rejected.");
            Check(await firstLoad && flow.State == GameState.Started, "Addressables load must reach Started.");
            Check(await flow.PauseAsync() && !input.IsActive && board.Session.IsPaused, "FSM pause must gate input and simulation.");
            Check(!await flow.PauseAsync(), "Repeated pause must not re-enter state.");
            Check(await flow.ResumeAsync() && input.IsActive && !board.Session.IsPaused, "Resume must restore input.");

            for (int level = 1; level <= 50; level++)
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/LoopMaster/Development/Levels/level_{level}.json");
                var data = LevelGameData.Parse(asset.text);
                bool secret = false, colorLock = false;
                foreach (var box in data.Boxes)
                {
                    colorLock |= box.LockColor != 0;
                    foreach (var cube in box.Cubes) secret |= cube.IsSecret != 0;
                }
                Check(await flow.LoadMapAsync(data, level), $"Catalog level {level} must bind.");
                Check(!board.Session.HasUnsupportedRules, $"Catalog level {level} must support outcome detection.");
                board.Session.ValidateInvariants();
                Check(map.Paths.Count == data.Paths.Count && board.Session.Boxes.Length == data.Boxes.Count,
                    $"Catalog level {level} topology must match its data.");
                _report.catalogLevels++;
                if (secret) _report.secretLevels++;
                if (colorLock) _report.colorLockLevels++;
            }

            var touchData = LevelGameData.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/LoopMaster/Development/Levels/level_21.json").text);
            Check(touchData.Boxes.Count >= 4, "Representative geometry needs four ports.");
            touchData.Boxes.RemoveRange(4, touchData.Boxes.Count - 4);
            foreach (var box in touchData.Boxes) { box.Cubes.Clear(); box.LockColor = 0; box.BoxType = BoxType.Normal; }
            touchData.Boxes[0].Cubes.Add(new CubeData { Type = 3, IsSecret = 1 });
            touchData.Boxes[0].Cubes.Add(new CubeData { Type = 1 });
            for (int i = 0; i < 3; i++) touchData.Boxes[1].Cubes.Add(new CubeData { Type = 1 });
            for (int i = 0; i < 4; i++) touchData.Boxes[2].Cubes.Add(new CubeData { Type = 3 });
            touchData.Boxes[2].LockColor = 1;
            for (int i = 0; i < 3; i++) touchData.Boxes[3].Cubes.Add(new CubeData { Type = 3 });
            Check(await flow.LoadMapAsync(touchData), "Input fixture must build using real prefabs and pools.");
            Physics.SyncTransforms();
            var source = map.Boxes[0];
            var collider = source.TopCube.GetComponentInChildren<Collider>();
            Check(collider != null, "Production cube must expose a collider.");
            Vector2 point = camera.WorldToScreenPoint(collider.bounds.center);
            var previousMouse = Mouse.current;
            var mouse = InputSystem.AddDevice<Mouse>();
            var ui = CreateUIBlocker();
            try
            {
                Canvas.ForceUpdateCanvases();
                Click(mouse, point, input);
                Check(_lastClick.Contains("ui=True"), "UI blocker must actually be hit by GraphicRaycaster.");
                Check(source.PendingEmission == 0, "GraphicRaycaster UI must block the input chain.");
                ui.SetActive(false);
                await UniTask.NextFrame();
                Click(mouse, point, input);
                if (source.PendingEmission != 10)
                {
                    var settings = resolver.Resolve<LoopMaster.Development.Scripts.Input.GameplayInputSettings>();
                    string hitInfo = "";
                    foreach (var hit in Physics.RaycastAll(camera.ScreenPointToRay(point), settings.RaycastDistance,
                        settings.LayerMask, QueryTriggerInteraction.Ignore))
                    {
                        var hitCube = hit.collider.GetComponentInParent<Cube>();
                        hitInfo += $" {hit.collider.name}:cube={(hitCube != null ? hitCube.Type : 0)}";
                    }
                    throw new InvalidOperationException("Real input did not start source transfer: " + _lastClick +
                        $"; mask={settings.LayerMask}; point={point}; source={source.Id}; hits={hitInfo}");
                }
                Check(true, "Mouse InputSystem -> InputController -> raycast starts a real transfer.");
                _report.actualInputTransfers++;
                await flow.PauseAsync(); int pending = source.PendingEmission;
                await UniTask.NextFrame(); await UniTask.NextFrame();
                Check(source.PendingEmission == pending, "Paused live frames must not consume emission.");
                await flow.ResumeAsync();
                await WaitForTransfersAsync(board.Session);
                Check(board.Session.CompletedBoxes == 2 && source.Count == 1 && !source.TopCube.IsSecret.Value &&
                    map.Boxes[2].IsCompleted && !map.Boxes[2].IsLocked,
                    "Real transfer must reveal a secret and unlock/complete a color-locked box.");
                Check(source.TopCube.Material == resolver.Resolve<LoopMaster.Development.Scripts.Util.GameAssetConfig>()
                    .GetMaterialEntry(3).Material, "Revealed cube must use its actual color material.");
                Physics.SyncTransforms();
                point = camera.WorldToScreenPoint(source.TopCube.GetComponentInChildren<Collider>().bounds.center);
                Click(mouse, point, input);
                Check(source.PendingEmission == 10, "Revealed cube must be selectable through the real input chain.");
                _report.actualInputTransfers++;
                await WaitForTransfersAsync(board.Session);
                flow.Tick();
                Check(flow.State == GameState.Won && board.Session.CompletedUnits == 120,
                    "Two real clicks must finish the representative secret/color-lock puzzle.");
                board.Session.ValidateInvariants();
            }
            finally
            {
                UnityEngine.Object.Destroy(ui);
                InputSystem.RemoveDevice(mouse);
                if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            }

            var profileData = LevelGameData.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/LoopMaster/Development/Levels/level_1.json").text);
            foreach (var box in profileData.Boxes) { box.Cubes.Clear(); box.LockColor = 0; }
            profileData.Boxes[0].Cubes.Add(new CubeData { Type = 1 });
            profileData.Boxes[1].Cubes.Add(new CubeData { Type = 1 });
            Check(await flow.LoadMapAsync(profileData), "Production transfer profile must load.");
            Check(board.TrySend(0) == MoveResult.Accepted, "Production transfer profile must start.");
            _report.productionTransferAllocatedBytes = ProfileProductionTransfer(board.Session, map);
            Check(!HasTransfers(board.Session) && _report.productionTransferTicks > 0,
                "Production pool/actor profile must include emission, circulation and receiving.");
            Check(_report.productionTransferAllocatedBytes == 0, "Warmed production transfers and actor poses must allocate zero managed bytes.");
            Check(await flow.RetryAsync() && flow.State == GameState.Started && board.Session.Paths[0].Reserved == 0,
                "Retry must reset FSM, actor leases and path counters.");
            var solved = LevelGameData.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/LoopMaster/Development/Levels/level_1.json").text);
            foreach (var box in solved.Boxes) { box.Cubes.Clear(); box.LockColor = 0; }
            for (int i = 0; i < 4; i++) solved.Boxes[0].Cubes.Add(new CubeData { Type = 1 });
            int outcomes = 0; Action<PuzzleState> observer = _ => outcomes++;
            flow.OutcomeReached += observer;
            Check(await flow.LoadMapAsync(solved), "Already solved fixture must load.");
            flow.Tick(); flow.Tick();
            Check(flow.State == GameState.Won && outcomes == 1 && !input.IsActive, "Initial completion must reach Won exactly once.");
            flow.OutcomeReached -= observer;
            Check(await flow.NextAsync() && flow.Context.CurrentLevel.Value == 2, "Next must load the next catalog level.");
            Check(!await flow.LoadLevelAsync(51) && flow.State == GameState.Ended && board.Session.State == PuzzleState.Empty &&
                flow.Context.LastLoadError != null, "Out-of-range load must fail cleanly and expose an error.");
            using (var cancellation = new CancellationTokenSource())
            {
                var load = flow.LoadLevelAsync(1, cancellation.Token); cancellation.Cancel();
                Check(!await load && flow.State == GameState.Ended && !input.IsActive, "Canceled load must not bind a stale map.");
            }
            var exitingLoad = flow.LoadLevelAsync(1);
            await flow.ExitAsync();
            Check(!await exitingLoad && flow.State == GameState.Ended && board.Session.State == PuzzleState.Empty,
                "Exit must cancel a pending load and clear the session.");
            Check(await flow.LoadMapAsync(solved, 50), "Last-level fixture must load."); flow.Tick();
            Check(!await flow.NextAsync(), "Next must stop at the final catalog level.");
            var disposedLoad = flow.LoadLevelAsync(1);
            flow.Dispose(); flow.Dispose();
            Check(!await disposedLoad && board.Session.State == PuzzleState.Empty, "Disposal during load must cancel and remain idempotent.");
        }

        private static GameObject CreateUIBlocker()
        {
            var root = new GameObject("GameplayValidationUI", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.GetComponent<Canvas>().sortingOrder = short.MaxValue;
            var image = new GameObject("Blocker", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = image.GetComponent<RectTransform>(); rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.GetComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, .1f);
            return root;
        }

        private static bool HasTransfers(PuzzleSession session)
        {
            foreach (var box in session.Boxes) if (box.IsEmitting || box.ReservedSlices > 0) return true;
            foreach (var path in session.Paths) if (path.Occupied > 0 || path.Reserved > 0) return true;
            return false;
        }

        private static long ProfileProductionTransfer(PuzzleSession session, MapBuilder map)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 4000 && HasTransfers(session); i++)
            {
                session.Tick(.016f);
                foreach (var slice in session.Slices) slice.UpdatePose(map);
                _report.productionTransferTicks++;
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        private static async UniTask WaitForTransfersAsync(PuzzleSession session)
        {
            float deadline = Time.realtimeSinceStartup + 45f;
            while (HasTransfers(session) && Time.realtimeSinceStartup < deadline) await UniTask.NextFrame();
            Check(!HasTransfers(session), "Real PlayerLoop must settle the transfer within 45 seconds.");
        }

        private static void Click(Mouse mouse, Vector2 position, InputController input)
        {
            _ = mouse.leftButton.wasPressedThisFrame;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }); UpdateInput();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            UpdateInput(); mouse.MakeCurrent();
            _lastClick = $"active={input.IsActive}, pressed={mouse.leftButton.wasPressedThisFrame}, held={mouse.leftButton.isPressed}, enabled={mouse.enabled}, position={mouse.position.ReadValue()}, ui={input.PointerOverUI(mouse)}";
            input.Tick();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }); UpdateInput();
        }

        private static void UpdateInput()
        {
            // Input System 1.14 exposes explicit update types internally. This is Editor-only test pumping.
            if (InputUpdate == null) throw new MissingMethodException("InputSystem.Update(InputUpdateType)");
            InputUpdate.Invoke(null, DynamicUpdate);
        }

        private static void Finish(Exception error)
        {
            Application.logMessageReceived -= OnUnityLog;
            SessionState.SetBool(PendingKey, false);
            _report ??= new Report();
            if (error == null && _report.unityErrors > 0)
                error = new InvalidOperationException("Unity logged an error during validation: " + _report.firstUnityError);
            _report.success = error == null;
            _report.error = error?.ToString() ?? "";
            _report.completedUtc = DateTime.UtcNow.ToString("O");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(_report, true));
            if (error != null) Debug.LogException(error);
            else Debug.Log($"Core gameplay validation passed: {_report.assertions} assertions, {_report.catalogLevels} levels.");
            if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
            else
            {
                Application.runInBackground = _previousRunInBackground;
                // Scene checks include disposing the flow. Exit Play Mode to restore scene objects.
                if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            }
            _running = false;
        }

        private static void OnUnityLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            _report.unityErrors++;
            if (_report.firstUnityError.Length == 0) _report.firstUnityError = message;
        }

        private sealed class Fixture : IDisposable
        {
            internal readonly ActorCubeFactory Cubes = new();
            internal readonly ActorSliceFactory Slices = new();
            internal readonly Box[] Boxes;
            internal readonly PathRuntime Path;
            internal readonly PuzzleSession Session;
            private readonly Router _router = new();
            internal Fixture(int capacity, params BoxData[] data)
            {
                Boxes = new Box[data.Length];
                var routes = new BoxRoute[data.Length];
                Path = new PathRuntime(new Spline(new[] { new BezierKnot(new float3(0, 0, 0)),
                    new BezierKnot(new float3(10, 0, 0)), new BezierKnot(new float3(10, 0, 10)),
                    new BezierKnot(new float3(0, 0, 10)) }, true), capacity);
                for (int i = 0; i < data.Length; i++)
                {
                    Boxes[i] = new GameObject("FixtureBox").AddComponent<Box>();
                    foreach (var cube in data[i].Cubes) Boxes[i].Cubes.Add(Cubes.Create(cube));
                    routes[i] = new BoxRoute(0, i * 2f);
                }
                Session = new PuzzleSession(Cubes, Slices);
                typeof(PuzzleSession).GetField("_publisher", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Session, _router);
                Session.Initialize(new LevelGameData { Boxes = new List<BoxData>(data) }, new[] { Path }, routes, Boxes);
            }
            internal void Until(Func<bool> condition)
            {
                for (int i = 0; i < 2000 && !condition(); i++) { Session.Tick(.025f); Session.ValidateInvariants(); }
                Check(condition(), "Fixture must settle within its simulation budget.");
            }
            internal void CheckSpacing()
            {
                var slices = Session.Slices;
                for (int i = 0; i < slices.Length; i++)
                {
                    if (slices[i].Location != SliceLocation.OnPath) continue;
                    for (int j = i + 1; j < slices.Length; j++)
                    {
                        if (slices[j].Location != SliceLocation.OnPath || slices[i].Path != slices[j].Path) continue;
                        float gap = Path.Wrap(slices[i].Distance - slices[j].Distance);
                        if (Math.Min(gap, Path.Length - gap) < PuzzleSession.SliceSpacing - .0001f)
                            throw new InvalidOperationException("Traffic spacing was violated.");
                    }
                }
            }
            public void Dispose()
            {
                Session.Clear(); _router.Dispose(); Cubes.Dispose(); Slices.Dispose();
                foreach (var box in Boxes) UnityEngine.Object.DestroyImmediate(box.gameObject);
            }
        }

        // Fixture factories use actual Cube/Slice MonoBehaviours; scene checks above use the production uPools.
        private sealed class ActorCubeFactory : ICubeFactory, IDisposable
        {
            private readonly Stack<Cube> _pool = new();
            private readonly List<Cube> _all = new();
            internal int Returned;
            public void Prewarm(int count) { }
            public Cube Create(CubeData data) { var cube = Create(data.Type); cube.Initialize(data); return cube; }
            public Cube Create(int type, MapBuilder layout = null)
            {
                Cube cube;
                if (_pool.Count > 0) cube = _pool.Pop();
                else { cube = new GameObject("FixtureCube").AddComponent<Cube>(); cube.ReturnAction = Return; _all.Add(cube); }
                cube.OnRent(); cube.gameObject.SetActive(true); cube.Initialize(type, layout); return cube;
            }
            private void Return(Cube cube) { Returned++; cube.OnReturn(); cube.gameObject.SetActive(false); _pool.Push(cube); }
            public void Dispose() { foreach (var cube in _all) if (cube != null) UnityEngine.Object.DestroyImmediate(cube.gameObject); }
        }
        private sealed class ActorSliceFactory : ISliceFactory, IDisposable
        {
            private readonly List<Slice> _all = new();
            internal int Returned;
            public void Prewarm(int count) { }
            public void Configure(Slice slice, int type) { }
            public Slice Create(int type)
            {
                var slice = new GameObject("FixtureSlice").AddComponent<Slice>(); slice.OnRent();
                slice.ReturnAction = Return; _all.Add(slice); return slice;
            }
            private void Return(Slice slice) { Returned++; slice.OnReturn(); slice.gameObject.SetActive(false); }
            public void Dispose() { foreach (var slice in _all) if (slice != null) UnityEngine.Object.DestroyImmediate(slice.gameObject); }
        }
    }
}
