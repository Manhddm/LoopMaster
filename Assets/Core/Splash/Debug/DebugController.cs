using System.Collections.Generic;
using System.Threading;
using Core.Domain.Booster;
using Core.Presentation.Gameplay;
using Core.UseCase.Booster;
using Core.UseCase.Level;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Core.Splash.Debug
{
    public class DebugController : MonoBehaviour
    {
        [Header("Debug Panel")]
        [SerializeField] private RectTransform debugPanel;
        [SerializeField] private Button toggleButton;
        [SerializeField] private GameObject counterObject;

        [Header("Level")]
        [SerializeField] private InputField levelInput;
        [SerializeField] private Button setLevelButton;

        [Header("Gold (Tạm thời bỏ qua)")]
        [SerializeField] private InputField goldInput;
        [SerializeField] private Button setGoldButton;

        [Header("Booster")]
        [SerializeField] private TMP_Dropdown boosterDropdown;
        [SerializeField] private InputField boosterAmountInput;
        [SerializeField] private Button setBoosterButton;

        [Header("MAX Mediation")]
        [SerializeField] private Button showMediationDebuggerButton;

        [Header("UI Toggle")]
        [SerializeField] private Button hideUIButton;
        [SerializeField] private CanvasGroup canvasGroup;

        [Inject] private LevelUseCase _levelUseCase;
        [Inject] private BoosterUseCase _boosterUseCase;

        private static readonly List<string> BoosterOptions = new()
        {
            nameof(BoosterType.Undo),
            nameof(BoosterType.Swap),
            nameof(BoosterType.ExtraSlot)
        };

        private bool _uiVisible = true;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            if (counterObject != null)
            {
                DontDestroyOnLoad(counterObject);
            }

            SetupBoosterDropdown();
            ToggleDebugPanel();
        }

        private void OnEnable()
        {
            if (toggleButton != null)
                toggleButton.onClick.AddListener(OnToggleButtonClicked);

            if (setLevelButton != null)
                setLevelButton.onClick.AddListener(OnSetLevelClicked);

            if (setBoosterButton != null)
                setBoosterButton.onClick.AddListener(OnAddBoosterClicked);

            if (hideUIButton != null)
                hideUIButton.onClick.AddListener(OnHideUIClicked);
        }

        private void OnDisable()
        {
            if (toggleButton != null)
                toggleButton.onClick.RemoveListener(OnToggleButtonClicked);

            if (setLevelButton != null)
                setLevelButton.onClick.RemoveListener(OnSetLevelClicked);

            if (setBoosterButton != null)
                setBoosterButton.onClick.RemoveListener(OnAddBoosterClicked);

            if (hideUIButton != null)
                hideUIButton.onClick.RemoveListener(OnHideUIClicked);
        }

        private void SetupBoosterDropdown()
        {
            if (boosterDropdown == null) return;

            boosterDropdown.ClearOptions();
            boosterDropdown.AddOptions(BoosterOptions);
        }

        private void OnToggleButtonClicked()
        {
            ToggleDebugPanel();
        }

        private void ToggleDebugPanel()
        {
            if (debugPanel == null) return;

            bool isOn = !debugPanel.gameObject.activeSelf;
            debugPanel.gameObject.SetActive(isOn);

            if (counterObject != null)
            {
                counterObject.SetActive(isOn);
            }
        }

        private void OnHideUIClicked()
        {
            _uiVisible = !_uiVisible;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = _uiVisible ? 1f : 0f;
            }

            // Tìm tất cả GameplayScreen đang active trong scene (thay thế FindObjectsOfType đã Obsolete)
            GameplayScreen[] gameplayScreens = FindObjectsByType<GameplayScreen>(FindObjectsSortMode.None);
            foreach (GameplayScreen screen in gameplayScreens)
            {
                if (screen == null) continue;

                foreach (Transform child in screen.transform)
                {
                    // Giữ lại các object hiệu ứng hoặc background nếu cần
                    if (child.name == "BG" || child.name == "HightLightPanel" || child.name == "ExtraSlotEffect")
                        continue;

                    child.gameObject.SetActive(_uiVisible);
                }
            }
        }

        private void OnSetLevelClicked()
        {
            SetLevelAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void OnAddBoosterClicked()
        {
            AddBoosterAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid SetLevelAsync(CancellationToken cancellationToken)
        {
            if (_levelUseCase == null)
            {
                UnityEngine.Debug.LogWarning("[DebugController] LevelUseCase chưa được inject.");
                return;
            }

            if (levelInput == null || !int.TryParse(levelInput.text, out int level) || level < 1)
            {
                UnityEngine.Debug.LogWarning("[DebugController] Giá trị Level không hợp lệ.");
                return;
            }

            var model = await _levelUseCase.GetModel().AttachExternalCancellation(cancellationToken);
            if (cancellationToken.IsCancellationRequested) return;

            model.CurrentLevel.Value = level;
            await _levelUseCase.Update(model).AttachExternalCancellation(cancellationToken);
        }

        private async UniTaskVoid AddBoosterAsync(CancellationToken cancellationToken)
        {
            if (_boosterUseCase == null)
            {
                UnityEngine.Debug.LogWarning("[DebugController] BoosterUseCase chưa được inject.");
                return;
            }

            if (boosterDropdown == null) return;

            // BoosterType: Unknown = 0, Undo = 1, Swap = 2, ExtraSlot = 3
            var boosterType = (BoosterType)(boosterDropdown.value + 1);
            int amount = (boosterAmountInput != null && int.TryParse(boosterAmountInput.text, out int value) && value > 0)
                ? value
                : 1;

            var model = await _boosterUseCase.GetBooster(boosterType).AttachExternalCancellation(cancellationToken);
            if (cancellationToken.IsCancellationRequested) return;

            await _boosterUseCase.Earn(model, amount, "debug_panel").AttachExternalCancellation(cancellationToken);
        }
    }
}