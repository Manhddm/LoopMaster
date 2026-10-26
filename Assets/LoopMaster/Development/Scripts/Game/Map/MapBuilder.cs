using System;
using System.Collections.Generic;
using System.Threading;
using Core.Presentation.Shared;
using Cysharp.Threading.Tasks;
using LitMotion;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Data;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Box;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Path;
using LoopMaster.Development.Scripts.Util;
using LoopMaster.Scripts.Level;
using LoopMaster.Scripts.Map;
using Sirenix.OdinInspector;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.Map
{
    public class MapBuilder : MonoBehaviour
    {
        [Serializable]
        private struct MapPrefabEntry
        {
            public string Name;
            public GameObject Prefab;
        }

        [SerializeField] private Boxs.Box boxPrefab;
        [SerializeField] private Transform parentTransform;
        // [SerializeField] private Vector3 firstCubePosition = new Vector3(0, 0, 0.792f);
        [SerializeField] private Vector3 cubeStep = new Vector3(0, 0, .792f);
        [SerializeField] private Transform pathSectionPrefab;
        [SerializeField] private GameRoad roadPrefab;
        [SerializeField] private List<MapPrefabEntry> mapPrefabs = new List<MapPrefabEntry>();
        [SerializeField, HideInInspector] private Transform generatedRoot;
        [SerializeField] private Camera topCamera;
        [SerializeField] private GameObject gameBgDark;

        private LevelDatabase _levelDatabase;
        private ICubeFactory _cubeFactory;
        private IBoxLockFactory _boxLockFactory;
        private IBoxNumLockFactory _boxNumLockFactory;
        private Camera _mainCamera;
        private TransitionService _transitionService;
        private bool _isBuilding;
        private readonly List<Boxs.Box> _builtBoxes = new List<Boxs.Box>();
        private readonly List<BoxLock> _builtBoxLocks = new List<BoxLock>();
        private readonly List<BoxNumLock> _builtNumLocks = new List<BoxNumLock>();
        private readonly List<Cube> _builtCubes = new List<Cube>();
        private readonly List<GameObject> _builtMapItems = new List<GameObject>();
        private readonly List<Spline> _builtPaths = new List<Spline>();
        private readonly List<Spline> _preparedPaths = new List<Spline>();
        private static readonly Vector3 PreviewSectionScale = new Vector3(.5f, .08f, .12f);

        public IReadOnlyList<Boxs.Box> Boxes => _builtBoxes;
        public IReadOnlyList<GameObject> MapItems => _builtMapItems;
        public IReadOnlyList<Spline> Paths => _builtPaths;
        public IReadOnlyList<BoxLock> BoxLocks => _builtBoxLocks;
        public IReadOnlyList<BoxNumLock> NumLocks => _builtNumLocks;
        public LevelGameData LevelData { get; private set; }
        public IReadOnlyList<Cube> Cubes => _builtCubes;
        public Transform GeneratedRoot => generatedRoot;
        public event Action Built;
        public event Action Cleared;

        public Vector3 GetCubeLocalPosition(int slot, int size = 1) =>
            // firstCubePosition + cubeStep * slot ;
            cubeStep * slot;

        public Vector3 GetCubeWorldPosition(Boxs.Box box, int slot, int size = 1) =>
            GetCubeCoordinateTransform(box).TransformPoint(GetCubeLocalPosition(slot, size));

        public Vector3 GetFilledCubeWorldPosition(Boxs.Box box, Cube cube) =>
            GetCubeCoordinateTransform(box).TransformPoint(
                GetCubeLocalPosition(cube.SlotIndex) - cubeStep * ((1 - cube.FillRatio) * .5f));

        public Vector3 GetSliceWorldPosition(Boxs.Box box, int sliceSlot) =>
            GetCubeCoordinateTransform(box).TransformPoint(GetCubeLocalPosition(sliceSlot / Slice.PerCube) +
                cubeStep * ((sliceSlot % Slice.PerCube + .5f) / Slice.PerCube - .5f));

        private Transform GetCubeCoordinateTransform(Boxs.Box box) =>
            box.CubeParent != null ? box.CubeParent : box.transform;

        // Gameplay takes ownership after a successful bind. Preview keeps ownership here.
        internal void TransferCubeOwnershipToSession() => _builtCubes.Clear();

        private SpriteRenderer[] _dimmerSprites;
        private float[] _initialDimmerAlphas;
        private MotionHandle _dimmerFadeMotion;

        public void SetDimmerActive(bool active)
        {
            _dimmerFadeMotion.TryCancel();
            // Guard vòng đời: lúc scene teardown reference có thể đã bị destroy trước MapBuilder.
            // Thiếu reference trên Inspector đã bị Debug.Assert trong Awake bắt.
            if (gameBgDark != null) gameBgDark.SetActive(active);
        }

        public void FadeDimmer(bool active, float duration = 0.25f)
        {
            // Guard vòng đời (đã destroy khi teardown); misconfig bị bắt ở Awake.
            if (gameBgDark == null) return;
            _dimmerFadeMotion.TryCancel();
            EnsureDimmerSprites();

            if (active)
            {
                gameBgDark.SetActive(true);
                _dimmerFadeMotion = MotionHelper.Fade(0f, 1f, duration, Ease.OutQuad, ApplyDimmerAlpha);
                return;
            }

            float currentT = 1f;
            if (_dimmerSprites.Length > 0 && _dimmerSprites[0] != null && _initialDimmerAlphas[0] > 0.001f)
                currentT = Mathf.Clamp01(_dimmerSprites[0].color.a / _initialDimmerAlphas[0]);
            _dimmerFadeMotion = MotionHelper.Fade(currentT, 0f, duration, Ease.OutQuad, ApplyDimmerAlpha,
                () => { if (gameBgDark != null) gameBgDark.SetActive(false); });
        }

        private void EnsureDimmerSprites()
        {
            if (_dimmerSprites != null && _dimmerSprites.Length > 0) return;
            _dimmerSprites = gameBgDark.GetComponentsInChildren<SpriteRenderer>(true);
            _initialDimmerAlphas = new float[_dimmerSprites.Length];
            for (int i = 0; i < _dimmerSprites.Length; i++)
                _initialDimmerAlphas[i] = _dimmerSprites[i] != null ? _dimmerSprites[i].color.a : 1f;
        }

        private void ApplyDimmerAlpha(float t)
        {
            for (int i = 0; i < _dimmerSprites.Length; i++)
            {
                if (_dimmerSprites[i] == null) continue;
                var c = _dimmerSprites[i].color;
                c.a = _initialDimmerAlphas[i] * t;
                _dimmerSprites[i].color = c;
            }
        }

        public void SetTopCameraActive(bool active)
        {
            // Guard vòng đời (reference có thể đã bị destroy khi teardown); misconfig bị bắt ở Awake.
            if (topCamera != null) topCamera.enabled = active;
        }

        private void Awake()
        {
            // Fail-Fast: thiếu reference bắt buộc trên Inspector phải nổ ngay thay vì im lặng bỏ qua.
            Debug.Assert(topCamera != null, $"[MapBuilder] topCamera chưa được gán trên {name}!", this);
            Debug.Assert(gameBgDark != null, $"[MapBuilder] gameBgDark chưa được gán trên {name}!", this);
        }

        [Inject]
        private void Construct(LevelDatabase levelDatabase, ICubeFactory cubeFactory, Camera mainCamera,
            TransitionService transitionService, IBoxLockFactory boxLockFactory, IBoxNumLockFactory boxNumLockFactory)
        {
            _levelDatabase = levelDatabase;
            _cubeFactory = cubeFactory;
            _mainCamera = mainCamera;
            _transitionService = transitionService;
            _boxLockFactory = boxLockFactory;
            _boxNumLockFactory = boxNumLockFactory;
        }
        

        // public async UniTask BuildAsync(int level = 1, CancellationToken cancellationToken = default)
        // {
        //     if (_isBuilding)
        //         return;
        //     if (_levelDatabase == null)
        //         throw new InvalidOperationException("MapBuilder requires an injected LevelDatabase.");
        //
        //     _isBuilding = true;
        //     try
        //     {
        //         var levelData = await _levelDatabase.GetLevelAsync(level);
        //         cancellationToken.ThrowIfCancellationRequested();
        //         BuildFromData(levelData);
        //     }
        //     finally
        //     {
        //         _isBuilding = false;
        //     }
        // }

        // public void BuildFromJson(LevelGameData levelGameData) => BuildFromData(levelGameData);

        public void BuildFromData(LevelGameData levelData)
        {
            int cubeCount = ValidateLevel(levelData);
            // Bắt buộc: mainCamera/topCamera được inject + gán trên Inspector (đã assert ở Awake).
            _mainCamera.orthographicSize = levelData.Size;
            topCamera.orthographicSize = levelData.Size;
            EnsureCapacity(_builtBoxes, levelData.Boxes.Count);
            EnsureCapacity(_builtCubes, cubeCount);
            EnsureCapacity(_builtMapItems, levelData.MapData != null ? levelData.MapData.Count : 0);
            int pathCount = levelData.Paths != null ? levelData.Paths.Count : 0;
            EnsureCapacity(_builtPaths, pathCount);
            EnsureCapacity(_preparedPaths, pathCount);

            // Validate spline geometry before replacing the current map.
            _preparedPaths.Clear();
            try
            {
                for (var i = 0; i < pathCount; i++)
                {
                    var spline = levelData.Paths[i].ToSpline();
                    SplineSampler.GetSampleCount(spline, levelData.PathSectionDistance);
                    _preparedPaths.Add(spline);
                }
            }
            catch
            {
                _preparedPaths.Clear();
                throw;
            }

            Clear();
            try
            {
                generatedRoot = new GameObject("Generated Map").transform;
                // Optional: chưa gán parentTransform thì parent vào chính MapBuilder.
                generatedRoot.SetParent(parentTransform != null ? parentTransform : transform, false);

                BuildBoxes(levelData.Boxes);
                BuildPaths(levelData.PathSectionDistance);
                BuildMapItems(levelData.MapData);
                LevelData = levelData;
                Built?.Invoke();
            }
            catch
            {
                Clear();
                throw;
            }
            finally
            {
                _preparedPaths.Clear();
            }
        }

        private int ValidateLevel(LevelGameData levelData)
        {
            if (levelData == null)
                throw new ArgumentNullException(nameof(levelData));
            if (levelData.Boxes == null)
                throw new FormatException("Level contains no box list.");
            if (levelData.Boxes.Count > 0 && boxPrefab == null)
                throw new InvalidOperationException("Assign a box prefab to MapBuilder.");

            ValidateMapItems(levelData.MapData);

            int cubeCount = 0;
            for (var i = 0; i < levelData.Boxes.Count; i++)
            {
                var box = levelData.Boxes[i];
                if (box == null || !math.all(math.isfinite((float3)box.Position)) ||
                    !math.all(math.isfinite((float3)box.Rotation)))
                    throw new FormatException("Level contains an invalid box pose.");
                var cubes = box.Cubes;
                if (cubes == null)
                    continue;

                cubeCount = checked(cubeCount + cubes.Count);
                for (var j = 0; j < cubes.Count; j++)
                    if (cubes[j] == null)
                        throw new FormatException("Level contains a null cube.");
            }

            if (cubeCount > 0)
            {
                if (_cubeFactory == null)
                    throw new InvalidOperationException("MapBuilder requires an injected ICubeFactory.");
                // if (!math.all(math.isfinite((float3)firstCubePosition)) || !math.all(math.isfinite((float3)cubeStep)))
                //     throw new InvalidOperationException("Cube layout must be finite.");
            }
            return cubeCount;
        }

        private GameObject GetMapPrefab(string itemName)
        {
            // Optional: danh sách khởi tạo sẵn; guard cho asset cũ serialize null.
            if (mapPrefabs != null)
            {
                for (var i = 0; i < mapPrefabs.Count; i++)
                {
                    var entry = mapPrefabs[i];
                    if (string.Equals(entry.Name, itemName, StringComparison.OrdinalIgnoreCase))
                        return entry.Prefab;
                }

                // Fallback: match with "Blue" suffix or check prefab asset name directly
                var blueName = itemName + "Blue";
                for (var i = 0; i < mapPrefabs.Count; i++)
                {
                    var entry = mapPrefabs[i];
                    if (string.Equals(entry.Name, blueName, StringComparison.OrdinalIgnoreCase))
                        return entry.Prefab;
                    if (entry.Prefab != null && (string.Equals(entry.Prefab.name, itemName, StringComparison.OrdinalIgnoreCase) ||
                                                 string.Equals(entry.Prefab.name, blueName, StringComparison.OrdinalIgnoreCase)))
                        return entry.Prefab;
                }
            }
            return null;
        }

        private void ValidateMapItems(List<MapComponent> items)
        {
            if (items == null)
                return;

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || string.IsNullOrWhiteSpace(item.Name) ||
                    !math.all(math.isfinite((float3)item.Position)) ||
                    !math.all(math.isfinite((float3)item.Rotation)) ||
                    !math.all(math.isfinite((float3)item.Scale)))
                    throw new FormatException($"MapData[{i}] has an invalid name or transform.");

                if (GetMapPrefab(item.Name) == null)
                {
                    // Only Enter and Exit are gameplay-critical portals
                    if (string.Equals(item.Name, "Enter", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(item.Name, "Exit", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Assign a map prefab named '{item.Name}' to MapBuilder.");
                    }

                    Debug.LogWarning($"Optional map item prefab '{item.Name}' is not assigned to MapBuilder and will be skipped.");
                }
            }
        }

        private void BuildMapItems(List<MapComponent> items)
        {
            if (items == null)
                return;

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var prefab = GetMapPrefab(item.Name);
                if (prefab == null)
                    continue;

                var instance = Instantiate(prefab, generatedRoot, false);
                _builtMapItems.Add(instance);
                instance.name = item.Name;
                var itemTransform = instance.transform;
                itemTransform.SetLocalPositionAndRotation(item.Position, Quaternion.Euler(item.Rotation));
                itemTransform.localScale = item.Scale;
            }
        }

        private void BuildPaths(float sectionDistance)
        {
            for (var i = 0; i < _preparedPaths.Count; i++)
            {
                var spline = _preparedPaths[i];
                _builtPaths.Add(spline);
                if (roadPrefab != null)
                {
                    var road = Instantiate(roadPrefab, generatedRoot);
                    road.InitSpline(spline, sectionDistance);
                }
                else
                {
                    // Optional theo thiết kế: chưa có roadPrefab thì dựng road bằng các section rời.
                    // Sections are a fallback, not additional copies of a complete road mesh.
                    BuildSections(SplineSampler.Sample(spline, sectionDistance), spline.Closed);
                }
            }
        }

        private void BuildBoxes(List<BoxData> boxes)
        {
            for (var i = 0; i < boxes.Count; i++)
            {
                var boxData = boxes[i];
                if (boxData.LockColor != 0)
                {
                    var boxLock = _boxLockFactory.Create(boxData.Position, boxData.Rotation, boxData.LockColor);
                    _builtBoxLocks.Add(boxLock);
                }

                var box = Instantiate(boxPrefab, generatedRoot);
                _builtBoxes.Add(box);
                box.transform.SetLocalPositionAndRotation(boxData.Position, Quaternion.Euler(boxData.Rotation));
                // Khay số chỉ cần lớp phủ băng; luật khóa nằm trong Box nên vẫn dùng chung boxPrefab.
                if (boxData.NumLock > 0)
                {
                    _builtNumLocks.Add(_boxNumLockFactory.Create(generatedRoot, _transitionService.RootCanvas.worldCamera, boxData.Position,
                        boxData.Rotation, i, boxData.NumLock));
                    
                }
                BuildCubes(box, boxData);
            }
        }

        private void BuildCubes(Boxs.Box box, BoxData data)
        {
            int cubeCount = data.Cubes != null ? data.Cubes.Count : 0;
            if (box.Cubes == null)
                box.Cubes = new List<Cube>(cubeCount);
            else
            {
                box.Cubes.Clear();
                EnsureCapacity(box.Cubes, cubeCount);
            }

            var boxTransform = box.transform;
            for (var i = 0; i < cubeCount; i++)
            {
                var cube = _cubeFactory.Create(data.Cubes[i]);
                if (cube == null)
                    continue;

                _builtCubes.Add(cube);
                cube.Initialize(data.Cubes[i], this);
                cube.Box = box;
                var cubeTransform = cube.transform;
                cubeTransform.SetParent(box.CubeParent);
                cubeTransform.localPosition = Vector3.zero;
                // cubeTransform.SetPositionAndRotation(boxTransform.TransformPoint(GetCubeLocalPosition(i)), boxTransform.rotation);
                cubeTransform.localPosition = GetCubeLocalPosition(i);
                box.Cubes.Add(cube);
            }
        }

        private Transform CreatePreviewSection()
        {
            var instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            instance.name = "Path Section";
            var section = instance.transform;
            section.SetParent(generatedRoot, false);
            section.localScale = PreviewSectionScale;
            var collider = instance.GetComponent<Collider>();
            collider.enabled = false;
            DestroyGeneratedObject(collider);
            return section;
        }

        private void BuildSections(Vector3[] points, bool isClosed)
        {
            for (var i = 0; i < points.Length; i++)
            {
                int nextIndex = i + 1;
                Vector3 direction = nextIndex < points.Length
                    ? points[nextIndex] - points[i]
                    : isClosed ? points[0] - points[i] : points[i] - points[i - 1];
                // Optional theo thiết kế: chưa có pathSectionPrefab thì dùng khối primitive để preview.
                var section = pathSectionPrefab != null
                    ? Instantiate(pathSectionPrefab, generatedRoot)
                    : CreatePreviewSection();
                Quaternion rotation = Quaternion.identity;
                if (direction.sqrMagnitude > 1e-10f)
                {
                    Vector3 up = Mathf.Abs(direction.y) > .999f * direction.magnitude
                        ? Vector3.forward : Vector3.up;
                    rotation = Quaternion.LookRotation(direction, up);
                }
                section.SetLocalPositionAndRotation(points[i], rotation);
            }
        }

        [ContextMenu("Clear")]
        public void Clear()
        {
            SetDimmerActive(false);
            SetTopCameraActive(false);
            Cleared?.Invoke();
            if (generatedRoot != null)
                generatedRoot.gameObject.SetActive(false);

            // Detach pooled cubes before destroying their temporary box parents.
            for (var i = _builtCubes.Count - 1; i >= 0; i--)
            {
                var cube = _builtCubes[i];
                if (cube == null)
                    continue;

                cube.Box = null;
                if (cube.ReturnAction == null)
                {
                    DestroyGeneratedObject(cube.gameObject);
                    continue;
                }

                try
                {
                    cube.ReturnToPool();
                }
                catch (ObjectDisposedException)
                {
                    // The DI scope can dispose the pool before this component is destroyed.
                    DestroyGeneratedObject(cube.gameObject);
                }
            }
            _builtCubes.Clear();
            for (int i = 0; i < _builtBoxLocks.Count; i++)
                if (_builtBoxLocks[i] != null) DestroyGeneratedObject(_builtBoxLocks[i].gameObject);
            _builtBoxLocks.Clear();
            for (int i = 0; i < _builtNumLocks.Count; i++)
                if (_builtNumLocks[i] != null) DestroyGeneratedObject(_builtNumLocks[i].gameObject);
            _builtNumLocks.Clear();
            _builtBoxes.Clear();
            _builtMapItems.Clear();
            _builtPaths.Clear();
            LevelData = null;
            if (generatedRoot == null)
                return;

            DestroyGeneratedObject(generatedRoot.gameObject);
            generatedRoot = null;
        }

        private static void DestroyGeneratedObject(UnityEngine.Object target)
        {
            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private static void EnsureCapacity<T>(List<T> list, int count)
        {
            if (list.Capacity < count)
                list.Capacity = count;
        }

        private void OnDestroy() => Clear();

        private void OnDrawGizmosSelected()
        {
            if (generatedRoot == null || LevelData?.Paths == null)
                return;

            Gizmos.color = Color.cyan;
            var localToWorld = generatedRoot.localToWorldMatrix;
            for (var pathIndex = 0; pathIndex < _builtPaths.Count; pathIndex++)
            {
                var spline = _builtPaths[pathIndex];
                int steps = Mathf.Max(1, spline.Count - 1) * 32;
                Vector3 previous = (Vector3)SplineUtility.EvaluatePosition(spline, 0);
                for (int i = 1; i <= steps; i++)
                {
                    Vector3 position = (Vector3)SplineUtility.EvaluatePosition(spline, (float)i / steps);
                    Gizmos.DrawLine(localToWorld.MultiplyPoint3x4(previous),
                        localToWorld.MultiplyPoint3x4(position));
                    previous = position;
                }
            }
        }
    }
}
