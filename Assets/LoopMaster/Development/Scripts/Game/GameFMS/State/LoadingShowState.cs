using LoopMaster.Development.Scripts.Game.Session;
using System;
using Core.Presentation.Shared;
using Cysharp.Threading.Tasks;
using JSAM;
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
                    0, _puzzleSession.SlotCapacity, playAnimation: false);
            Context.GameplayPresenter = gamePresenter;
            gamePresenter.MaxCapacity.Value = _puzzleSession.SlotCapacity;
            gamePresenter.BindExtraSlot(
                () => _boardController.CanUseBooster,
                () => _puzzleSession.Generation,
                generation =>
                {
                    if (!_puzzleSession.TryAddExtraSlots(generation)) return false;
                    // AudioManager là optional: có thể chưa tồn tại trong EditMode test / scene không có audio.
                    if (AudioManager.Instance != null) AudioManager.PlaySound(LoopMasterAudioSounds.tool_add_space);
                    gamePresenter.MaxCapacity.Value = _puzzleSession.SlotCapacity;
                    return true;
                });
            gamePresenter.BindUndo(
                ct => _boardController.TryExecuteUndoAsync(ct)
            );

            _puzzleSession.State.Subscribe(OnSessionStateChanged).AddTo(ref _bag);
            _puzzleSession.SlotOccupied.Subscribe(value => gamePresenter.SlotOccupied.Value = value).AddTo(ref _bag);
            // Trạng thái "có dùng được Undo không" đẩy qua R3 thay vì Func:
            // PuzzleUndoService cập nhật CanUseUndo mỗi tick, UI tự phản ứng theo.
            _puzzleSession.CanUseUndo.Subscribe(value => gamePresenter.CanUseUndo.Value = value).AddTo(ref _bag);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            await _transitionService.HideLoadingScreen(playAnimation: true);
            StateMachine.Fire(GameCommand.WaitForInput);
        }

        private void OnSessionStateChanged(PuzzleState state)
        {
            if (state != PuzzleState.Playing)
            {
                // Required: presenter được gán trước khi subscribe (cùng ShowCampaignScreenAndInitialize).
                Context.GameplayPresenter.StopExtraSlot();
            }
        }

        private void BuildMap()
        {
            var map = Context.LevelGameData;
            _mapBuilder.BuildFromData(map);
        }

        public void Dispose()
        {

            _bag.Dispose();
        }
    }
}
