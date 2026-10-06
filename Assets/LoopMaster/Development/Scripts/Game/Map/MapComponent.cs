using System;
using Newtonsoft.Json;
using UnityEngine;

namespace LoopMaster.Scripts.Map
{
    [Serializable]
    [JsonObject(MemberSerialization.OptIn)]
    public class MapComponent
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("p")] public Vector3 Position;
        [JsonProperty("r")] public Vector3 Rotation;
        [JsonProperty("s")] public Vector3 Scale;

        public MapComponent()
        {
        }

        public MapComponent(string name, Vector3 position, Vector3 rotation, Vector3 scale)
        {
            Name = name;
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }
    }
}
