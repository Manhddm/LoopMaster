using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LoopMaster.Development.Scripts.UI.Gameplay
{
    public class GameplayScreen : Screen<GameplayScreenState>
    {
        [SerializeField] private TMP_Text textCurrentLevel;
        [SerializeField] private TMP_Text textCapacity;
        // [SerializeField] private Image progressBar;
        
        private DisposableBag _bag;
        private int _maxCapacity;
        public override UniTask InitializeState(GameplayScreenState state, Memory<object> args)
        {
            textCurrentLevel.text = $"{state.CurrentLevel}";
            _maxCapacity = state.MaxCapacity;
            state.CurrentCapacity.Subscribe(UpdateCapacity).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        private void UpdateCapacity(int capacity)
        {
            textCapacity.text = $"{capacity}/{_maxCapacity}";
            // progressBar.fillAmount = capacity / (float) _maxCapacity;
        }
        protected override void OnDestroy()
        {
            _bag.Dispose();
            // _isDisposed = true;
        }
    }
}