using System;
using System.Diagnostics;
using Core.APIGateway.Energy;
using Core.Domain.Commands;
using Core.Domain.Energy;
using Core.Domain.Notifications;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using R3;
using UnityEngine;
using UnityEngine.Assertions;
using VContainer;
using VContainer.Unity;
using VitalRouter;

namespace Core.UseCase.Energy
{
    public class EnergyUseCase : MonoBehaviour
    {
        private EnergyAPIGateway _gateway;
        private readonly ReactiveProperty<bool> _isPause = new();
        private readonly Stopwatch _pauseWatch = new();
        private IDisposable _infiniteDispose;
        private IDisposable _restoreDispose;
        private ICommandPublisher _publisher;
        
        [Inject]
        public void Construct(EnergyAPIGateway energyAPIGateway, ICommandPublisher publisher)
        {
            _gateway = energyAPIGateway;
            _publisher = publisher;
        }

        public void Start()
        {
            Initialize();
        }
        private void Initialize()
        {
            InitializeAsync().Forget();
        }
        private void OnApplicationPause(bool pauseStatus)
        {
            _isPause.Value = pauseStatus;
            if (pauseStatus)
            {
                _pauseWatch.Restart();
            }
            else
            {
                _pauseWatch.Stop();
                ManageEnergyRestoration(_pauseWatch.Elapsed).Forget();
            }
        }
        private async UniTask InitializeAsync()
        {
            var energyModel = await GetEnergyModel();
            var timeGap = DateTime.Now - energyModel.LastUpdateTime;
            await ManageEnergyRestoration(timeGap);
        }
        private async UniTask ManageEnergyRestoration(TimeSpan timeGap)
        {
            var energyModel = await GetEnergyModel();
            if (energyModel.HasInfinite)
            {
                energyModel.InfiniteCountDown.Value -= timeGap;
                if (energyModel.InfiniteCountDown.Value > TimeSpan.Zero)
                {
                    CountDownInfinite(energyModel);
                }
                else
                {
                    energyModel.InfiniteCountDown.Value = TimeSpan.Zero;
                    energyModel.RestoreCountDown.Value = TimeSpan.Zero;
                    energyModel.Energy.Value = GameConfig.MAX_ENERGY;
                    //energyModel.ShowMax.Value = true;
                }
            }
            else
            {
                if (energyModel.IsFull)
                    return;
                if (timeGap < energyModel.RestoreCountDown.Value)
                {
                    energyModel.RestoreCountDown.Value -= timeGap;
                }
                else
                {
                    timeGap -= energyModel.RestoreCountDown.Value;
                    double value = timeGap / GameConfig.EnergyRestoreTimeSpan;
                    int restoredCount = Mathf.FloorToInt((float)value);
                    timeGap -= restoredCount * GameConfig.EnergyRestoreTimeSpan;
                    restoredCount++;
                    energyModel.RestoreCountDown.Value = timeGap;
                    var currentEnergy = energyModel.Energy.Value;
                    energyModel.Energy.Value = Math.Min(GameConfig.MAX_ENERGY, currentEnergy + restoredCount);
                }

                if (!energyModel.IsFull)
                {
                    CountDownRestore(energyModel);
                    ScheduleFullNotification(energyModel);
                }
                /*
                else
                    energyModel.ShowMax.Value = true;
                    */
            }

            await _gateway.Update(energyModel);
        }
        public UniTask<EnergyModel> GetEnergyModel()
        {
            return _gateway.GetModel();
        }
        public async UniTask AddEnergy(EnergyModel energyModel, int amount = 1)
        {
            Assert.IsFalse(amount < 0);
            var currentEnergy = energyModel.Energy.Value;
            energyModel.Energy.Value = Math.Min(GameConfig.MAX_ENERGY, currentEnergy + amount);
            //energyModel.ShowMax.Value = energyModel.IsFull;
            await _gateway.Update(energyModel);
        }
        public async UniTask SpendEnergy(EnergyModel energyModel, int amount = 1)
        {
            Assert.IsFalse(amount < 0);
            Assert.IsFalse(energyModel.Energy.Value < amount, "Energy left must be greater than 0");
            if (energyModel.HasInfinite)
                return;
            var currentEnergy = energyModel.Energy.Value;
            if (currentEnergy == GameConfig.MAX_ENERGY)
                energyModel.RestoreCountDown.Value = GameConfig.EnergyRestoreTimeSpan;
            energyModel.Energy.Value = currentEnergy - amount;
            await _gateway.Update(energyModel);
            CountDownRestore(energyModel);
            ScheduleFullNotification(energyModel);
        }
        public async UniTask AddInfiniteEnergyTime(EnergyModel energyModel, TimeSpan timeToAdd)
        {
            Assert.IsFalse(timeToAdd <= TimeSpan.Zero);
            var current = energyModel.InfiniteCountDown.Value;
            if (current < TimeSpan.Zero)
                current = TimeSpan.Zero;
            energyModel.InfiniteCountDown.Value = timeToAdd.Add(current);
            energyModel.Energy.Value = GameConfig.MAX_ENERGY;
            energyModel.RestoreCountDown.Value = TimeSpan.Zero;
            await _gateway.Update(energyModel);
            CountDownInfinite(energyModel);
            UnScheduleFullNotification();
        }
        private void ScheduleFullNotification(EnergyModel energyModel)
        {
            var fullCycle = Mathf.Max(0, GameConfig.MAX_ENERGY - energyModel.Energy.Value - 1);
            var restoreTimeSpan = energyModel.RestoreCountDown.Value + fullCycle * GameConfig.EnergyRestoreTimeSpan;
            _publisher.PublishAsync(new ScheduleNotificationCommand
            {
                Type = NotificationType.EnergyFull,
                Offset = restoreTimeSpan,
            });
        }   
        private void UnScheduleFullNotification()
        {
            _publisher.PublishAsync(new UnScheduleNotificationCommand
            {
                Type = NotificationType.EnergyFull,
            });
        }
        
        private void CountDownInfinite(EnergyModel energyModel)
        {
            _infiniteDispose?.Dispose();
            _infiniteDispose = Observable.Timer(DateTimeOffset.Now, TimeSpan.FromSeconds(1),
                    UnityTimeProvider.UpdateIgnoreTimeScale)
                .Index()
                .Subscribe(energyModel, OnCountDownInfinite);
        }
        private void CountDownRestore(EnergyModel energyModel)
        {
            _restoreDispose?.Dispose();
            _restoreDispose = Observable.Timer(DateTimeOffset.Now, TimeSpan.FromSeconds(1),
                    UnityTimeProvider.UpdateIgnoreTimeScale)
                .Index()
                .Subscribe(energyModel, OnCountDownRestore);
        }
        private void OnCountDownInfinite(int index, EnergyModel energyModel)
        {
            if (index == 0)
            {
                energyModel.InfiniteCountDown.ForceNotify();
            }

            var timeSpan = energyModel.InfiniteCountDown.Value.Subtract(TimeSpan.FromSeconds(1));
            if (timeSpan < TimeSpan.Zero)
            {
                _infiniteDispose?.Dispose();
                energyModel.InfiniteCountDown.Value = TimeSpan.Zero;
                energyModel.RestoreCountDown.Value = TimeSpan.Zero;
                AddEnergy(energyModel, GameConfig.MAX_ENERGY).Forget();
            }
            else
            {
                energyModel.InfiniteCountDown.Value = timeSpan;
            }
        }
        private void OnCountDownRestore(int index, EnergyModel energyModel)
        {
            if (index == 0)
            {
                energyModel.RestoreCountDown.ForceNotify();
            }

            var timeSpan = energyModel.RestoreCountDown.Value.Subtract(TimeSpan.FromSeconds(1));
            if (timeSpan <= TimeSpan.Zero)
            {
                var currentEnergy = energyModel.Energy.Value;
                currentEnergy = Math.Min(GameConfig.MAX_ENERGY, currentEnergy + GameConfig.RESTORE_ENERGY);
                energyModel.Energy.Value = currentEnergy;
                if (currentEnergy < GameConfig.MAX_ENERGY)
                {
                    energyModel.RestoreCountDown.Value = GameConfig.EnergyRestoreTimeSpan;
                }
                else
                {
                    energyModel.RestoreCountDown.Value = TimeSpan.Zero;
                    //energyModel.ShowMax.Value = true;
                    _restoreDispose?.Dispose();
                }

                //AddEnergy(energyModel, GameConfig.RESTORE_ENERGY).Forget();
                _gateway.Update(energyModel).Forget();
            }
            else
            {
                energyModel.RestoreCountDown.Value = timeSpan;
            }
        }
    }
}