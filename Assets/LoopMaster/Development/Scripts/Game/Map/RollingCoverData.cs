using System.Collections.Generic;
using Newtonsoft.Json;

namespace LoopMaster.Scripts.Map
{
    public class RollingCoverData
    {
        [JsonProperty("b")]
        public List<int> BoxIndexes;
        public RollingCoverData()
        {
            BoxIndexes = new List<int>();
        }

        public RollingCoverData(List<int> boxIndexes)
        {
            BoxIndexes = boxIndexes;
        }
    }
}