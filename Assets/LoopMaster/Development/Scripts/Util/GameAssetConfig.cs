using System;
using System.Collections.Generic;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Util
{
    [Serializable]
    public struct MaterialEntry
    {
        public int Id;
        public Material Material;
        public Sprite Sprite;
    }
    [CreateAssetMenu(fileName = "GameAssetConfig", menuName = "LoopMaster/Asset Config")]
    public class GameAssetConfig : ScriptableObject
    {
        [SerializeField] private List<MaterialEntry> colorMaterials = new List<MaterialEntry>();
        [SerializeField] private Material secretMaterial;
        [SerializeField] private Sprite secretSprite;
        private Dictionary<int, Material> materialById;
        private Dictionary<int, Sprite> spriteById;
        private Dictionary<int, MaterialEntry> materialEntryById;

        private void Awake()
        {
            RebuildLookup();
        }

        public MaterialEntry GetMaterialEntry(int id)
        {
            if (materialEntryById == null)
                RebuildLookup();
            return materialEntryById.GetValueOrDefault(id);
        }

        public bool TryGetCubeSecretMaterial(int type, out Material material)
        {
            material = secretMaterial;
            return material != null;
        }

        public bool TryGetMaterial(int id, out Material material)
        {
            if (materialById == null)
                RebuildMaterialLookup();

            return materialById!.TryGetValue(id, out material) && material != null;
        }

        public bool TryGetSprite(int id, out Sprite sprite)
        {
            if (spriteById == null)
                RebuildSpriteLookup();

            return spriteById!.TryGetValue(id, out sprite) && sprite != null;
        }
        public Sprite GetSpriteSecret()
        {
            return secretSprite;
        }

        private void OnEnable()
        {
            materialById = null;
            spriteById = null;
            materialEntryById = null;
        }

        private void OnValidate()
        {
            materialById = null;
            spriteById = null;
            materialEntryById = null;
        }

        private void RebuildSpriteLookup()
        {
            var count = colorMaterials?.Count ?? 0;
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

        private void RebuildMaterialLookup()
        {
            var count = colorMaterials?.Count ?? 0;
            materialById = new Dictionary<int, Material>(count);
            for (var i = 0; i < count; i++)
            {
                if (colorMaterials != null)
                {
                    var entry = colorMaterials[i];
                    if (entry.Material == null)
                        continue;
                    if (!materialById.TryAdd(entry.Id, entry.Material))
                    {
                        Debug.LogWarning($"Duplicate material ID {entry.Id} in {name}; keeping the first entry.", this);
                        continue;
                    }
                }
            }
        }
        private void RebuildLookup()
        {
            var count = colorMaterials != null ? colorMaterials.Count : 0;
            materialEntryById = new Dictionary<int, MaterialEntry>(count);
            for (var i = 0; i < count; i++)
            {
                if (colorMaterials != null)
                {
                    var entry = colorMaterials[i];
                    if (entry.Material == null)
                        continue;
                    if (!materialEntryById.TryAdd(entry.Id, entry))
                    {
                        Debug.LogWarning($"Duplicate material ID {entry.Id} in {name}; keeping the first entry.", this);
                        continue;
                    }
                }
            }
        }
    }
}
