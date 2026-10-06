using System;
using System.Collections.Generic;
using UnityEngine;

namespace LoopMaster.Scripts.Util
{
    [CreateAssetMenu(fileName = "GameAssetConfig", menuName = "LoopMaster/Asset Config")]
    public class GameAssetConfig : ScriptableObject
    {
        [Serializable]
        private struct ColorMaterialEntry
        {
            public int Id;
            public Material Material;
            public Sprite Sprite;
        }
        
        [SerializeField] private List<ColorMaterialEntry> colorMaterials = new List<ColorMaterialEntry>();
        [SerializeField] private Material secretMaterial;
        [SerializeField] private Sprite secretSprite;
        [NonSerialized] private Dictionary<int, Material> materialById;
        [NonSerialized] private Dictionary<int, Sprite> spriteById;

        public bool TryGetCubeMaterial(int type, bool isSecret, out Material material)
        {
            if (!isSecret)
                return TryGetMaterial(type, out material);

            material = secretMaterial;
            return material != null;
        }

        public bool TryGetMaterial(int id, out Material material)
        {
            if (materialById == null)
                RebuildLookup();

            return materialById.TryGetValue(id, out material) && material != null;
        }

        public bool TryGetSprite(int id, out Sprite sprite)
        {
            if (spriteById == null)
                RebuildSpriteLookup();

            return spriteById.TryGetValue(id, out sprite) && sprite != null;
        }

        private void OnEnable()
        {
            materialById = null;
            spriteById = null;
        }

        private void OnValidate()
        {
            materialById = null;
            spriteById = null;
        }

        private void RebuildSpriteLookup()
        {
            var count = colorMaterials != null ? colorMaterials.Count : 0;
            spriteById = new Dictionary<int, Sprite>(count);
            for (var i = 0; i < count; i++)
            {
                var entry = colorMaterials[i];
                if (entry.Sprite == null)
                    continue;

                // Keep the first valid entry when an ID is accidentally duplicated.
                if (spriteById.ContainsKey(entry.Id))
                {
                    Debug.LogWarning($"Duplicate sprite ID {entry.Id} in {name}; keeping the first entry.", this);
                    continue;
                }

                spriteById.Add(entry.Id, entry.Sprite);
            }
        }

        private void RebuildLookup()
        {
            var count = colorMaterials != null ? colorMaterials.Count : 0;
            materialById = new Dictionary<int, Material>(count);
            for (var i = 0; i < count; i++)
            {
                var entry = colorMaterials[i];
                if (entry.Material == null)
                    continue;

                // Keep the first valid entry when an ID is accidentally duplicated.
                if (materialById.ContainsKey(entry.Id))
                {
                    Debug.LogWarning($"Duplicate material ID {entry.Id} in {name}; keeping the first entry.", this);
                    continue;
                }

                materialById.Add(entry.Id, entry.Material);
            }
        }
    }
}
