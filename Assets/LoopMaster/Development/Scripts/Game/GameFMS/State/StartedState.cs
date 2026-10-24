using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Game.Session;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Input;
using LoopMaster.Development.Scripts.Util;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class StartedState : BaseGameState, ITickable
    {
        private readonly ITouch _touchInput;
        private readonly PuzzleSession _session;
        
        private DisposableBag _bag;
        public StartedState(GameStateMachine stateMachine, GameContext context, ITouch touchInput, PuzzleSession session) : base(stateMachine, context)
        {
            _touchInput = touchInput;
            _session = session;
            session.State
                .Where(s => s != PuzzleState.Playing)
                .Subscribe(s => WinAndTakeOut(s == PuzzleState.Won))
                .AddTo(ref _bag);
            stateMachine.Configure(GameState.Started)
                .OnEntryFrom(GameCommand.Start, OnEntryFromStart, "StartedState OnEntryFromStart")
                .OnEntryFrom(GameCommand.Resume, OnEntryFromResume, "StartedState OnEntryFromResume")
                // .OnEntryFrom(Context.ChooseBoosterTrigger, OnEntryBoughtBooster,
                //     "StartedState OnEntryBoughtBooster")
                .OnEntryFrom(Context.ReviveTrigger, OnEntryFromRevive, "StartedState OnEntryFromRevive")
                .OnExit(OnExit)
                .Permit(GameCommand.Pause, GameState.Paused)
                .Permit(GameCommand.End, GameState.Ended)
                .Permit(GameCommand.Lose, GameState.Lost)
                .Permit(GameCommand.Win, GameState.Won)
                .Permit(GameCommand.ChooseBooster, GameState.UsedBooster)
                .Permit(GameCommand.BuyBooster, GameState.BoughtBooster);
        }
        private void OnEntryFromStart()
        {
            

            // _unityEventUseCase.ApplicationPauseCommand
            //                   .Where(_ => Context.CanSuspend)
            //                   .Subscribe(HandleApplicationPause)
            //                   .AddTo(ref _bag);
            // Context.ScreenPresenter.SetBoosterGroupActive(true);
            // CountDown();
            // if (Context.PreBooster.Contains(BoosterType.ExtraTime)) 
            //     Context.GameTime.Value += GameConfig.EXTRA_TIME_PRE_BOOSTER;
            
            // if (!Context.IsLevelReplay)
            // {
            //     SpendEnergy().Forget();
            // }

            // SpendPreBoosters().Forget();
            _touchInput.IsActive = true;
            // _boardController.GameplayHintsEnabled.Value = true;
            // if (!Context.IsLevelReplay)
            // {
            // _publisher.PublishAsync(new StartLevelCommand());    
            // }
            // _suspendUseCase.ClearModel();
            // Context.GameStopwatch.Start();
        }
        private void OnEntryFromResume()
        {
            // CountDown();
            _touchInput.IsActive = true;
            // Context.GameStopwatch.Start();
        }
        private void OnEntryFromRevive(int reviveCount)
        {
            // Hồi sinh = cộng thêm ô trống + đưa PuzzleSession từ Failed về Playing.
            // Trước đây gọi TryAddExtraSlots(2) nên vừa truyền sai tham số (2 là generation,
            // không phải số ô) vừa bị từ chối vì session đang ở state Failed -> bàn chơi đứng im.
            if (!_session.TryRevive(GameConfig.ADD_EXTRA_SLOT_FROM_REVICE))
                Debug.LogWarning($"[StartedState] Revive bị từ chối: state = {_session.State.CurrentValue}");
            // Required: revive chỉ xảy ra sau khi gameplay presenter đã được tạo.
            Context.GameplayPresenter.MaxCapacity.Value = _session.SlotCapacity;
            _touchInput.IsActive = true;
            // Context.GameStopwatch.Start();
        }

        private void WinAndTakeOut(bool isWin)
        {
            if (isWin)
            {
                StateMachine.FireAsync(GameCommand.Win);
            }
            else
            {
                StateMachine.FireAsync(Context.EndTrigger, EndGameType.CantSolve).Forget();
            }
        }
        private void OnExit()
        {
            
            // _motionHandle.TryCancel();
            _touchInput.IsActive = false;
            // AudioManager.StopAllMusic();
        }

        public void Tick()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Phím tắt kiểm thử: W = thắng ngay, L = thua ngay. Không tồn tại trên build phát hành.
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.wKey.wasPressedThisFrame) WinAndTakeOut(true);
            else if (keyboard.lKey.wasPressedThisFrame) WinAndTakeOut(false);
#endif
        }
    }
}
