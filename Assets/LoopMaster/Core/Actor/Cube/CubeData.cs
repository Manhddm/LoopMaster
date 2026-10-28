using Newtonsoft.Json;

namespace LoopMaster.Core.Actor.Cube
{
    public class CubeData
    {
        [JsonProperty]
        public int Type;
        [JsonProperty] public int IsSecret;

        [JsonProperty] public int GroupKeyId;

        [JsonProperty] public int NumLock;

        [JsonProperty] public int IsFixed;

        public const int LongBoxColorOffset = 100;

        public const int LongBoxColorRange = 100;

        public const int LongBoxMaxColorType = 5;

        public const int SurpriseColorOffset = 200;

        public const int SurpriseColorRange = 100;
    }
}