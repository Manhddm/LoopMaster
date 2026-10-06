using Newtonsoft.Json;

namespace LoopMaster.Core.Actor.Cube
{
    public class CubeData
    {
        [JsonProperty("t")]
        public int Type;
        [JsonProperty("s")] public int IsSecret;

        [JsonProperty("k")] public int GroupKeyId;

        [JsonProperty("l")] public int NumLock;

        [JsonProperty("f")] public int IsFixed;

        public const int LongBoxColorOffset = 100;

        public const int LongBoxColorRange = 100;

        public const int LongBoxMaxColorType = 5;

        public const int SurpriseColorOffset = 200;

        public const int SurpriseColorRange = 100;
    }
}