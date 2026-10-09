using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.GameFMS.State;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Scripts.Level;
using UnityEngine;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    /// <summary>Owns level lifecycle. PuzzleSession remains the authority for puzzle outcomes.</summary>
    public sealed class GameStateController : ITickable, IDisposable
    {
        private readonly GameStateMachine _machine;
        private readonly PuzzleSession _session;
        private readonly BoardController _board;
        private readonly MapBuilder _map;
        private readonly LevelDatabase _levels;
        private readonly CancellationTokenSource _lifetime = new();
        private CancellationTokenSource _loadCancellation;
        private bool _busy, _disposed, _outcomePending, _exiting;
        private int _requestedLevel = 1;
        public GameContext Context { get; }
        public GameState State => _machine.State;
        public bool IsBusy => _busy;
        public event Action<GameState> StateChanged;
        public event Action<PuzzleState> OutcomeReached;
        public event Action<Exception> LoadFailed;
        public event Action<MoveResult> MoveRejected;

        // Resolve every state before SceneReady can issue a command.
        public GameStateController(GameStateMachine machine, GameContext context, PuzzleSession session,
            BoardController board, MapBuilder map, LevelDatabase levels,
            LoadingShowState loading, LoadedState loaded, StartedState started, PausedState paused,
            WonState won, LostState lost, EndedState ended)
        {
            _machine = machine;
            Context = context;
            _session = session;
            _board = board;
            _map = map;
            _levels = levels;
            _session.StateChanged += OnPuzzleStateChanged;
            _board.MoveRejected += OnMoveRejected;
            _machine.OnTransitioned(OnTransitioned);
            Context.OnRetry = () => RetryAsync().Forget(Debug.LogException);
            Context.OnNext = () => NextAsync().Forget(Debug.LogException);
            Context.OnPause = () => PauseAsync().Forget(Debug.LogException);
            Context.OnResume = () => ResumeAsync().Forget(Debug.LogException);
            Context.OnBackToLobby = () => ExitAsync().Forget(Debug.LogException);
        }

        public UniTask<bool> LoadLevelAsync(int level, CancellationToken cancellation = default) =>
            LoadAsync(level, null, cancellation);

        public UniTask<bool> LoadMapAsync(LevelGameData data, int level = 1, CancellationToken cancellation = default)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return LoadAsync(level, data, cancellation);
        }

        public UniTask<bool> RetryAsync(CancellationToken cancellation = default) => _disposed
            ? UniTask.FromResult(false)
            : LoadLevelAsync(Context.CurrentLevel.Value > 0 ? Context.CurrentLevel.Value : _requestedLevel, cancellation);

        public UniTask<bool> NextAsync(CancellationToken cancellation = default)
        {
            if (_disposed || _busy || State != GameState.Won || !_levels.HasLevel(Context.CurrentLevel.Value + 1))
                return UniTask.FromResult(false);
            return LoadLevelAsync(Context.CurrentLevel.Value + 1, cancellation);
        }

        private async UniTask<bool> LoadAsync(int level, LevelGameData suppliedData, CancellationToken cancellation)
        {
            if (_disposed || _busy || _exiting) return false;
            _busy = true;
            _requestedLevel = level;
            var operation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellation);
            _loadCancellation = operation;
            try
            {
                _board.Start(); // Bind subscriptions before the first map is built.
                await _machine.FireAsync(GameCommand.Load);
                _board.RefreshInputState();
                _map.Clear();
                Context.LevelGameData = null;
                Context.LastLoadError = null;
                operation.Token.ThrowIfCancellationRequested();
                if (level < 1 || (suppliedData == null && !_levels.HasLevel(level)))
                    throw new ArgumentOutOfRangeException(nameof(level), level, "Level is outside the catalog.");
                // Even a cached level yields once: LoadingShown can render and repeated requests are rejected.
                await UniTask.Yield(PlayerLoopTiming.Update, operation.Token);
                var data = suppliedData ?? await _levels.GetLevelAsync(level, operation.Token);
                operation.Token.ThrowIfCancellationRequested();
                Context.CurrentLevel.Value = level;
                Context.CurrentLevelType.Value = LevelType.Normal;
                Context.LevelGameData = data;
                _map.BuildFromData(data);
                _session.IsPaused = true;
                await _machine.FireAsync(GameCommand.WaitForInput);
                await _machine.FireAsync(GameCommand.Start);
                _board.RefreshInputState();
                return true;
            }
            catch (OperationCanceledException) when (operation.IsCancellationRequested)
            {
                if (!_disposed) await EndFailedLoadAsync(null);
                return false;
            }
            catch (Exception error)
            {
                if (_disposed) return false;
                await EndFailedLoadAsync(error);
                return false;
            }
            finally
            {
                if (_loadCancellation == operation) _loadCancellation = null;
                operation.Dispose();
                _busy = false;
            }
        }

        private async UniTask EndFailedLoadAsync(Exception error)
        {
            _map.Clear();
            Context.LevelGameData = null;
            Context.LastLoadError = error;
            if (_machine.CanFire(GameCommand.LoadFailed)) await _machine.FireAsync(GameCommand.LoadFailed);
            else if (_machine.CanFire(GameCommand.Exit)) await _machine.FireAsync(GameCommand.Exit);
            _board.RefreshInputState();
            if (error != null) LoadFailed?.Invoke(error);
        }

        public UniTask<bool> PauseAsync() => ChangeStateAsync(GameCommand.Pause);
        public UniTask<bool> ResumeAsync() => ChangeStateAsync(GameCommand.Resume);

        private async UniTask<bool> ChangeStateAsync(GameCommand command)
        {
            if (_disposed || _busy || (_exiting && command != GameCommand.Exit) || !_machine.CanFire(command)) return false;
            _busy = true;
            try
            {
                await _machine.FireAsync(command);
                _board.RefreshInputState();
                return true;
            }
            finally { _busy = false; }
        }

        public async UniTask ExitAsync()
        {
            if (_disposed || _exiting) return;
            _exiting = true;
            try
            {
                _loadCancellation?.Cancel();
                await UniTask.WaitUntil(() => !_busy || _disposed, cancellationToken: _lifetime.Token);
                if (_disposed) return;
                await ChangeStateAsync(GameCommand.Exit);
                _map.Clear();
                Context.LevelGameData = null;
                _board.RefreshInputState();
            }
            catch (OperationCanceledException) when (_disposed) { }
            finally { _exiting = false; }
        }

        public void Tick()
        {
            if (_disposed || _busy || !_outcomePending || State != GameState.Started) return;
            _outcomePending = false;
            if (_session.State == PuzzleState.Won || _session.State == PuzzleState.Failed)
                ApplyOutcomeAsync(_session.State).Forget(Debug.LogException);
        }

        private async UniTask ApplyOutcomeAsync(PuzzleState result)
        {
            if (await ChangeStateAsync(result == PuzzleState.Won ? GameCommand.Win : GameCommand.Lose))
                OutcomeReached?.Invoke(result);
        }

        private void OnPuzzleStateChanged(PuzzleState state) => _outcomePending = state != PuzzleState.Empty;
        private void OnMoveRejected(MoveResult result) => MoveRejected?.Invoke(result);
        private void OnTransitioned(Stateless.StateMachine<GameState, GameCommand>.Transition transition)
        {
            if (!_disposed) StateChanged?.Invoke(transition.Destination);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _session.StateChanged -= OnPuzzleStateChanged;
            _board.MoveRejected -= OnMoveRejected;
            _lifetime.Cancel();
            _loadCancellation?.Cancel();
            if (_map != null) _map.Clear();
            Context.Dispose();
            _lifetime.Dispose();
            StateChanged = null;
            OutcomeReached = null;
            LoadFailed = null;
            MoveRejected = null;
        }
    }
}
