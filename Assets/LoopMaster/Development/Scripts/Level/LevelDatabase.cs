using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using UnityEngine;
using UnityEngine.AddressableAssets;
#if UNITY_EDITOR
using Sirenix.OdinInspector;
using System.Globalization;
using System.IO;
using UnityEditor;
#endif

namespace LoopMaster.Scripts.Level
{
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "LoopMaster/Level Database")]
    public class LevelDatabase : ScriptableObject
    {
        [SerializeField] private List<AssetReference> levelReferences = new List<AssetReference>();
        public int LevelCount => Math.Max(0, levelReferences.Count - 1);
        public bool HasLevel(int index) => index >= 1 && index < levelReferences.Count &&
            levelReferences[index] != null && levelReferences[index].RuntimeKeyIsValid();

        public async UniTask<LevelGameData> GetLevelAsync(int index, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index < 0 || index >= levelReferences.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, "Level index is outside the database.");

            var reference = levelReferences[index];
            if (reference == null || !reference.RuntimeKeyIsValid())
                throw new InvalidOperationException($"Level {index} has no valid asset reference.");

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(reference.AssetGUID);
                var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
                if (textAsset == null)
                    throw new InvalidOperationException($"Level {index} did not load a TextAsset at '{assetPath}'.");

                return LevelGameData.Parse(textAsset.text);
            }
#endif

            // Own the handle locally so concurrent loads do not share AssetReference state.
            var handle = Addressables.LoadAssetAsync<TextAsset>(reference.RuntimeKey);
            try
            {
                var asset = await handle.ToUniTask(cancellationToken: cancellationToken);
                if (asset == null)
                    throw new InvalidOperationException($"Level {index} did not load a TextAsset.");

                return LevelGameData.Parse(asset.text);
            }
            finally
            {
                // Parsed data no longer depends on the source TextAsset.
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
        }
#if UNITY_EDITOR
        [Button]
        private async UniTask<LevelGameData> LoadCheck(int level)
        {
            return await GetLevelAsync(level);
        }
        [ContextMenu("Add Level File")]
        private void AddLevelFile()
        {
            const string folderPath = "Assets/LoopMaster/Development/Levels";
            const string filePrefix = "level_";
            var guids = AssetDatabase.FindAssets("t:TextAsset", new[] { folderPath });
            var levels = new List<(int Number, string Guid)>(guids.Length);
            foreach (var guid in guids)
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetExtension(assetPath), ".json", StringComparison.OrdinalIgnoreCase))
                    continue;

                var fileName = Path.GetFileNameWithoutExtension(assetPath);
                if (!fileName.StartsWith(filePrefix, StringComparison.Ordinal) ||
                    !int.TryParse(fileName.Substring(filePrefix.Length), NumberStyles.None,
                        CultureInfo.InvariantCulture, out var levelNumber) || levelNumber < 1)
                    continue;
                levels.Add((levelNumber, guid));
            }

            if (levels.Count == 0)
            {
                Debug.LogWarning($"No level_<number>.json files found in {folderPath}.", this);
                return;
            }

            // Numeric order keeps level_2 before level_10, independent of FindAssets order.
            levels.Sort((left, right) => left.Number.CompareTo(right.Number));
            for (var i = 0; i < levels.Count; i++)
            {
                if (levels[i].Number == i + 1)
                    continue;

                Debug.LogError($"Levels must be unique and consecutive from 1. " +
                               $"Expected level_{i + 1}, found level_{levels[i].Number}. Database unchanged.", this);
                return;
            }

            var references = new List<AssetReference>(levels.Count + 1);
            // Index 0 is a fallback; index N references level_N without subtracting 1.
            references.Add(new AssetReference(levels[0].Guid));
            for (var i = 0; i < levels.Count; i++)
                references.Add(new AssetReference(levels[i].Guid));

            Undo.RecordObject(this, "Assign Level References");
            levelReferences = references;
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
            Debug.Log($"Assigned {references.Count} level references from {folderPath}.", this);
        }
#endif
    }
}
