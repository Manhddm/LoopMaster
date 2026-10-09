using System;
using Newtonsoft.Json;
using UnityEngine;

namespace LoopMaster.Scripts.Map
{
    [Serializable]
    [JsonObject(MemberSerialization.OptIn)]
    public class MapComponent
    {
        [JsonProperty] public string Name;
        [JsonProperty] public Vector3 Position;
        [JsonProperty] public Vector3 Rotation;
        [JsonProperty] public Vector3 Scale;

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
