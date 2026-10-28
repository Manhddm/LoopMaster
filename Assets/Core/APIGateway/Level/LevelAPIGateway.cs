using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;

namespace Core.APIGateway.Level
{
    public class LevelAPIGateway 
    {
        private LevelModel _levelModel;
        public UniTask<LevelModel> GetModel()
        {
            _levelModel ??= LoadFromPlayerPref();
            return UniTask.FromResult(_levelModel);
        }
        public void UpdateModel(LevelModel levelModel)
        {
            SaveToPlayerPref(levelModel);
        }
        private LevelModel LoadFromPlayerPref()
        {
            var currentLevel = PlayerPrefs.GetInt("Game_Level", 1);
            return new LevelModel(currentLevel);
        }

        private void SaveToPlayerPref(LevelModel levelModel)
        {
            PlayerPrefs.SetInt("Game_Level", levelModel.CurrentLevel.Value);
            PlayerPrefs.Save();
        }
    }
    

    public class LevelModel
    {
        public ReactiveProperty<int> CurrentLevel { get; }
        public LevelModel(int currentLevel)
        {
            CurrentLevel = new ReactiveProperty<int>(currentLevel);
        }
    }
}