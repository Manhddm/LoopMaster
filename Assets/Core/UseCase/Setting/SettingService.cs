using System;
using R3;
using UnityEngine;

namespace Core.UseCase.Setting
{
    /// <summary>
    /// Đọc/ghi cài đặt người chơi vào PlayerPrefs và phát thay đổi qua R3.
    /// Ghi ngay khi giá trị đổi để thoát game đột ngột vẫn giữ được lựa chọn.
    /// </summary>
    public interface ISettingService
    {
        ReactiveProperty<bool> IsMusicOn { get; }
        ReactiveProperty<bool> IsSoundOn { get; }
        ReactiveProperty<bool> IsVibrationOn { get; }
        ReactiveProperty<string> CurrentLanguage { get; }
        ReactiveProperty<bool> IsSignedIn { get; }
    }

    public sealed class SettingService : ISettingService, IDisposable
    {
        private const string MusicKey = "Setting_Music";
        private const string SoundKey = "Setting_Sound";
        private const string VibrationKey = "Setting_Vibration";
        private const string LanguageKey = "Setting_Language";
        private const string SignedInKey = "Setting_SignedIn";
        public const string DefaultLanguage = "en";

        private readonly DisposableBag _bag;

        public ReactiveProperty<bool> IsMusicOn { get; }
        public ReactiveProperty<bool> IsSoundOn { get; }
        public ReactiveProperty<bool> IsVibrationOn { get; }
        public ReactiveProperty<string> CurrentLanguage { get; }
        public ReactiveProperty<bool> IsSignedIn { get; }

        public SettingService()
        {
            IsMusicOn = new ReactiveProperty<bool>(PlayerPrefs.GetInt(MusicKey, 1) != 0);
            IsSoundOn = new ReactiveProperty<bool>(PlayerPrefs.GetInt(SoundKey, 1) != 0);
            IsVibrationOn = new ReactiveProperty<bool>(PlayerPrefs.GetInt(VibrationKey, 1) != 0);
            var language = PlayerPrefs.GetString(LanguageKey, DefaultLanguage);
            CurrentLanguage = new ReactiveProperty<string>(string.IsNullOrEmpty(language) ? DefaultLanguage : language);
            IsSignedIn = new ReactiveProperty<bool>(PlayerPrefs.GetInt(SignedInKey, 0) != 0);

            IsMusicOn.Subscribe(value => Save(MusicKey, value ? 1 : 0)).AddTo(ref _bag);
            IsSoundOn.Subscribe(value => Save(SoundKey, value ? 1 : 0)).AddTo(ref _bag);
            IsVibrationOn.Subscribe(value => Save(VibrationKey, value ? 1 : 0)).AddTo(ref _bag);
            CurrentLanguage.Subscribe(value => Save(LanguageKey, value)).AddTo(ref _bag);
            IsSignedIn.Subscribe(value => Save(SignedInKey, value ? 1 : 0)).AddTo(ref _bag);
        }

        // ponytail: chưa có AudioManager/Haptic trong project; khi thêm, áp dụng tại đây
        // (AudioMixer SetFloat cho music/sfx, Handheld.Vibrate cho haptic).
        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        private static void Save(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public void Dispose() => _bag.Dispose();
    }
}
