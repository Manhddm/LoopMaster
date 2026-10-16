using System;
using Core.Domain.Booster;
using Core.UseCase.Booster;
using Core.UseCase.Level;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;
using VitalRouter;
using UnityEngine;

namespace Core.Presentation.Gameplay
{
    public class GameplayPresenter : ScreenPresenter<GameplayScreen, GameplayScreenState>
    {
        private readonly int _currentLevel;
        private readonly LevelType _levelType;
        [Inject] private ICommandPublisher _publisher;
        [Inject] private ICommandSubscribable _subscribable;
        [Inject] private BoosterUseCase _boosterUseCase;
        [Inject] private LevelUseCase _levelUseCase;
        [Inject] private IBoosterRepository _boosterRepository;
        public ReactiveProperty<int> RoadOccupied { get; } = new();
        public ReactiveCommand PauseGameCommand { get; } = new();
        public ReactiveCommand<BoosterType> UseBoosterCommand { get; } = new();
        
        
        
        private DisposableBag _bag;
        private readonly int _capacity;
        private readonly int _maxCapacity;
        private GameplayScreenState _state;
        private PuzzleSession _session;
        private BoosterModel _extraSlot;
        private int _generation;
        private bool _pending;
        
        
        
        public GameplayPresenter(GameplayScreen view, int currentLevel, LevelType levelType,
        int capacity, int maxCapacity) : base(view)
        {
            _currentLevel = currentLevel;
            _levelType = levelType;
            _capacity = capacity;
            _maxCapacity = maxCapacity;
        }

        protected override async UniTask Initialize(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            _state = state;
            state.PauseCommand.Subscribe(x =>
            {
                view.CancelExtraSlot();
                PauseGameCommand.Execute(x);
            }).AddTo(ref _bag);
            
            
            state.CurrentLevel = _currentLevel;
            state.LevelType = _levelType;
            state.MaxCapacity.Value = _session != null ? _session.RoadCapacity : _maxCapacity;
            state.CurrentCapacity.Value = _capacity;
            RoadOccupied.Subscribe(capacity => state.CurrentCapacity.Value = capacity).AddTo(ref _bag);
            await ConfigureBoosterView(_currentLevel);
        }

        public async UniTask MoveOut()
        {
            View.CancelExtraSlot();
            await View.MoveOut();
        }

        private async UniTask ConfigureBoosterView(int currentLevel)
        {
            var boosterDatabase = await _boosterRepository.GetAsync();
            _extraSlot = await _boosterUseCase.GetBooster(BoosterType.ExtraSlot);
            var data = boosterDatabase.GetByType(BoosterType.ExtraSlot);
            _state.ExtraSlot.Data = data;
            _state.ExtraSlot.BoosterType = BoosterType.ExtraSlot;
            _state.ExtraSlot.IsUnlocked.Value = currentLevel >= data.LevelUnlock;
            _extraSlot.Value.Subscribe(amount =>
            {
                // Inventory changes immediately; the visual badge changes at 0.13s.
                if (!_pending) _state.ExtraSlot.Amount.Value = amount;
            }).AddTo(ref _bag);
            _state.ExtraSlot.UseCommand.Subscribe(_ => UseExtraSlot().Forget(Debug.LogException)).AddTo(ref _bag);
        }

        public void BindSession(PuzzleSession session)
        {
            if (_session != null) _session.StateChanged -= OnSessionStateChanged;
            _session = session;
            _session.StateChanged += OnSessionStateChanged;
            // ShowCampaignScreen may return from onLoaded, before the screen lifecycle initializes state.
            if (_state != null) _state.MaxCapacity.Value = session.RoadCapacity;
        }

        private async UniTask UseExtraSlot()
        {
            if (_session == null || _session.State != PuzzleState.Playing || _session.IsPaused ||
                _state.ExtraSlot.IsBusy.Value || !_state.ExtraSlot.IsUnlocked.Value ||
                _extraSlot.Value.Value <= 0 || !View.CanPlayExtraSlot) return;
            _state.ExtraSlot.IsBusy.Value = true;
            _generation = _session.Generation;
            _pending = true;
            try
            {
                await _boosterUseCase.Spend(_extraSlot, "Gameplay.ExtraSlot");
                if (!View.PlayExtraSlot(RefreshBadge, ApplyExtraSlot, FinishExtraSlot, CancelExtraSlot))
                    CancelExtraSlot();
            }
            catch
            {
                CancelExtraSlot();
                throw;
            }
        }

        private void RefreshBadge() => _state.ExtraSlot.Amount.Value = _extraSlot.Value.Value;

        private void ApplyExtraSlot()
        {
            if (!_pending) return;
            if (!_session.TryAddExtraSlots(_generation))
            {
                View.CancelExtraSlot();
                return;
            }
            _pending = false;
            _state.MaxCapacity.Value = _session.RoadCapacity;
        }

        private void FinishExtraSlot()
        {
            _state.ExtraSlot.IsBusy.Value = false;
            RefreshBadge();
        }

        private void CancelExtraSlot()
        {
            // An interrupted flight must not consume a booster without granting its benefit.
            if (_pending)
            {
                _pending = false;
                _boosterUseCase.Earn(_extraSlot, 1, "Gameplay.ExtraSlot.Cancelled").Forget(Debug.LogException);
            }
            FinishExtraSlot();
        }

        private void OnSessionStateChanged(PuzzleState state)
        {
            if (state != PuzzleState.Playing) View.CancelExtraSlot();
        }

        protected override UniTask WillPopExit(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            view.CancelExtraSlot();
            return UniTask.CompletedTask;
        }

        protected override UniTask WillPushExit(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            view.CancelExtraSlot();
            return UniTask.CompletedTask;
        }

        protected override void Dispose(GameplayScreenState state, GameplayScreen view)
        {
            if (_session != null) _session.StateChanged -= OnSessionStateChanged;
            _bag.Dispose();
        }

        public override void Dispose()
        {
            if (IsDisposed) return;
            if (View != null) View.CancelExtraSlot();
            base.Dispose();
        }
    }
}
