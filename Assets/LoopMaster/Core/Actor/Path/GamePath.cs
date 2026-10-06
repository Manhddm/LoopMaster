using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace LoopMaster.Core.Actor.Path
{
    public class GamePath
    {
        [JsonProperty("c")]
        public int IsCircle;

        [JsonProperty("p")]
        public List<ControlPoint> ControlPoints;
    }

    public class ControlPoint
    {
        [JsonProperty("p")]
        public Vector3 Position;

        [JsonProperty("i")]
        public Vector3 InTangent;

        [JsonProperty("o")]
        public Vector3 OutTangent;
    }
}