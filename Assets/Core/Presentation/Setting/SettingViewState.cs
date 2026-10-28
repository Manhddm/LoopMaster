using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Setting
{
    /// <summary>
    /// Trạng thái hiển thị của SettingsDialog. Command do View phát, Presenter xử lý;
    /// giá trị on/off do Presenter đẩy ngược lại View qua ReactiveProperty.
    /// </summary>
    public sealed class SettingViewState : ViewState
    {
        public ReactiveProperty<bool> IsMusicOn { get; } = new(true);
        public ReactiveProperty<bool> IsSoundOn { get; } = new(true);
        public ReactiveProperty<bool> IsVibrationOn { get; } = new(true);
        public ReactiveProperty<bool> IsSignedIn { get; } = new(false);
        public ReactiveProperty<string> Language { get; } = new("en");
        public ReactiveProperty<string> AccountStatusText { get; } = new(string.Empty);
        public ReactiveProperty<string> VersionText { get; } = new(string.Empty);

        public ReactiveCommand CloseCommand { get; } = new();
        public ReactiveCommand ToggleMusicCommand { get; } = new();
        public ReactiveCommand ToggleSoundCommand { get; } = new();
        public ReactiveCommand ToggleVibrationCommand { get; } = new();
        public ReactiveCommand LanguageCommand { get; } = new();
        public ReactiveCommand RestorePurchaseCommand { get; } = new();
        public ReactiveCommand SignCommand { get; } = new();
        public ReactiveCommand ContactSupportCommand { get; } = new();
        public ReactiveCommand AboutCommand { get; } = new();
        public ReactiveCommand DeleteAccountCommand { get; } = new();

        protected override void InternalDispose()
        {
            IsMusicOn.Dispose();
            IsSoundOn.Dispose();
            IsVibrationOn.Dispose();
            IsSignedIn.Dispose();
            Language.Dispose();
            AccountStatusText.Dispose();
            VersionText.Dispose();
            CloseCommand.Dispose();
            ToggleMusicCommand.Dispose();
            ToggleSoundCommand.Dispose();
            ToggleVibrationCommand.Dispose();
            LanguageCommand.Dispose();
            RestorePurchaseCommand.Dispose();
            SignCommand.Dispose();
            ContactSupportCommand.Dispose();
            AboutCommand.Dispose();
            DeleteAccountCommand.Dispose();
        }
    }
}
