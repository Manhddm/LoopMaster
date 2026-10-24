using System;
using Core.Domain.Energy;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using UnityEngine;

namespace Core.APIGateway.Energy
{
    public class EnergyAPIGateway
    {
        public DateTime LastUpdateTime
        {
            get => PlayerPrefs.HasKey($"LastUpdateTime")
                ? DateTime.FromBinary(Convert.ToInt64(PlayerPrefs.GetString($"LastUpdateTime")))
                : DateTime.Now;
            set => PlayerPrefs.SetString($"LastUpdateTime", value.ToBinary().ToString());
        }
        public int SavedEnergy
        {
            get => PlayerPrefs.GetInt($"Energy", GameConfig.MAX_ENERGY);
            set => PlayerPrefs.SetInt($"Energy", value < GameConfig.MAX_ENERGY ? value : GameConfig.MAX_ENERGY);
        }
        public TimeSpan InfiniteCountDown
        {
            get => TimeSpan.FromSeconds(PlayerPrefs.GetInt($"InfiniteCountDown", 1000));
            set => PlayerPrefs.SetInt("InfiniteCountDown", (int)value.TotalSeconds);
        }
        public TimeSpan RestoreCountDown
        {
            get => TimeSpan.FromSeconds(PlayerPrefs.GetInt($"RestoreCountDown", 0));
            set => PlayerPrefs.SetInt("RestoreCountDown", (int)value.TotalSeconds);
        }
        private EnergyModel _energyModel;
        public UniTask<EnergyModel> GetModel()
        {
            _energyModel ??= LoadFromPlayerPref();
            return UniTask.FromResult(_energyModel);
        }

        public UniTask Update(EnergyModel model)
        {
            SaveToPlayerPref(model);
            return UniTask.CompletedTask;
        }

        private EnergyModel LoadFromPlayerPref()
        {
            var energyModel = new EnergyModel
            {
                Energy = { Value = SavedEnergy },
                InfiniteCountDown = { Value = InfiniteCountDown },
                RestoreCountDown = { Value = RestoreCountDown },
                LastUpdateTime = LastUpdateTime
            };
            /*
            var energyModel = new EnergyModel
            {
                Energy = { Value = 4 },
                InfiniteCountDown = { Value = TimeSpan.Zero },
                RestoreCountDown = { Value = TimeSpan.FromSeconds(3) },
                LastUpdateTime = DateTime.Now
            };
            */
            return energyModel;
        }

        private void SaveToPlayerPref(EnergyModel model)
        {
            SavedEnergy = model.Energy.Value;
            LastUpdateTime = DateTime.Now;
            InfiniteCountDown = model.InfiniteCountDown.Value;
            RestoreCountDown = model.RestoreCountDown.Value;
        }
    }
}