using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Setting
{
    public sealed class SettingModal : Modal<SettingViewState>
    {
        [Header("Toggle rows")]
        [SerializeField] private Button musicButton;
        [SerializeField] private GameObject musicOn;
        [SerializeField] private GameObject musicOff;
        [SerializeField] private Button soundButton;
        [SerializeField] private GameObject soundOn;
        [SerializeField] private GameObject soundOff;
        [SerializeField] private Button vibrationButton;
        [SerializeField] private GameObject vibrationOn;
        [SerializeField] private GameObject vibrationOff;

        [Header("Action buttons")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button languageButton;
        [SerializeField] private Button restoreButton;
        [SerializeField] private Button signButton;
        [SerializeField] private Button contactButton;
        [SerializeField] private Button aboutButton;
        [SerializeField] private Button deleteAccountButton;

        [Header("Sign row")]
        [SerializeField] private GameObject signOutArrow;

        private DisposableBag _bag;

        public override UniTask InitializeState(SettingViewState state, Memory<object> args)
        {
            // Fail-Fast: tất cả reference dưới đây là bắt buộc và đã gán trên SettingsDialog.prefab.
            // Thiếu reference phải nổ ngay, không im lặng bỏ qua để nút bấm "chết" mà không có log.
            closeButton.OnClickAsObservable().Subscribe(_ => state.CloseCommand.Execute(Unit.Default)).AddTo(ref _bag);
            musicButton.OnClickAsObservable().Subscribe(_ => state.ToggleMusicCommand.Execute(Unit.Default)).AddTo(ref _bag);
            soundButton.OnClickAsObservable().Subscribe(_ => state.ToggleSoundCommand.Execute(Unit.Default)).AddTo(ref _bag);
            vibrationButton.OnClickAsObservable().Subscribe(_ => state.ToggleVibrationCommand.Execute(Unit.Default)).AddTo(ref _bag);
            languageButton.OnClickAsObservable().Subscribe(_ => state.LanguageCommand.Execute(Unit.Default)).AddTo(ref _bag);
            restoreButton.OnClickAsObservable().Subscribe(_ => state.RestorePurchaseCommand.Execute(Unit.Default)).AddTo(ref _bag);
            signButton.OnClickAsObservable().Subscribe(_ => state.SignCommand.Execute(Unit.Default)).AddTo(ref _bag);
            contactButton.OnClickAsObservable().Subscribe(_ => state.ContactSupportCommand.Execute(Unit.Default)).AddTo(ref _bag);
            aboutButton.OnClickAsObservable().Subscribe(_ => state.AboutCommand.Execute(Unit.Default)).AddTo(ref _bag);
            deleteAccountButton.OnClickAsObservable().Subscribe(_ => state.DeleteAccountCommand.Execute(Unit.Default)).AddTo(ref _bag);

            state.IsMusicOn.Subscribe(value => SetToggle(musicOn, musicOff, value)).AddTo(ref _bag);
            state.IsSoundOn.Subscribe(value => SetToggle(soundOn, soundOff, value)).AddTo(ref _bag);
            state.IsVibrationOn.Subscribe(value => SetToggle(vibrationOn, vibrationOff, value)).AddTo(ref _bag);
            state.IsSignedIn.Subscribe(value => signOutArrow.SetActive(value)).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        private static void SetToggle(GameObject on, GameObject off, bool value)
        {
            on.SetActive(value);
            off.SetActive(!value);
        }

        protected override void OnDestroy()
        {
            _bag.Dispose();
            base.OnDestroy();
        }
    }
}
