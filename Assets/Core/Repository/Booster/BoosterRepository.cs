using Core.Domain.Booster;
using Core.Repository.Shared;

namespace Core.Repository.Booster
{
    public class BoosterRepository : BaseRepository<BoosterType, BoosterMetadata, IBoosterDatabase>, IBoosterRepository
    {
        public override string AddressPath => "BoosterDatabase";
    }
}