using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace LoopMaster.Scripts.Level
{
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "LoopMaster/Level Database")]
    public class LevelDatabase : ScriptableObject
    {
        [SerializeField] private AssetReference[] levelReferences;
        public string GetLevel(int index)
        {
            //ToDO: 
            return null;
        }
    }
}