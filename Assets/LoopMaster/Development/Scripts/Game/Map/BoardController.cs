using LoopMaster.Development.Scripts.Game.Session;
using System;
using System.Collections.Generic;
using System.Threading;
using Core.Domain.Booster;
using Core.Domain.Commands;
using Core.UseCase.Booster;
using Cysharp.Threading.Tasks;
using JSAM;
using LitMotion;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Development.Scripts.Util;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Command;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Input;
using R3;
using UnityEngine;
using VContainer.Unity;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.Map
{
    [Routes]
    public partial class BoardController : IStartable, ITickable, IDisposable
    {
        private readonly MapBuilder _mapBuilder;
        private readonly Camera _camera;
        private readonly ITouch _touch;
        private readonly ICubeFinishFactory _cubeFinishFactory;
        private readonly PuzzleSession _session;
        private readonly BoosterUseCase _boosterUseCase;
        private IDisposable _touchSubscription;
        private readonly GameStateMachine _machine;
        // private readonly GameplayInputSettings _inputSettings;
        private readonly RaycastHit[] _inputHits = new RaycastHit[128];
        private readonly List<CubeFinish> _finishViews = new();
        private Cube _feedbackCube;
        private bool _started, _disposed;
        private bool _isExecutingUndo;
        private MotionHandle _defeatSlowdownMotion;
        private bool _defeatSlowdownRunning;
        public PuzzleSession Session => _session;
        public event Action<MoveResult> MoveRejected;
        public ReactiveProperty<int> RoadOccupied { get; } = new ReactiveProperty<int>();
        private DisposableBag _bag;

        private const int DefaultLayer = 0;
        private const int HighlightLayer = 6; // Khớp với CullingMask = 64 của TopCamera trong Gameplay.unity
        private const string VibrationPlayerPrefsKey = "Setting_Vibration";
        private bool _isSelectingSwap;
        private Action<Boxs.Box> _onSwapBoxSelected;
        private readonly ICommandPublisher _publisher;
        private int _matchSoundToggle;
        private int _blastSoundToggle;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _cachedVibrator;
        private static bool _vibratorInitialized;
        private static bool _hasVibrator;
#endif

        public bool IsSelectingSwap => _isSelectingSwap;

        public BoardController(MapBuilder mapBuilder, ITouch touch, Camera camera,
            PuzzleSession session, ICubeFinishFactory cubeFinishFactory,
            BoosterUseCase boosterUseCase = null,
            GameStateMachine machine = null,
            ICommandPublisher publisher = null)
        {
            _mapBuilder = mapBuilder;
            _touch = touch;
            _camera = camera;
            _session = session;
            _cubeFinishFactory = cubeFinishFactory;
            _boosterUseCase = boosterUseCase;
            _machine = machine;
            _publisher = publisher;
            _session.RoadOccupied.Subscribe(value => RoadOccupied.Value = value).AddTo(ref _bag);
            _session.SliceEmitted += HandleSliceEmitted;
            _session.SliceReceiving += HandleSliceReceiving;
            _session.SliceCommitted += HandleSliceCommitted;
            _session.IsLosing.Where(losing => losing)
                .Subscribe(_ => PlaySfx(LoopMasterAudioSounds.fail))
                .AddTo(ref _bag);
            // _inputSettings = inputSettings ?? new GameplayInputSettings();
        }

        public void Start()
        {
            if (_started || _disposed) return;
            _started = true;
            _touch.IsActive = false;
            _touchSubscription = _touch.OnTouch.Subscribe(HandleInput);
            _mapBuilder.Built += BindMap;
            _mapBuilder.Cleared += ClearBindings;
            if (_mapBuilder.LevelData != null) BindMap();
        }

        private void BindMap()
        {
            var data = _mapBuilder.LevelData;
            int count = _mapBuilder.Paths.Count;
            if (count == 0 || data.PathLength < 1)
                throw new InvalidOperationException("Gameplay requires a path and positive level PathLength.");
            var paths = new PathRuntime[count];
            for (int i = 0; i < count; i++)
                paths[i] = new PathRuntime(_mapBuilder.Paths[i]);
            var routes = new BoxRoute[_mapBuilder.Boxes.Count];
            for (int i = 0; i < routes.Length; i++)
            {
                // Preserve the current port projection until legacy point indices are decoded.
                Vector3 port = data.Boxes[i].Position +
                    Quaternion.Euler(data.Boxes[i].Rotation) * Vector3.forward * 1.75f;
                float closest = float.MaxValue, distance = 0;
                int pathId = 0;
                for (int p = 0; p < paths.Length; p++)
                {
                    float candidate = paths[p].Project(port, out float squaredDistance);
                    if (squaredDistance >= closest) continue;
                    closest = squaredDistance;
                    pathId = p;
                    distance = candidate;
                }
                routes[i] = new BoxRoute(pathId, distance);
            }

            _cubeFinishFactory.Prewarm(_mapBuilder.Boxes.Count);
            if (_finishViews.Capacity < _mapBuilder.Boxes.Count) _finishViews.Capacity = _mapBuilder.Boxes.Count;
            // Session becomes the lifecycle owner before completion callbacks can return cubes.
            try
            {
                _session.Initialize(data, paths, routes, _mapBuilder.Boxes, _mapBuilder);
            }
            finally
            {
                if (_session.Boxes.Length > 0) _mapBuilder.TransferCubeOwnershipToSession();
            }
            RefreshInputState();
            if (_session.HasUnsupportedRules)
                Debug.LogWarning("Core gameplay loaded: unresolved single/number/group/surprise/cover rules remain blocked. Failure detection is disabled for this level.");
        }

        public void Tick()
        {
            if (_disposed) return;
            if (_feedbackCube != null && !_feedbackCube.AdvanceRejectedFeedback(Time.unscaledDeltaTime))
                _feedbackCube = null;
            if ((_machine == null || _machine.State == GameState.Started) && !_isSelectingSwap) _session.Tick(Time.deltaTime, Time.unscaledDeltaTime);
            SyncDefeatSlowdown();
            // This only evaluates moving actor poses. No state copies, ID mapping or list rebuilding.
            foreach (var slice in _session.Slices) slice.UpdatePose(_mapBuilder);
            RefreshInputState();
        }

        public bool CanUseBooster => !_disposed && !_isSelectingSwap && !_isExecutingUndo &&
            !_session.IsLosing.CurrentValue &&
            (_machine == null || _machine.State == GameState.Started) &&
            _session.State.CurrentValue == PuzzleState.Playing;

        public void RefreshInputState() => _touch.IsActive = !_disposed &&
            !_isExecutingUndo &&
            !_session.IsLosing.CurrentValue &&
            (_machine == null || _machine.State == GameState.Started) &&
            _session.State.CurrentValue == PuzzleState.Playing;

        public bool BeginSwapSelection(Action<Boxs.Box> onBoxSelected = null)
        {
            if (_disposed || _session.State.CurrentValue != PuzzleState.Playing || _session.IsLosing.CurrentValue ||
                !_session.HasAnySwapableBox())
                return false;

            _isSelectingSwap = true;
            _onSwapBoxSelected = onBoxSelected;

            // Chi tiết 3: Dừng toàn bộ Slice trên đường ray


            // Bật TopCamera (Overlay Highlight); màn tối do ShuffleMask trên UI đảm nhiệm.
            _mapBuilder.SetTopCameraActive(true);
            _publisher?.Publish(new SwapSelectionCommand { Active = true });

            // Đưa các Box hợp lệ và toàn bộ Cube bên trong sang Layer 6 (TopCamera)
            SetSwapHighlightLayers(true);
            RefreshInputState();
            return true;
        }

        public bool BeginShuffleSelection(Action<Boxs.Box> onBoxSelected = null) => BeginSwapSelection(onBoxSelected);

        public void EndSwapSelection()
        {
            if (!_isSelectingSwap) return;
            _isSelectingSwap = false;
            _onSwapBoxSelected = null;

            // Tắt TopCamera; tắt ShuffleMask qua SwapSelectionCommand, UI tự đồng bộ.
            _mapBuilder.SetTopCameraActive(false);
            _publisher?.Publish(new SwapSelectionCommand { Active = false });

            SetSwapHighlightLayers(false);





            RefreshInputState();
        }

        public void EndShuffleSelection() => EndSwapSelection();

        private void SetSwapHighlightLayers(bool highlight)
        {
            foreach (var box in _session.Boxes)
            {
                if (box == null) continue;
                int targetLayer = (highlight && box.CanSwap) ? HighlightLayer : DefaultLayer;
                SetLayerRecursively(box.gameObject, targetLayer);
                for (int i = 0; i < box.Cubes.Count; i++)
                {
                    var cube = box.Cubes[i];
                    if (cube != null) SetLayerRecursively(cube.gameObject, targetLayer);
                }
            }
        }

        /// <summary>
        /// Pha chậm dần để thua: session đếm thời gian thực và chốt Failed, còn việc giảm tốc
        /// do Time.timeScale đảm nhiệm chung cho cả game (không nhân speedScale từng hệ con).
        /// </summary>
        private void SyncDefeatSlowdown()
        {
            bool started = _machine == null || _machine.State == GameState.Started;

            if (!_session.IsLosing.CurrentValue)
            {
                if (_defeatSlowdownRunning)
                {
                    _defeatSlowdownRunning = false;
                    _defeatSlowdownMotion.TryCancel();
                    // Đã chốt thua: ép đóng băng đúng 0f một lần thay vì tin vào giá trị cuối của
                    // tween (tween có thể bị cancel lệch một frame, còn sót lại 0.01–0.02).
                    if (_session.State.CurrentValue == PuzzleState.Failed)
                        Time.timeScale = 0f;
                }
                // Chỉ trả tốc độ khi phiên thực sự chơi tiếp (revive); Won thì để state kế tiếp xử lý.
                if (_session.State.CurrentValue == PuzzleState.Playing && Time.timeScale < 1f)
                    Time.timeScale = 1f;
                return;
            }

            if (!started)
            {
                // Pause: nhường Time.timeScale cho FSM, không để tween ghi đè giá trị 0f của Pause.
                if (_defeatSlowdownRunning)
                {
                    _defeatSlowdownRunning = false;
                    _defeatSlowdownMotion.TryCancel();
                }
                return;
            }

            if (_defeatSlowdownRunning) return;

            // Chạy nốt phần thời gian còn lại (pause có thể đã chen giữa).
            float remaining = Mathf.Max(0f, _session.DefeatSlowdownRemaining);
            if (remaining <= 0f)
            {
                Time.timeScale = 0f;
                return;
            }
            _defeatSlowdownRunning = true;
            _defeatSlowdownMotion = MotionHelper.TimeScaleTo(Time.timeScale, 0f, remaining);
        }

        private static void SetLayerRecursively(GameObject obj, int layer)
        {
            obj.layer = layer;
            var tr = obj.transform;
            for (int i = 0; i < tr.childCount; i++)
                SetLayerRecursively(tr.GetChild(i).gameObject, layer);
        }

        public async UniTask<bool> TryExecuteUndoAsync(CancellationToken cancellationToken = default)
        {
            if (_disposed || _isExecutingUndo || !_session.CanUndo())
                return false;

            _isExecutingUndo = true;
            RefreshInputState();

            try
            {
                bool undone = await _session.ExecuteUndoWithAnimationAsync(_mapBuilder, cancellationToken);
                if (undone) PlaySfx(LoopMasterAudioSounds.tool_recall);
                return true;
            }
            finally
            {
                _isExecutingUndo = false;
                RefreshInputState();
            }
        }

        public MoveResult TrySend(int boxId)
        {
            if ((uint)boxId >= (uint)_session.Boxes.Length) return Reject(null, MoveResult.InvalidBox);
            return TrySend(_session.Boxes[boxId]);
        }

        public MoveResult TrySend(Boxs.Box box)
        {
            if (_disposed || (_machine != null && _machine.State != GameState.Started))
                return Reject(box, MoveResult.NotPlaying);
            var result = _session.TrySend(box);
            if (result == MoveResult.Accepted)
            {
                return result;
            }
            return Reject(box, result);
        }

        private MoveResult Reject(Boxs.Box box, MoveResult reason)
        {
            if (_feedbackCube != null) _feedbackCube.ClearRejectedFeedback();
            _feedbackCube = box != null ? box.TopCube : null;
            if (_feedbackCube != null) _feedbackCube.ShowRejectedFeedback();
            MoveRejected?.Invoke(reason);
            return reason;
        }

        private void HandleInput(Vector2 position)
        {
            RefreshInputState();
            if (!_touch.IsActive || _camera == null) return;
            int hitCount = Physics.RaycastNonAlloc(_camera.ScreenPointToRay(position), _inputHits);
                // _inputSettings.RaycastDistance, _inputSettings.LayerMask, QueryTriggerInteraction.Ignore);
            // Cube cube = null;
            Boxs.Box boxView = null;
            float cubeDistance = float.MaxValue, boxDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                var hit = _inputHits[i];
                var candidateBox = hit.collider.GetComponentInParent<Boxs.Box>();
                if (candidateBox != null && candidateBox.Path != null && hit.distance < boxDistance)
                { boxView = candidateBox; boxDistance = hit.distance; }
            }
            if (boxView == null || boxView.Path == null) return;

            if (_isSelectingSwap)
            {
                if (boxView.CanSwap)
                {
                    if (_onSwapBoxSelected != null)
                        _onSwapBoxSelected.Invoke(boxView);
                    else
                        ExecuteSwapAsync(boxView).Forget();
                }
                else
                {
                    Reject(boxView, MoveResult.Blocked); // Nháy đỏ nếu bấm vào box không hợp lệ
                }
                return;
            }

            TrySend(boxView);
        }

        private async UniTaskVoid ExecuteSwapAsync(Boxs.Box box)
        {
            int generation = _session.Generation;
            if (!_session.TrySwapBox(box, generation))
            {
                Reject(box, MoveResult.Blocked);
                return;
            }

            PlaySfx(LoopMasterAudioSounds.tool_exchange);

            if (_boosterUseCase != null)
            {
                try
                {
                    var swapModel = await _boosterUseCase.GetBooster(BoosterType.Swap);
                    await _boosterUseCase.Spend(swapModel, "Gameplay.Swap");
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            EndSwapSelection();
        }

        private void ClearBindings()
        {
            EndSwapSelection();
            _defeatSlowdownMotion.TryCancel();
            Time.timeScale = 1f;
            _touch.IsActive = false;
            if (_feedbackCube != null) _feedbackCube.ClearRejectedFeedback();
            _feedbackCube = null;
            foreach (var finish in _finishViews)
                if (finish != null) finish.ReturnToPool();
            _finishViews.Clear();
            _session.Clear();
        }

        [Route]
        private void OnToggleBooster(ToggleBoosterCommand command)
        {
            if (command.Type == BoosterType.Swap)
            {
                if (_isSelectingSwap)
                {
                    EndSwapSelection();
                }
                else
                {
                    if (_session.State.CurrentValue != PuzzleState.Playing || !_session.HasAnySwapableBox())
                        return;
                    BeginSwapSelection();
                }
            }
        }

        [Route]
        private void OnCancelBooster(CancelBoosterCommand command)
        {
            if (command.Type == BoosterType.Swap)
            {
                EndSwapSelection();
            }
        }

        [Route]
        private void OnCommand(DoneBoxCommand command)
        {
            var box = command.Box;
            int doneColor = box.CompletedColor;
            foreach (var boxLock in _mapBuilder.BoxLocks)
                if (boxLock != null && boxLock.ColorId == doneColor) boxLock.UnlockBox().Forget();
            SyncNumLocks();
            var finish = _cubeFinishFactory.Create(command.Position, command.Rotation.eulerAngles, doneColor);
            _finishViews.Add(finish);
            finish.PlayAnimation();
            finish.ActiveSprite(true);
            PlaySfx((_blastSoundToggle++ & 1) == 0
                ? LoopMasterAudioSounds.rock_blast
                : LoopMasterAudioSounds.snow_blast);
        }

        /// <summary>
        /// Đồng bộ số trên các lớp phủ BoxNumLock theo luật trong session. Hoàn thành một khay
        /// giảm 1 điểm ở mọi khay số, nên mỗi DoneBoxCommand chỉ cần đọc lại trạng thái hiện tại.
        /// </summary>
        private void SyncNumLocks()
        {
            var numLocks = _mapBuilder.NumLocks;
            for (int i = 0; i < numLocks.Count; i++)
            {
                var view = numLocks[i];
                if (view == null || view.IsBroken) continue;
                if ((uint)view.BoxId >= (uint)_session.Boxes.Length) continue;
                var lockedBox = _session.Boxes[view.BoxId];
                if (lockedBox == null) continue;
                view.SetCount(lockedBox.NumLock);
                if (lockedBox.NumLock == 0) view.Break();
            }
        }

        /// <summary>
        /// Phản hồi tức thì khi từng lát nhảy từ Box ra băng chuyền (JumpToTransfer):
        /// phát âm thanh pop-out ở basePitch = 1.0f và kích hoạt xung rung 20ms.
        /// </summary>
        private void HandleSliceEmitted()
        {
            PlaySfxWithPitch(LoopMasterAudioSounds.pop, 1.0f);
            TriggerHapticPulse();
        }

        /// <summary>
        /// Phản hồi tức thì khi từng lát nhảy từ băng chuyền vào Box (JumpToBox):
        /// phát âm thanh pop-in với pitch tăng dần theo combo (1.0 -> 1.5) và kích hoạt xung rung 20ms.
        /// </summary>
        private void HandleSliceReceiving(int comboCount)
        {
            float comboPitch = Mathf.Clamp(1.0f + (comboCount * 0.05f), 1.0f, 1.5f);
            PlaySfxWithPitch(LoopMasterAudioSounds.pop_in, comboPitch);
            TriggerHapticPulse();
        }

        private void HandleSliceCommitted()
        {
            PlaySfx((_matchSoundToggle++ & 1) == 0
                ? LoopMasterAudioSounds.match
                : LoopMasterAudioSounds.match_2);
        }

        /// <summary>
        /// Gọi JSAM trực tiếp, chỉ chặn khi AudioManager chưa tồn tại (EditMode test/khởi động sớm).
        /// </summary>
        private static void PlaySfx(LoopMasterAudioSounds sound)
        {
            if (AudioManager.Instance != null) AudioManager.PlaySound(sound);
        }

        private static void PlaySfxWithPitch(LoopMasterAudioSounds sound, float pitch)
        {
            if (AudioManager.Instance == null) return;
            var helper = AudioManager.PlaySound(sound);
            if (helper != null && helper.AudioSource != null)
            {
                helper.AudioSource.pitch = pitch;
            }
        }

        /// <summary>
        /// Kích hoạt xung rung micro 18ms trên Android (tôn trọng cài đặt Setting_Vibration).
        /// Cache đối tượng vibrator để không cấp phát JNI lặp lại ở nhịp 50ms/lát.
        /// </summary>
        private static void TriggerHapticPulse()
        {
            if (PlayerPrefs.GetInt(VibrationPlayerPrefsKey, 1) == 0) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_vibratorInitialized)
                {
                    _vibratorInitialized = true;
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    if (currentActivity != null)
                    {
                        _cachedVibrator = currentActivity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                        _hasVibrator = _cachedVibrator != null && _cachedVibrator.Call<bool>("hasVibrator");
                    }
                }
                if (_hasVibrator && _cachedVibrator != null)
                {
                    _cachedVibrator.Call("vibrate", 18L); // Xung rung micro 18ms theo chuẩn game gốc
                }
            }
            catch
            {
                _hasVibrator = false;
            }
#endif
        }

        public void Dispose()
        {
            if (_disposed) return;
            _session.SliceEmitted -= HandleSliceEmitted;
            _session.SliceReceiving -= HandleSliceReceiving;
            _session.SliceCommitted -= HandleSliceCommitted;
            _bag.Dispose();
            _disposed = true;
            UnmapRoutes();
            _touchSubscription?.Dispose();
            _mapBuilder.Built -= BindMap;
            _mapBuilder.Cleared -= ClearBindings;
            ClearBindings();
        }
    }
}
