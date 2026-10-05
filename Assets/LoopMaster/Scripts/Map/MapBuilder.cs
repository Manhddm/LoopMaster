using System;
using System.Collections.Generic;
using LoopMaster.Scripts.Core;
using LoopMaster.Scripts.Gameplay;
using Sirenix.OdinInspector;
using UnityEngine;

namespace LoopMaster.Scripts.Map
{
    public class MapBuilder : MonoBehaviour
    {
        [SerializeField] private Box boxPrefab;
        [SerializeField] private Transform parentTransform;
        [SerializeField, Min(1)] private int subdivision = 100;
        [SerializeField] private Transform pathSectionPrefab;
        [SerializeField] private GameRoad roadPrefab;
        [SerializeField] private TextAsset levelAsset;
        [SerializeField, Min(1)] private int initialLevel = 1;
        [SerializeField] private bool buildOnStart = true;
        [SerializeField] private Cube cubePrefab;
        [SerializeField] private Material boxMaterial;
        [SerializeField] private Material[] cubeMaterials;
        [SerializeField] private Material secretMaterial;
        [SerializeField] private Vector3 firstCubePosition = new Vector3(0, .4f, -1.17f);
        [SerializeField] private Vector3 cubeStep = new Vector3(0, 0, .78f);
        [SerializeField] private Vector3 previewCubeScale = new Vector3(.7f, .7f, .7f);
        [SerializeField, HideInInspector] private Transform generatedRoot;

        private readonly List<Box> builtBoxes = new List<Box>();
        private readonly List<Vector3[]> builtPaths = new List<Vector3[]>();

        public IReadOnlyList<Box> Boxes => builtBoxes;
        public IReadOnlyList<Vector3[]> Paths => builtPaths;
        public LevelGameData LevelData { get; private set; }

        private readonly List<Renderer> rendererBuffer = new List<Renderer>();
        private MaterialPropertyBlock previewColors;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Start()
        {
            if (buildOnStart)
                Build(initialLevel);
        }

        [Button]
        public void Build(int level = 1)
        {
            BuildFromJson(levelAsset != null ? levelAsset.text : GetFileLevel(level));
        }

        public void BuildFromJson(string json)
        {
            var levelData = LevelGameData.Parse(json);
            if (boxPrefab == null)
                throw new InvalidOperationException("MapBuilder requires a box prefab.");
            if (subdivision < 1)
                throw new InvalidOperationException("Subdivision must be positive.");

            var paths = new List<Vector3[]>(levelData.Paths?.Count ?? 0);
            if (levelData.Paths != null)
            {
                foreach (var path in levelData.Paths)
                    paths.Add(GamePathSampler.Sample(path, levelData.PathSectionDistance, subdivision));
            }
            foreach (var boxData in levelData.Boxes)
            {
                if (boxData == null || !IsFinite(boxData.Position) || !IsFinite(boxData.Rotation))
                    throw new FormatException("Level contains an invalid box pose.");
                if (boxData.Cubes == null) continue;
                foreach (var cube in boxData.Cubes)
                    if (cube == null)
                        throw new FormatException("Level contains a null cube.");
            }

            Clear();
            generatedRoot = new GameObject("Generated Map").transform;
            generatedRoot.SetParent(parentTransform != null ? parentTransform : transform, false);
            try
            {
                BuildBoxes(levelData.Boxes);
                builtPaths.AddRange(paths);
                for (int pathIndex = 0; pathIndex < paths.Count; pathIndex++)
                {
                    bool closed = levelData.Paths[pathIndex].IsCircle == 1;
                    if (roadPrefab != null)
                    {
                        var road = Instantiate(roadPrefab, generatedRoot);
                        road.name = "GameRoad " + pathIndex;
                        road.InitSampledPoints(paths[pathIndex], closed);
                    }
                    BuildSections(paths[pathIndex], closed);
                }
                LevelData = levelData;
            }
            catch
            {
                Clear();
                throw;
            }
        }
        private string GetFileLevel(int levelIndex)
        {
            if (levelIndex < 1)
                throw new ArgumentOutOfRangeException(nameof(levelIndex));
#if UNITY_EDITOR
            string path = System.IO.Path.Combine(Application.dataPath, "LoopMaster", "Levels", "level_" + levelIndex + ".json");
            return System.IO.File.ReadAllText(path);
#else
            throw new InvalidOperationException("Assign a level TextAsset or call BuildFromJson in a player build.");
#endif
        }

        private void BuildBoxes(List<BoxData> boxes)
        {
            if (builtBoxes.Capacity < boxes.Count)
                builtBoxes.Capacity = boxes.Count;
            foreach (var boxData in boxes)
            {
                var box = Instantiate(boxPrefab, generatedRoot);
                box.transform.localPosition = boxData.Position;
                box.transform.localRotation = Quaternion.Euler(boxData.Rotation);
                if (boxMaterial != null)
                    ApplyMaterial(box.gameObject, boxMaterial);
                BuildCubes(box, boxData);
                builtBoxes.Add(box);
            }
        }

        private void BuildCubes(Box box, BoxData data)
        {
            int count = data.Cubes?.Count ?? 0;
            if (box.Cubes == null) box.Cubes = new List<Cube>(count);
            // Reuse authored slots when the prefab already contains cubes.
            for (int i = 0; i < count; i++)
            {
                Cube cube = i < box.Cubes.Count ? box.Cubes[i] : null;
                if (cube == null)
                {
                    cube = cubePrefab != null
                        ? Instantiate(cubePrefab, box.transform)
                        : CreatePreview("Cube", box.transform, previewCubeScale).AddComponent<Cube>();
                    cube.transform.localPosition = firstCubePosition + cubeStep * i;
                    if (i < box.Cubes.Count) box.Cubes[i] = cube;
                    else box.Cubes.Add(cube);
                }
                cube.gameObject.SetActive(true);
                CubeData cubeData = data.Cubes[i];
                cube.name = "Cube " + i + " (type " + cubeData.Type + ")";
                Material material = cubeData.IsSecret != 0 ? secretMaterial : null;
                if (material == null && cubeMaterials != null && cubeData.Type > 0 && cubeData.Type <= cubeMaterials.Length)
                    material = cubeMaterials[cubeData.Type - 1];
                if (material != null) ApplyMaterial(cube.gameObject, material);
                else if (cubePrefab == null)
                    ApplyPreviewColor(cube.gameObject, cubeData.IsSecret != 0
                        ? Color.gray : Color.HSVToRGB(Mathf.Repeat((cubeData.Type - 1) * .618034f, 1), .65f, .95f));
            }
            for (int i = count; i < box.Cubes.Count; i++)
                if (box.Cubes[i] != null) box.Cubes[i].gameObject.SetActive(false);
        }

        private GameObject CreatePreview(string objectName, Transform parent, Vector3 scale)
        {
            var instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            instance.name = objectName;
            instance.transform.SetParent(parent, false);
            instance.transform.localScale = scale;
            var collider = instance.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
            return instance;
        }

        private void ApplyMaterial(GameObject target, Material material)
        {
            target.GetComponentsInChildren(true, rendererBuffer);
            foreach (var renderer in rendererBuffer) renderer.sharedMaterial = material;
            rendererBuffer.Clear();
        }

        private void ApplyPreviewColor(GameObject target, Color color)
        {
            if (previewColors == null) previewColors = new MaterialPropertyBlock();
            previewColors.SetColor(ColorId, color);
            previewColors.SetColor(BaseColorId, color);
            target.GetComponentsInChildren(true, rendererBuffer);
            foreach (var renderer in rendererBuffer) renderer.SetPropertyBlock(previewColors);
            rendererBuffer.Clear();
        }

        private void BuildSections(Vector3[] points, bool isClosed)
        {
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
            {
                Vector3 direction = !isClosed && pointIndex == points.Length - 1
                    ? points[pointIndex] - points[pointIndex - 1]
                    : points[(pointIndex + 1) % points.Length] - points[pointIndex];
                var section = pathSectionPrefab != null
                    ? Instantiate(pathSectionPrefab, generatedRoot)
                    : CreatePreview("Path Section", generatedRoot, new Vector3(.5f, .08f, .12f)).transform;
                section.localPosition = points[pointIndex];
                if (direction.sqrMagnitude > .0000000001f)
                {
                    Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > .999f
                        ? Vector3.forward : Vector3.up;
                    section.localRotation = Quaternion.LookRotation(direction, up);
                }
            }
        }

        [Button]
        public void Clear()
        {
            builtBoxes.Clear();
            builtPaths.Clear();
            LevelData = null;
            if (generatedRoot == null)
                return;
            generatedRoot.gameObject.SetActive(false);
            if (Application.isPlaying)
                Destroy(generatedRoot.gameObject);
            else
                DestroyImmediate(generatedRoot.gameObject);
            generatedRoot = null;
        }

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
                && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
                && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        private void OnDrawGizmosSelected()
        {
            if (generatedRoot == null || LevelData?.Paths == null)
                return;
            Gizmos.color = Color.cyan;
            for (int pathIndex = 0; pathIndex < builtPaths.Count; pathIndex++)
            {
                var points = builtPaths[pathIndex];
                int segmentCount = LevelData.Paths[pathIndex].IsCircle == 1 ? points.Length : points.Length - 1;
                for (int pointIndex = 0; pointIndex < segmentCount; pointIndex++)
                    Gizmos.DrawLine(generatedRoot.TransformPoint(points[pointIndex]),
                        generatedRoot.TransformPoint(points[(pointIndex + 1) % points.Length]));
            }
        }
    }
}
