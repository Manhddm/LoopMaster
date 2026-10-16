using System.Collections.Generic;
using Core.Domain.Booster;
using Core.Domain.Shared;
using UnityEngine;

namespace Core.Repository.Booster
{
    [CreateAssetMenu(fileName = "BoosterDatabase", menuName = "Database/BoosterDatabase")]
    public class BoosterDatabase : BaseDatabase<BoosterType, BoosterMetadata>, IBoosterDatabase
    {
        public IEnumerable<BoosterMetadata> GetBoosters()
        {
            foreach (var boosterMetadata in Datas.Values)
            {
                yield return boosterMetadata;
            }
        }
    }
}