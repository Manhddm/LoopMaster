using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Development.Scripts.Input;
using R3;
using Stateless;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class LoadingShowState : BaseGameState, IDisposable
    {
        private readonly MapBuilder _mapBuilder;

        // private readonly RemoteConfigUseCase _remoteConfigUseCase;
        // private readonly TransitionService _transitionService;
        private readonly ICommandPublisher _publisher;

        private readonly ITouch _touchInput;

        // private readonly LevelUseCase _levelUseCase;
        // private readonly IBoosterRepository _boosterRepository;
        // private readonly IUnlockItemRepository _unlockItemRepository;
        private DisposableBag _bag;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        public LoadingShowState(GameStateMachine stateMachine, GameContext context, MapBuilder mapBuilder,
            ICommandPublisher publisher, ITouch touch) : base(stateMachine, context)
        {
            _mapBuilder = mapBuilder;
        
            _publisher = publisher;
            _touchInput = touch;
            stateMachine.Configure(GameState.LoadingShown)
                .OnActivate(OnActivate)
                .OnEntry(OnEnter)
                .Permit(GameCommand.WaitForInput, GameState.Loaded);
            // .Permit(GameCommand.Tutor, GameState.Tutorial);
        }
        private void OnEnter()
        {
            // AudioManager.PlayMusic(MusicType._BGM2, true);
        }

        private void OnActivate()
        {
            OnActivateAsync().Forget();
        }

        private async UniTask OnActivateAsync()
        {
            await ShowCampaignScreenAndInitialize();
        }
        private async UniTask ShowCampaignScreenAndInitialize()
        {
            // var gamePresenter =
            //     await _transitionService.ShowCampaignScreen("game_play_screen", Context.LevelName, Context.LevelType);
            // Context.ScreenPresenter = gamePresenter;
            if (Context.LevelGameData != null)
            {
                // Context.BallCounts.Value = Context.GameMap.MoveCount;
            }
            // Context.BallCounts.Subscribe(UpdateMove).AddTo(ref _bag);
            BuildMap();
            //await PhysicsWarmup.WarmUpAsync(1.5f, 8, _cts.Token);
            _touchInput.IsActive = false;

            // var levelModel = await _levelUseCase.GetModel(GameMode.Campaign);
            
            // if (!Context.IsLevelReplay)
            // {
            //     var boosterDatabase = await _boosterRepository.GetAsync();
            //     var availableBoosters = boosterDatabase.GetBoosters();
            //     foreach (var availableBooster in availableBoosters)
            //     {
            //         if (availableBooster.LevelUnlock == levelModel.CurrentLevel.Value)
            //         {
            //             /*
            //             var unlockPresenter = await _transitionService.ShowUnlockBoosterModal(availableBooster.BoosterType, "gameplay");
            //             await unlockPresenter.ClaimedCommand.ToNextValueUniTask();
            //             */
            //             TutorialType tutorialType = availableBooster.BoosterType switch
            //             {
            //                 BoosterType.PowerBall => TutorialType.PowerBall,
            //                 BoosterType.BombBall => TutorialType.BombBall,
            //                 BoosterType.TripleBalls => TutorialType.TripleBalls,
            //                 _ => TutorialType.FirstTime
            //             };
            //             ToTutorial(tutorialType);
            //             return;
            //         }
            //     }
            // }

            
            // var currentLevel = levelModel.CurrentLevel.Value;
            //
            // if (!Context.IsLevelReplay)
            // {
            //     var unlockItemDatabase = await _unlockItemRepository.GetAsync();
            //     foreach (var blockMetadata in unlockItemDatabase.GetBlocks())
            //     {
            //         if (blockMetadata.LevelToUnlock == currentLevel)
            //         {
            //             await RunUnlockItemPopup(currentLevel);
            //             WaitForInput();
            //             return;
            //         }
            //     }
            // }
            //
            // if (currentLevel == 1)
            // {
            //     ToTutorial(TutorialType.FirstTime);
            // }
            // else
            // {
            //     WaitForInput();
            // }
            WaitForInput();

        }
        private void BuildMap()
        {
            var map = Context.LevelGameData;
            _mapBuilder.BuildFromData(map);
        }

        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();
            _bag.Dispose();
        }

        private void WaitForInput()
        {
            StateMachine.Fire(GameCommand.WaitForInput);
        }
        
    }
}