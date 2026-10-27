using System;
using System.Threading;
using Core.Domain.Booster;
using Core.Domain.Commands;
using Core.Domain.Level;
using Core.UseCase.Booster;
using Core.UseCase.Level;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;
using VitalRouter;
using UnityEngine;

namespace Core.Presentation.Gameplay
{
    [Routes]
    public partial class GameplayPresenter : ScreenPresenter<GameplayScreen, GameplayScreenState>
    {
        private readonly int _currentLevel;
        private readonly LevelType _levelType;
        [Inject] private ICommandPublisher _publisher;
        [Inject] private ICommandSubscribable _subscribable;
        [Inject] private BoosterUseCase _boosterUseCase;
        [Inject] private LevelUseCase _levelUseCase;
        [Inject] private IBoosterRepository _boosterRepository;
        public ReactiveProperty<int> SlotOccupied { get; } = new();
        public ReactiveProperty<int> MaxCapacity { get; } = new();

        /// <summary>
        /// Session báo có hoàn tác được hay không (đẩy sang từ <c>PuzzleSession.CanUseUndo</c>).
        /// Dùng ReactiveProperty thay vì Func để UI tự cập nhật theo trạng thái.
        /// </summary>
        public ReactiveProperty<bool> CanUseUndo { get; } = new();
        public ReactiveCommand PauseGameCommand { get; } = new();
        public ReactiveCommand<BoosterType> UseBoosterCommand { get; } = new();

        private DisposableBag _bag;
        private readonly int _capacity;
        private readonly int _maxCapacity;
        private GameplayScreenState _state;
        private BoosterModel _extraSlot;
        private BoosterModel _swap;
        private BoosterModel _undo;
        private Func<bool> _canUseExtraSlot;
        private Func<int> _getGeneration;
        private Func<int, bool> _tryAddExtraSlots;
        private Func<CancellationToken, UniTask<bool>> _tryExecuteUndoAsync;
        private int _generation;
        private bool _pending;

        public GameplayPresenter(GameplayScreen view, int currentLevel, LevelType levelType,
            int capacity, int maxCapacity) : base(view)
        {
            _currentLevel = currentLevel;
            _levelType = levelType;
            _capacity = capacity;
            _maxCapacity = maxCapacity;
            SlotOccupied.Value = capacity;
            MaxCapacity.Value = maxCapacity;
        }

        protected override async UniTask Initialize(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            _state = state;
            state.PauseCommand.Subscribe(x =>
            {
                if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
                view.CancelExtraSlot();
                PauseGameCommand.Execute(x);
            }).AddTo(ref _bag);

            state.CurrentLevel = _currentLevel;
            state.LevelType = _levelType;
            state.MaxCapacity.Value = MaxCapacity.Value;
            state.CurrentCapacity.Value = _capacity;
            SlotOccupied.Subscribe(capacity => state.CurrentCapacity.Value = capacity).AddTo(ref _bag);
            MaxCapacity.Subscribe(maxCapacity => state.MaxCapacity.Value = maxCapacity).AddTo(ref _bag);
            CanUseUndo.Subscribe(canUse => state.Undo.CanUse.Value = canUse).AddTo(ref _bag);
            if (_subscribable != null)
            {
                MapTo(_subscribable);
                View.ShuffleCloseRequested.Subscribe(_ =>
                {
                    if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
                }).AddTo(ref _bag);
            }
            await ConfigureBoosterView(_currentLevel);
        }

        [Route]
        private void On(SwapSelectionCommand command) => View.SetShuffleMaskActive(command.Active);

        public async UniTask MoveOut()
        {
            if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
            View.CancelExtraSlot();
            await View.MoveOut();
        }

        public void BindExtraSlot(Func<bool> canUseExtraSlot, Func<int> getGeneration, Func<int, bool> tryAddExtraSlots)
        {
            _canUseExtraSlot = canUseExtraSlot;
            _getGeneration = getGeneration;
            _tryAddExtraSlots = tryAddExtraSlots;
        }

        /// <summary>
        /// Chỉ nối phần hành động (thực thi undo). Trạng thái "có dùng được không"
        /// đi qua <see cref="CanUseUndo"/> (ReactiveProperty), không dùng Func.
        /// </summary>
        public void BindUndo(Func<CancellationToken, UniTask<bool>> tryExecuteUndoAsync)
        {
            _tryExecuteUndoAsync = tryExecuteUndoAsync;
        }

        public void StopExtraSlot()
        {
            if (View != null) View.CancelExtraSlot();
        }

        private async UniTask ConfigureBoosterView(int currentLevel)
        {
            var boosterDatabase = await _boosterRepository.GetAsync();
            _undo = await _boosterUseCase.GetBooster(BoosterType.Undo);
            var undoData = boosterDatabase.GetByType(BoosterType.Undo);
            _state.Undo.Data = undoData;
            _state.Undo.BoosterType = BoosterType.Undo;
            _state.Undo.IsUnlocked.Value = currentLevel >= undoData.LevelUnlock;
            _undo.Value.Subscribe(amount =>
            {
                _state.Undo.Amount.Value = amount;
            }).AddTo(ref _bag);
            _state.Undo.LevelUnlock.Value = undoData.LevelUnlock;
            CanUseUndo.SubscribeToReactiveProperty(_state.Undo.CanUse).AddTo(ref _bag);
            _state.Undo.UseCommand.Subscribe(_ => UseUndoAsync().Forget()).AddTo(ref _bag);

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
            _state.ExtraSlot.LevelUnlock.Value = data.LevelUnlock;
            _state.ExtraSlot.UseCommand.Subscribe(_ => UseExtraSlot().Forget()).AddTo(ref _bag);

            _swap = await _boosterUseCase.GetBooster(BoosterType.Swap);
            var swapData = boosterDatabase.GetByType(BoosterType.Swap);
            _state.Swap.Data = swapData;
            _state.Swap.BoosterType = BoosterType.Swap;
            _state.Swap.IsUnlocked.Value = currentLevel >= swapData.LevelUnlock;
            _swap.Value.Subscribe(amount =>
            {
                _state.Swap.Amount.Value = amount;
            }).AddTo(ref _bag);
            _state.Swap.LevelUnlock.Value = swapData.LevelUnlock;
            _state.Swap.UseCommand.Subscribe(_ =>
            {
                if (_state.Swap.IsBusy.Value || !_state.Swap.IsUnlocked.Value || _swap.Value.Value <= 0) return;
                if (_publisher != null) _publisher.Publish(new ToggleBoosterCommand { Type = BoosterType.Swap });
            }).AddTo(ref _bag);
        }

        private async UniTaskVoid UseUndoAsync()
        {
            if (_state.Undo.IsBusy.Value || !_state.Undo.IsUnlocked.Value || _undo.Value.Value <= 0)
                return;
            // Trạng thái lấy từ ReactiveProperty do session đẩy sang (không còn Func).
            if (!CanUseUndo.Value || _tryExecuteUndoAsync == null)
                return;

            _state.Undo.IsBusy.Value = true;
            try
            {
                bool success = await _tryExecuteUndoAsync(View.GetCancellationTokenOnDestroy());
                if (success)
                {
                    await _boosterUseCase.Spend(_undo, "Gameplay.Undo");
                    UseBoosterCommand.Execute(BoosterType.Undo);
                }
            }
            finally
            {
                if (!IsDisposed)
                    _state.Undo.IsBusy.Value = false;
            }
        }

        private async UniTask UseExtraSlot()
        {
            if (_canUseExtraSlot == null || !_canUseExtraSlot() ||
                _state.ExtraSlot.IsBusy.Value || !_state.ExtraSlot.IsUnlocked.Value ||
                _extraSlot.Value.Value <= 0 || !View.CanPlayExtraSlot) return;
            _state.ExtraSlot.IsBusy.Value = true;
            _generation = _getGeneration?.Invoke() ?? 0;
            _pending = true;
            try
            {
                await _boosterUseCase.Spend(_extraSlot, "Gameplay.ExtraSlot");
                UseBoosterCommand.Execute(BoosterType.ExtraSlot);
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
            if (_tryAddExtraSlots == null || !_tryAddExtraSlots(_generation))
            {
                View.CancelExtraSlot();
                return;
            }
            _pending = false;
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

        protected override UniTask WillPopExit(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
            view.CancelExtraSlot();
            return UniTask.CompletedTask;
        }

        protected override UniTask WillPushExit(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
            view.CancelExtraSlot();
            return UniTask.CompletedTask;
        }

        protected override void Dispose(GameplayScreenState state, GameplayScreen view)
        {
            if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
            _canUseExtraSlot = null;
            _getGeneration = null;
            _tryAddExtraSlots = null;
            _tryExecuteUndoAsync = null;
            _bag.Dispose();
            if (_subscribable != null) UnmapRoutes();
        }

        protected override UniTask Cleanup(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            UnmapRoutes();
            return UniTask.CompletedTask;
        }

        public override void Dispose()
        {
            if (IsDisposed) return;
            if (_publisher != null) _publisher.Publish(new CancelBoosterCommand { Type = BoosterType.Swap });
            if (View != null) View.CancelExtraSlot();
            base.Dispose();
        }
    }
}
