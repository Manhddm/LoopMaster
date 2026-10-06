using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Cube;
using Newtonsoft.Json;

namespace LoopMaster.Scripts.Map
{
    public class SurpriseData
    {
        [JsonProperty("s")]
        public int SurpriseType;
        [JsonProperty("c")]
        public List<CubeData> NormalCubes;

        public SurpriseData()
        {
            NormalCubes = new List<CubeData>();
        }

        public SurpriseData(int surpriseType, List<CubeData> types)
        {
            SurpriseType = surpriseType;
            NormalCubes = types;
        }
    }
}