using System;
using LoopMaster.Core.Data;
using LoopMaster.Scripts.Gameplay;
using UnityEngine;

namespace LoopMaster.Scripts.Map
{
    /// <summary>Standalone road preview using the same prefab and JSON data as MapBuilder.</summary>
    public sealed class GameRoadPreview : MonoBehaviour
    {
        [SerializeField] private TextAsset levelAsset;
        [SerializeField] private GameRoad roadPrefab;
        [SerializeField] private Camera previewCamera;
        [SerializeField, HideInInspector] private Transform generatedRoot;

        public int RoadCount => generatedRoot == null ? 0 : generatedRoot.childCount;

        private void Start() => Build();

        [ContextMenu("Build Road Preview")]
        public void Build()
        {
            if (levelAsset == null || roadPrefab == null)
                throw new InvalidOperationException("Assign a level JSON and GameRoad prefab.");
            var level = LevelGameData.Parse(levelAsset.text);
            if (level.Paths == null || level.Paths.Count == 0)
                throw new FormatException("Level contains no road paths.");
            Clear();
            generatedRoot = new GameObject("Generated Roads").transform;
            // Editor previews must never serialize transient meshes into the scene.
            generatedRoot.gameObject.hideFlags = HideFlags.DontSave;
            generatedRoot.SetParent(transform, false);
            try
            {
                Bounds bounds = default;
                for (int i = 0; i < level.Paths.Count; i++)
                {
                    var road = Instantiate(roadPrefab, generatedRoot);
                    road.name = "GameRoad " + i;
                    road.InitSampledPoints(GamePathSampler.Sample(level.Paths[i], level.PathSectionDistance),
                        level.Paths[i].IsCircle == 1);
                    var roadBounds = road.GetComponent<MeshRenderer>().bounds;
                    if (i == 0) bounds = roadBounds;
                    else bounds.Encapsulate(roadBounds);
                }
                if (previewCamera != null)
                {
                    previewCamera.orthographic = true;
                    previewCamera.transform.SetPositionAndRotation(bounds.center + new Vector3(0, 25, -15),
                        Quaternion.LookRotation(new Vector3(0, -25, 15), Vector3.up));
                    Vector3 right = previewCamera.transform.right;
                    Vector3 up = previewCamera.transform.up;
                    Vector3 extents = bounds.extents;
                    float horizontal = Mathf.Abs(right.x) * extents.x + Mathf.Abs(right.y) * extents.y + Mathf.Abs(right.z) * extents.z;
                    float vertical = Mathf.Abs(up.x) * extents.x + Mathf.Abs(up.y) * extents.y + Mathf.Abs(up.z) * extents.z;
                    previewCamera.orthographicSize = Mathf.Max(vertical,
                        horizontal / Mathf.Max(.1f, previewCamera.aspect)) * 1.15f + .25f;
                }
            }
            catch { Clear(); throw; }
        }

        [ContextMenu("Clear Road Preview")]
        public void Clear()
        {
            if (generatedRoot == null) return;
            generatedRoot.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(generatedRoot.gameObject);
            else DestroyImmediate(generatedRoot.gameObject);
            generatedRoot = null;
        }

        private void OnDestroy() => Clear();
    }
}
