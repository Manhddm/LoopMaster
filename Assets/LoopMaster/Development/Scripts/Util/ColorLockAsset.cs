using System;
using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;
namespace LoopMaster.Development.Scripts.Util
{
    [Serializable]
    public class ColorLock
    {
        public int Id;
        public Material Material;
    }
    [CreateAssetMenu(fileName = "ColorLockAsset", menuName = "LoopMaster/ColorLockAsset ")]
    public class ColorLockAsset : ScriptableObject
    {
        [SerializeField] private List<ColorLock> colorLockMaterials;
        public Material GetMaterial(int id)
        {
            for (int i = 0; i < colorLockMaterials.Count; i++)
            {
                if (colorLockMaterials[i].Id == id)
                {
                    return colorLockMaterials[i].Material;
                }
            }
            return null;
        }
    }
}