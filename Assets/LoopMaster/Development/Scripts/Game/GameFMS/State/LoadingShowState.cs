using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using LoopMaster.Core.Shared;
using LoopMaster.Development.Scripts.Game.Map;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class LoadingShowState : BaseGameState
    {
        [Inject] private TransitionService _transitionService;
        [Inject] private PuzzleSession _puzzleSession;
        [Inject] private MapBuilder _mapBuilder;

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
            ShowCampaignScreenAndInitialize().Forget();
        }

        private async UniTask ShowCampaignScreenAndInitialize()
        {
            BuildMap();
            var gamePresenter =
                await _transitionService.ShowCampaignScreen(Context.CurrentLevel.Value, Context.CurrentLevelType.Value,
                    0, Context.LevelGameData.PathLength);
            Context.GameplayPresenter = gamePresenter;
            StateMachine.Fire(GameCommand.WaitForInput);
        }

        private void BuildMap()
        {
            var map = Context.LevelGameData;
            _mapBuilder.BuildFromData(map);
        }
    }
}