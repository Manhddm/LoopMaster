using System;
using Core.Shared;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Map;
using R3;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class LoadingShowState : BaseGameState, IDisposable
    {
        [Inject] private TransitionService _transitionService;
        [Inject] private PuzzleSession _puzzleSession;
        [Inject] private MapBuilder _mapBuilder;
        [Inject] private BoardController _boardController;
        private DisposableBag _bag;
        public LoadingShowState(GameStateMachine machine, GameContext context) : base(machine, context)
        {
            machine.Configure(GameState.LoadingShown)
                .OnActivate(OnActivate)
                .OnEntry(OnEntry)
                .Permit(GameCommand.WaitForInput, GameState.Loaded);
        }

        private void OnActivate()
        {
            OnActivateAsync().Forget();
        }

        private void OnEntry()
        {
            _transitionService.CloseAllPopup();
            _puzzleSession.IsPaused = true;
        }

        private async UniTask OnActivateAsync()
        {
            // Debug.Log($"LoadingShownState OnActivate IsLevelReplay : {Context.IsLevelReplay}");
            //Context.TotalGoal = Context.MapSolver.GetTotalGoal();
            // Context.GameTime.Value = Context.Map.TimeToPlay;
            // _boardController.Initialize(Context.MapSolver);
            // var levelModel = await _levelUseCase.GetModel(GameMode.Campaign);
            // _boardController.SetCanShowHint(await _remoteConfigUseCase.CanShowAutoHint(levelModel.CurrentLevel.Value));
            // _matchController.Initialize(Context.MapSolver);
            await ShowCampaignScreenAndInitialize();
        }

        private async UniTask ShowCampaignScreenAndInitialize()
        {
            BuildMap();
            var gamePresenter =
                await _transitionService.ShowCampaignScreen(Context.CurrentLevel.Value, Context.CurrentLevelType.Value,
                    0, _puzzleSession.RoadCapacity, playAnimation: false);
            Context.GameplayPresenter = gamePresenter;
            gamePresenter.MaxCapacity.Value = _puzzleSession.RoadCapacity;
            gamePresenter.BindExtraSlot(
                () => _puzzleSession.State == PuzzleState.Playing && !_puzzleSession.IsPaused,
                () => _puzzleSession.Generation,
                generation =>
                {
                    if (!_puzzleSession.TryAddExtraSlots(generation)) return false;
                    gamePresenter.MaxCapacity.Value = _puzzleSession.RoadCapacity;
                    return true;
                });
            gamePresenter.BindUndo(
                () => _puzzleSession.CanUndo(),
                ct => _boardController.TryExecuteUndoAsync(ct)
            );
            _puzzleSession.StateChanged -= OnSessionStateChanged;
            _puzzleSession.StateChanged += OnSessionStateChanged;
            _puzzleSession.RoadOccupied.Subscribe(value => gamePresenter.RoadOccupied.Value = value).AddTo(ref _bag);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            await _transitionService.HideLoadingScreen(playAnimation: true);
            StateMachine.Fire(GameCommand.WaitForInput);
        }

        private void OnSessionStateChanged(PuzzleState state)
        {
            if (state != PuzzleState.Playing)
            {
                Context.GameplayPresenter?.StopExtraSlot();
            }
        }

        private void BuildMap()
        {
            var map = Context.LevelGameData;
            _mapBuilder.BuildFromData(map);
        }

        public void Dispose()
        {
            if (_puzzleSession != null) _puzzleSession.StateChanged -= OnSessionStateChanged;
            _bag.Dispose();
        }
    }
}
