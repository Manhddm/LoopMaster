using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Cube;
using Newtonsoft.Json;
using UnityEngine;

namespace LoopMaster.Core.Actor.Box
{
    [Serializable]
    [JsonObject(MemberSerialization.OptIn)]
    public class BoxData
    {
        [JsonProperty("t")] public BoxType BoxType;

        [JsonProperty("i")] public int PathIndex;

        [JsonProperty("iv2")] public int PathIndexV2;

        [JsonProperty("p")] public Vector3 Position;

        [JsonProperty("r")] public Vector3 Rotation;

        [JsonProperty("c")] public List<CubeData> Cubes;

        [JsonProperty("lci")] public List<List<int>> LinkedCubes;

        [JsonProperty("l")] public int LockColor;

        [JsonProperty("e")] public int IsEnterOnly;

        [JsonProperty("n")] public int NumLock;

        [JsonProperty("lc")] public int LimitedColor;

        [JsonProperty("al")] public int IsAdjacentLocked;

        [JsonProperty("mc")] public List<int> MultiColorLock;
    }

    public enum BoxType
    {
        Normal = 0,
        Single = 1,
        Long = 2
    }
}
