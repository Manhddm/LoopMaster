using UnityEngine;

namespace Core.Domain.Booster
{
    [System.Serializable]
    public class BoosterMetadata
    {
        public BoosterType BoosterType;
        public int LevelUnlock;
        public Sprite Icon;
        // public Sprite imageName;
        public string Name;
        public string Description;
    }
}