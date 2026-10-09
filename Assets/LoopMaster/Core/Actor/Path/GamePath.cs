using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace LoopMaster.Core.Actor.Path
{
    public class GamePath
    {
        [JsonProperty]
        public int IsCircle;

        [JsonProperty]
        public List<ControlPoint> ControlPoints;
    }

    public class ControlPoint
    {
        [JsonProperty]
        public Vector3 Position;

        [JsonProperty]
        public Vector3 InTangent;

        [JsonProperty]
        public Vector3 OutTangent;
    }
}