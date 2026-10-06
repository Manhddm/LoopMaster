using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Scripts;
using LoopMaster.Scripts.Map;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LoopMaster.Core.Data
{
    [Serializable]
    [JsonObject(MemberSerialization.OptIn)]
    public class LevelGameData
    {
        public const int LegacyVersion = 4;
        public const int Version2 = 2;
        public const int Version3 = 3;
        public const int Version4 = 4;
        public const int Version5 = 5;
        public const int Version6 = 6;
        public const int Version7 = 7;
        public const int Version8 = 8;
        public const int Version9 = 9;
        public const int Version10 = 10;
        public const int Version11 = 11;
        public const int Version12 = 12;
        
        [JsonProperty("v")] public int Version;
        [JsonProperty("h")] public int HardLevel;
        [JsonProperty("s")] public float Size;
        [JsonProperty("l")] public int PathLength;
        [JsonProperty("ps")] public float PathSectionDistance;
        [JsonProperty("b")] public List<BoxData> Boxes;
        [JsonProperty("p")] public List<GamePath> Paths;
        [JsonProperty("m")] public List<MapComponent> MapData;
        [JsonProperty("g")] public List<GroupData> Groups;
        [JsonProperty("c")] public List<RollingCoverData> Covers;
        [JsonProperty("sd")] public List<SurpriseData> SurpriseDatas;
        [JsonIgnore] public int MainLevel;
        [JsonIgnore] public int InnerIndex;

        public static LevelGameData Parse(string json)
        {
            var level = JsonConvert.DeserializeObject<LevelGameData>(json, JsonSettings.Default);
            if (level == null || level.Boxes == null || level.Boxes.Count == 0)
                throw new FormatException("Level has no boxes.");
            return level;
        }
        public static Vector3 ToVector3(float[] value) => new Vector3(value[0], value[1], value[2]);
    }

    // Preserve group payloads until their gameplay schema is implemented.
    [Serializable]
    public sealed class GroupData
    {
        [JsonExtensionData] public IDictionary<string, JToken> Data;
    }
}
