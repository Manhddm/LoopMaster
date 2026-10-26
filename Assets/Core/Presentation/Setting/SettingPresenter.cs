using System;
using Core.UseCase.Setting;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;

namespace Core.Presentation.Setting
{
    public sealed class SettingPresenter : ModalPresenter<SettingModal, SettingViewState>
    {
        // ponytail: placeholder cho tới khi có IAP / auth / Help Center thật.
        private const string SupportEmail = "manhducdongyb@gmail.com";
        private const string PrivacyUrl = "https://github.com/Manhddm";

        private readonly ISettingService _settings;
        private readonly Func<UniTask> _closeAction;
        private DisposableBag _bag;

        public SettingPresenter(SettingModal view, ISettingService settings, Func<UniTask> closeAction) : base(view)
        {
            _settings = settings;
            _closeAction = closeAction;
        }

        protected override UniTask Initialize(Memory<object> args, SettingViewState state, SettingModal view)
        {
            state.IsMusicOn.Value = _settings.IsMusicOn.Value;
            state.IsSoundOn.Value = _settings.IsSoundOn.Value;
            state.IsVibrationOn.Value = _settings.IsVibrationOn.Value;
            state.IsSignedIn.Value = _settings.IsSignedIn.Value;
            state.Language.Value = _settings.CurrentLanguage.Value;
            state.AccountStatusText.Value = _settings.IsSignedIn.Value ? "Signed in" : "Not signed in";
            state.VersionText.Value = "v" + Application.version;

            state.ToggleMusicCommand.Subscribe(_ => Toggle(_settings.IsMusicOn, state.IsMusicOn)).AddTo(ref _bag);
            state.ToggleSoundCommand.Subscribe(_ => Toggle(_settings.IsSoundOn, state.IsSoundOn)).AddTo(ref _bag);
            state.ToggleVibrationCommand.Subscribe(_ => Toggle(_settings.IsVibrationOn, state.IsVibrationOn)).AddTo(ref _bag);
            state.CloseCommand.Subscribe(_ => CloseAsync().Forget()).AddTo(ref _bag);

            // ponytail: 5 nút dưới chỉ log cho tới khi có IAP/auth/Help Center;
            // thay bằng use case thật rồi bỏ log.
            state.LanguageCommand.Subscribe(_ => Debug.Log("[Settings] Language picker chưa có — giữ \"" + _settings.CurrentLanguage.Value + "\".")).AddTo(ref _bag);
            state.RestorePurchaseCommand.Subscribe(_ => Debug.Log("[Settings] Restore purchase chưa có IAP.")).AddTo(ref _bag);
            state.SignCommand.Subscribe(_ => Debug.Log("[Settings] Sign in/out chưa có provider.")).AddTo(ref _bag);
            state.ContactSupportCommand.Subscribe(_ => OpenContact()).AddTo(ref _bag);
            state.AboutCommand.Subscribe(_ => OpenAbout()).AddTo(ref _bag);
            state.DeleteAccountCommand.Subscribe(_ => Debug.Log("[Settings] Delete account chưa có backend.")).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        private static void Toggle(ReactiveProperty<bool> source, ReactiveProperty<bool> mirror)
        {
            source.Value = !source.Value;
            mirror.Value = source.Value;
        }

        private async UniTaskVoid CloseAsync()
        {
            if (_closeAction != null) await _closeAction();
        }

        private void OpenContact()
        {
            Application.OpenURL("mailto:" + SupportEmail);
        }

        private void OpenAbout()
        {
            Debug.Log("[Settings] version " + Application.version + " — " + PrivacyUrl);
            Application.OpenURL(PrivacyUrl);
        }

        protected override void Dispose(SettingViewState state, SettingModal view)
        {
            _bag.Dispose();
            base.Dispose(state, view);
        }
    }
}
