using Core.APIGateway.Level;
using Cysharp.Threading.Tasks;

namespace Core.UseCase.Level
{
    public class LevelUseCase
    {
        private LevelAPIGateway _levelAPIGateway;
        public LevelUseCase(LevelAPIGateway levelAPIGateway)
        {
            _levelAPIGateway = levelAPIGateway;
        }
        public UniTask<LevelModel> GetModel()
        {
            return _levelAPIGateway.GetModel();
        }

        public UniTask IncreaseLevel(LevelModel levelModel)
        {
            levelModel.CurrentLevel.Value++;
            _levelAPIGateway.UpdateModel(levelModel);
            return UniTask.CompletedTask;
        }
        public UniTask Update(LevelModel levelModel)
        {
            _levelAPIGateway.UpdateModel(levelModel);
            return UniTask.CompletedTask;
        }
    }
}