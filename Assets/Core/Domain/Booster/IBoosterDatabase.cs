using System.Collections.Generic;
using Core.Domain.Shared;

namespace Core.Domain.Booster
{
    public interface IBoosterDatabase : IMasterDatabase<BoosterType, BoosterMetadata>
    {
        public IEnumerable<BoosterMetadata> GetBoosters();
    }
}