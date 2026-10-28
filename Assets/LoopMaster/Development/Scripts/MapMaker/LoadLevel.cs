using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Game.Factory.Path;
using LoopMaster.Scripts.Level;
using LoopMaster.Scripts.Map;
using Sirenix.OdinInspector;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Splines;

namespace LoopMaster.Development.Scripts.MapMaker
{
    [ExecuteAlways]
    public class LoadLevel : MonoBehaviour
    {
        [Header("Level")]
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private SplineContainer splineContainer;
        [SerializeField] private Camera previewCamera;
        [Header("Test path")]
        [SerializeField] private List<GameObject> cubePrefab;
        [SerializeField] private float space = 0.1f;
        [SerializeField] private float offset = 0.1f;
        [Header("Preview boxes")]
        [SerializeField] private GameObject boxPrefab;
        [SerializeField] private Transform boxParent;
        [Header("Preview roads")]
        [SerializeField] private GameRoad roadPrefab;
        [SerializeField] private Transform roadParent;
        [SerializeField] private bool playTest;
        [SerializeField, Range(0.1f, 10f)] private float duration = 5f;
        [SerializeField] private bool loop = true;
        [SerializeField] private bool rotateAlongPath = true;
        [OnValueChanged("LoadLevelByIndex")] 
        [SerializeField, Min(1), Range(1, 200)]
        private int levelIndex;
        
        private float _progress;
        private int _loadVersion;
#if UNITY_EDITOR
        private double _lastEditorTime;
#endif
#if UNITY_EDITOR
        private void OnEnable()
        {
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += EditorUpdate;
        }

        private void OnDisable()
        {
            _loadVersion++;
            EditorApplication.update -= EditorUpdate;
        }
        private void EditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            float deltaTime = (float)(now - _lastEditorTime);
            _lastEditorTime = now;
            if (!playTest || splineContainer == null || cubePrefab == null || cubePrefab.Count == 0)
                return;

            if (duration <= 0) return;
            _progress += Mathf.Min(deltaTime, .1f) / duration;
            float headT = loop
                ? Mathf.Repeat(_progress, 1f)
                : Mathf.Clamp01(_progress);

            float splineLength = splineContainer.Spline.GetLength();
            if (splineLength <= 0.001f)
                return;

            float spacingT = space / splineLength;
            for (int i = 0; i < cubePrefab.Count; i++)
            {
                var prefab = cubePrefab[i];
                if (prefab == null)
                    continue;

                float objectT = headT - i * spacingT;
                objectT = loop
                    ? Mathf.Repeat(objectT, 1f)
                    : Mathf.Clamp01(objectT);

                splineContainer.Evaluate(objectT, out var position, out var splineTangent, out _);
                prefab.transform.position = (Vector3)position + Vector3.up * offset;

                if (rotateAlongPath)
                {
                    Vector3 tangent = splineTangent;
                    if (tangent.sqrMagnitude > 0.0001f)
                    {
                        prefab.transform.rotation = Quaternion.LookRotation(
                            tangent.normalized,
                            Vector3.up
                        );
                    }
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (splineContainer == null || splineContainer.Spline == null)
                return;

            var spline = splineContainer.Spline;
            Transform splineTransform = splineContainer.transform;

            for (int i = 0; i < spline.Count; i++)
            {
                BezierKnot knot = spline[i];
                Vector3 position = splineTransform.TransformPoint(knot.Position);
                Vector3 tangentIn = splineTransform.TransformPoint(knot.Position + knot.TangentIn);
                Vector3 tangentOut = splineTransform.TransformPoint(knot.Position + knot.TangentOut);

                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(position, 0.12f);

                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(position, tangentIn);
                Gizmos.DrawSphere(tangentIn, 0.07f);

                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(position, tangentOut);
                Gizmos.DrawSphere(tangentOut, 0.07f);
            }
        }
        
#endif
        

        [Button("Load Level")]
        public void LoadCurrentLevel() => LoadLevelByIndex(levelIndex);

        private void LoadLevelByIndex(int index)
        {
            LoadAsync(index, ++_loadVersion).Forget();
        }

        private async UniTask LoadAsync(int index, int version)
        {
            if (levelDatabase == null || splineContainer == null)
                throw new InvalidOperationException("Assign a level database and spline container.");
            var levelData = await levelDatabase.GetLevelAsync(index);
            if (this == null || version != _loadVersion) return;
            var pathPoints = levelData.Paths;
            if (pathPoints == null || pathPoints.Count == 0)
                throw new FormatException("Level contains no paths.");
            var splines = new Spline[pathPoints.Count];
            for (int i = 0; i < splines.Length; i++)
                splines[i] = pathPoints[i].ToSpline();

            if (this == null || version != _loadVersion)
                return;

            if (previewCamera != null)
                previewCamera.orthographicSize = levelData.Size;

            ClearGeneratedPreview();
            splineContainer.Splines = splines;
            try
            {
                BuildPreviewBoxes(levelData.Boxes);
                BuildPreviewRoads(splines, levelData.PathSectionDistance);
            }
            catch
            {
                ClearGeneratedPreview();
                throw;
            }
            _progress = 0;
        }

        private void BuildPreviewRoads(IReadOnlyList<Spline> splines, float sectionDistance)
        {
            if (roadPrefab == null)
                throw new InvalidOperationException("Assign a road prefab to generate road previews.");

            Transform parent = roadParent != null ? roadParent : splineContainer.transform;
            for (int i = 0; i < splines.Count; i++)
            {
                var road = Instantiate(roadPrefab, parent, false);
                road.name = $"Preview Road {i + 1}";
                road.InitSpline(splines[i], sectionDistance);
            }
        }

        private void BuildPreviewBoxes(IReadOnlyList<LoopMaster.Core.Actor.Box.BoxData> boxes)
        {
            if (boxes == null || boxes.Count == 0)
                return;

            Transform parent = boxParent != null ? boxParent : splineContainer.transform;
            for (int i = 0; i < boxes.Count; i++)
            {
                var boxData = boxes[i];
                if (boxData == null)
                    continue;

                GameObject instance;
                if (boxPrefab != null)
                {
                    instance = Instantiate(boxPrefab, parent, false);
                }
                else
                {
                    instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    instance.transform.SetParent(parent, false);
                }

                instance.name = $"Preview Box {i + 1}";
                instance.transform.SetLocalPositionAndRotation(
                    boxData.Position,
                    Quaternion.Euler(boxData.Rotation));
            }
        }

        private void ClearGeneratedPreview()
        {
            if (splineContainer == null)
                return;

            Transform defaultParent = splineContainer.transform;
            Transform boxTarget = boxParent != null ? boxParent : defaultParent;
            Transform roadTarget = roadParent != null ? roadParent : defaultParent;

            if (boxTarget == defaultParent || roadTarget == defaultParent)
            {
                ClearChildren(defaultParent);
                return;
            }

            ClearChildren(roadTarget);
            if (boxTarget != roadTarget)
                ClearChildren(boxTarget);
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null)
                return;

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }
        }

        private void OnDestroy()
        {
            _loadVersion++;
            ClearGeneratedPreview();
        }
    }
}
