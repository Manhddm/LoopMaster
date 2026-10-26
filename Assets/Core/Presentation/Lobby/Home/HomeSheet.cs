using System;
using Core.Domain.Level;
using Core.Presentation.Currency;
using Core.Presentation.Energy;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeSheet : Sheet<HomeViewState>
    {
        [SerializeField] private SkeletonGraphic machine;
        [SerializeField] private EnergyView energyView;
        [SerializeField] private CurrencyView goldView;
        [SerializeField] private CurrencyView starView;
        [SerializeField] private Button settingButton;
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private InfiniteEnergyTimer infiniteEnergyTimer;

        // [SerializeField] private TMP_Text difficultText;

        // [SerializeField] private TMP_Text currentLevelText;
        /*
        [SerializeField] private DOTweenAnimation enterAnimation;
        [SerializeField] private DOTweenAnimation leaveAnimation;
        [SerializeField] private DOTweenAnimation idleAnimation;
        */
        // [SerializeField] private RectTransform leftContainer;
        // [SerializeField] private RectTransform rightContainer;
        [SerializeField] private Button btnAvatarProfile;
        // [SerializeField] private Image imgFrame;
        //
        // [SerializeField] private Image imgFrameBG;

        [SerializeField] private Image imgAvatar;
        [SerializeField] private Sprite normalLevel;
        [SerializeField] private Sprite hardLevel;
        [SerializeField] private Sprite superHardLevel;

        public CurrencyView GoldView => goldView;

        // public CurrencyView StarView => starView;
        public EnergyView EnergyView => energyView;
        public InfiniteEnergyTimer InfiniteEnergyTimer => infiniteEnergyTimer;
        public int TabIndex { get; set; }

        public override UniTask InitializeState(HomeViewState state, Memory<object> args)
        {
            // state.Level
            //     .SubscribeToText(currentLevelText, level => $"{level}")
            //     .AddTo(this);

            settingButton.SubscribeToThrottleCommand(state.SettingCommand).AddTo(this);

            playButton.SubscribeToThrottleCommand(state.PlayCommand).AddTo(this);
            // playButton.onClick.AddListener(() => state.PlayLevelCommand.Execute(state.SelectedLevel.Value));
            //playButton.onClick.AddListener(() => state.PlayCommand.Execute(Unit.Default));
            // state.LevelType
            //     .Subscribe(UpdateLevelType)
            //     .AddTo(this);

            state.EnterCommand
                .Select(_ => true)
                .Subscribe(onNext: SetCanPlayButton)
                .AddTo(this);
            state.LeaveCommand
                .Select(_ => false)
                .Subscribe(onNext: SetCanPlayButton)
                .AddTo(this);
            state.BackToLobbyCommand
                .Subscribe(machineAnimationState => UpdateAnimationMachine(machineAnimationState).Forget()).AddTo(this);
            // state.ShowPreBooster
            //     .Select(x => !x)
            //     .Subscribe(playButton.gameObject.SetActive);
            /*
            state.ResetCommand
                 .Subscribe(onNext: _ => enterAnimation.tween.Rewind())
                 .AddTo(this);

            state.CurrentLevel
                 .SubscribeToText(levelText, level => $"Level {level}")
                 .AddTo(this);
          */
            // state.RefreshMapCellsCommand
            //      .Subscribe(UpdateLevelCells)
            //      .AddTo(this);
            //btnAvatarProfile.SubscribeToCommand(state.ShowProfileCommand).AddTo(this);

            /*
            enterAnimation.tween.OnComplete(() =>
            {
                idleAnimation.tween.Rewind();
                idleAnimation.tween.PlayForward();
            });
            */

            return UniTask.CompletedTask;
        }

        // private void UpdateLevelType(LevelType levelType)
        // {
        //     switch (levelType)
        //     {
        //         case LevelType.Hard:
        //             playButton.image.sprite = hardLevel;
        //             difficultText.text = "Hard";
        //             //difficultText.gameObject.SetActive(true);
        //             break;
        //         case LevelType.VeryHard:
        //             playButton.image.sprite = superHardLevel;
        //             difficultText.text = "Very Hard";
        //             //difficultText.gameObject.SetActive(true);
        //             break;
        //         default:
        //             playButton.image.sprite = normalLevel;
        //             //difficultText.gameObject.SetActive(false);
        //             break;
        //     }
        // }
        private async UniTaskVoid UpdateAnimationMachine(MachineAnimationState state)
        {
            switch (state)
            {
                case MachineAnimationState.Idle:
                    machine.AnimationState.SetAnimation(0, "idle", true);
                    break;
                case MachineAnimationState.Enter:
                    machine.AnimationState.SetAnimation(0, "first", false);
                    await UniTask.WaitUntil(() => machine.AnimationState.GetCurrent(0).IsComplete,
                        cancellationToken: this.GetCancellationTokenOnDestroy());
                    machine.AnimationState.SetAnimation(0, "idle", true);
                    break;
                case MachineAnimationState.Done:
                    machine.AnimationState.SetAnimation(0, "last", false);
                    await UniTask.WaitUntil(() => machine.AnimationState.GetCurrent(0).IsComplete,
                        cancellationToken: this.GetCancellationTokenOnDestroy());
                    machine.AnimationState.SetAnimation(0, "idle", true);
                    break;
            }
        }

        public void UpdateLevelText(int level)
        {
            levelText.text = $"Level {level}";
        }

        private void SetCanPlayButton(bool canPlay)
        {
            if (canPlay)
            {
                playButton.interactable = true;
            }
            else
            {
                playButton.interactable = false;
            }
        }
    }

    public enum MachineAnimationState
    {
        Idle,
        Enter,
        Done
    }
}