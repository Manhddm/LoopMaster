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
        [JsonProperty] public BoxType BoxType;

        [JsonProperty] public int PathIndex;

        [JsonProperty] public int PathIndexV2;

        [JsonProperty] public Vector3 Position;

        [JsonProperty] public Vector3 Rotation;

        [JsonProperty] public List<CubeData> Cubes;

        [JsonProperty] public List<List<int>> LinkedCubes;

        [JsonProperty] public int LockColor;

        [JsonProperty] public int IsEnterOnly;

        [JsonProperty] public int NumLock;

        [JsonProperty] public int LimitedColor;

        [JsonProperty] public int IsAdjacentLocked;

        [JsonProperty] public List<int> MultiColorLock;
    }

    public enum BoxType
    {
        Normal = 0,
        Single = 1,
        Long = 2
    }
}
