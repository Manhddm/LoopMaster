using System.Collections.Generic;
using Core.Domain.Booster;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Core.APIGateway.Booster
{
    public class BoosterAPIGateway
    {
        private Dictionary<BoosterType, BoosterModel> _boosterModelDict = new Dictionary<BoosterType, BoosterModel>();

        protected BoosterModel LoadFromPlayerPref(BoosterType key, int defaultValue = 1)
        {
            return new BoosterModel(key, PlayerPrefs.GetInt($"Booster_{key}", defaultValue));
        }

        protected void SaveToPlayerPref(BoosterModel model)
        {
            PlayerPrefs.SetInt($"Booster_{model.BoosterType}", model.Value.Value);
        }

        public UniTask Update(BoosterModel model)
        {
            SaveToPlayerPref(model);
            return UniTask.CompletedTask;
        }

        public UniTask<BoosterModel> GetModel(BoosterType key, int defaultValue = 0)
        {
            if (!_boosterModelDict.TryGetValue(key, out BoosterModel model))
            {
                model = new BoosterModel(key, PlayerPrefs.GetInt($"Booster_{key}", defaultValue));
                _boosterModelDict.Add(key, model);
            }
            return UniTask.FromResult(model);
        }
    }
}