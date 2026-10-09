using System;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Development.Scripts.Game.Factory.Path;
using LoopMaster.Development.Scripts.Game.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

namespace LoopMaster.Scripts.Map
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GameRoad : MonoBehaviour
    {
        // Original prefab field names must remain unchanged.
        [SerializeField] private Material _roadWallMat;
        [SerializeField] private Material _roadMat;
        [SerializeField] private Material _roadWallMatLight;
        [SerializeField] private Material _roadMatLight;
        // Reconstructed profile: dimensions are tunable, not recovered original constants.
        [SerializeField, Min(.01f)] private float roadWidth = 1.05f;
        [SerializeField, Min(.001f)] private float wallWidth = .08f;
        [SerializeField, Min(.001f)] private float wallHeight = .15f;
        [SerializeField] private float verticalOffset = -.1f;
        [SerializeField, Min(.001f)] private float textureLength = 1f;
        [SerializeField, Min(.001f)] private float sampleDistance = .2f;

        private const int SectionVertices = 14;
        private const int MaxSamples = 100000;
        [SerializeField, HideInInspector] private Mesh mesh;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Vector3[] vertices;
        private Vector3[] normals;
        private Vector2[] uvs;
        private int[] roadTriangles;
        private int[] wallTriangles;
        private readonly Material[] materials = new Material[2];
        private MaterialPropertyBlock wallColors;
        private Color originalWallColor;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public Mesh RoadMesh => mesh;

        private void Awake() => InitUI();

        public void InitUI(bool light = false)
        {
            if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            materials[0] = light && _roadMatLight != null ? _roadMatLight : _roadMat;
            materials[1] = light && _roadWallMatLight != null ? _roadWallMatLight : _roadWallMat;
            meshRenderer.sharedMaterials = materials;
            var wallMaterial = materials[1];
            originalWallColor = wallMaterial != null && wallMaterial.HasProperty(BaseColorId)
                ? wallMaterial.GetColor(BaseColorId) : Color.white;
            meshRenderer.SetPropertyBlock(null, 1);
        }

        public void InitCurve(GamePath path)
        {
            InitSpline(path.ToSpline());
        }

        public void InitSpline(Spline spline, float sectionDistance = 0)
        {
            if (!math.isfinite(sectionDistance) || sectionDistance < 0)
                throw new ArgumentOutOfRangeException(nameof(sectionDistance));
            InitSampledPoints(SplineSampler.Sample(spline,
                sectionDistance > 0 ? sectionDistance : sampleDistance), spline.Closed);
        }

        /// <summary>Points are in local space; their Y values are preserved.</summary>
        public void InitSampledPoints(Vector3[] points, bool closed)
        {
            if (points == null || points.Length < (closed ? 3 : 2) || points.Length > MaxSamples)
                throw new ArgumentException("Road requires 2 open or 3 closed samples, up to 100000.", nameof(points));
            ValidateDimensions();
            for (int i = 0; i < points.Length; i++)
            {
                if (!math.all(math.isfinite((float3)points[i])))
                    throw new ArgumentException("Road contains a non-finite point.", nameof(points));
                if (i > 0 && (points[i] - points[i - 1]).sqrMagnitude < 1e-10f)
                    throw new ArgumentException("Road contains coincident consecutive samples.", nameof(points));
            }
            if (closed && (points[0] - points[points.Length - 1]).sqrMagnitude < 1e-10f)
                throw new ArgumentException("Closed samples must not repeat the first point.", nameof(points));

            InitUI();
            int segments = closed ? points.Length : points.Length - 1;
            // Duplicate the first ring for continuous UVs across a closed loop seam.
            int rings = closed ? points.Length + 1 : points.Length;
            int vertexCount = rings * SectionVertices + (closed ? 0 : 16);
            Resize(ref vertices, vertexCount);
            Resize(ref normals, vertexCount);
            Resize(ref uvs, vertexCount);
            Resize(ref roadTriangles, segments * 6);
            Resize(ref wallTriangles, segments * 36 + (closed ? 0 : 24));
            float distance = 0f;
            for (int ring = 0; ring < rings; ring++)
            {
                int pointIndex = ring % points.Length;
                if (ring > 0) distance += Vector3.Distance(points[(ring - 1) % points.Length], points[pointIndex]);
                Vector3 forward = GetForward(points, pointIndex, closed);
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 up = Vector3.Cross(forward, right).normalized;
                WriteSection(ring * SectionVertices, points[pointIndex] + Vector3.up * verticalOffset,
                    right, up, distance / textureLength);
                if (ring >= segments) continue;
                int a = ring * SectionVertices;
                int b = a + SectionVertices;
                AddQuad(roadTriangles, ring * 6, a, b, a + 1, b + 1);
                for (int face = 0; face < 6; face++)
                {
                    int pair = 2 + face * 2;
                    AddQuad(wallTriangles, ring * 36 + face * 6, a + pair, b + pair, a + pair + 1, b + pair + 1);
                }
            }
            if (!closed)
            {
                WriteCaps(0, rings * SectionVertices, segments * 36, -GetForward(points, 0, false));
                WriteCaps((rings - 1) * SectionVertices, rings * SectionVertices + 8,
                    segments * 36 + 12, GetForward(points, points.Length - 1, false));
            }

            if (mesh == null)
            {
                mesh = new Mesh { name = "GameRoad (generated)", hideFlags = HideFlags.DontSave };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.indexFormat = vertexCount > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(roadTriangles, 0, false);
            mesh.SetTriangles(wallTriangles, 1, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshFilter.sharedMesh = mesh;
        }

        private void WriteSection(int start, Vector3 center, Vector3 right, Vector3 up, float v)
        {
            float half = roadWidth * .5f;
            Vector3 left = center - right * half;
            Vector3 rightEdge = center + right * half;
            Vector3 leftOuter = left - right * wallWidth;
            Vector3 rightOuter = rightEdge + right * wallWidth;
            Vector3 height = up * wallHeight;
            WritePair(start, left, rightEdge, up, v); // Floor.
            WritePair(start + 2, left + height, left, right, v); // Left inner.
            WritePair(start + 4, leftOuter + height, left + height, up, v); // Left top.
            WritePair(start + 6, leftOuter, leftOuter + height, -right, v); // Left outer.
            WritePair(start + 8, rightEdge, rightEdge + height, -right, v); // Right inner.
            WritePair(start + 10, rightEdge + height, rightOuter + height, up, v); // Right top.
            WritePair(start + 12, rightOuter + height, rightOuter, right, v); // Right outer.
        }

        private void WritePair(int i, Vector3 a, Vector3 b, Vector3 normal, float v)
        {
            vertices[i] = a; vertices[i + 1] = b;
            normals[i] = normals[i + 1] = normal;
            uvs[i] = new Vector2(0, v); uvs[i + 1] = new Vector2(1, v);
        }

        private void WriteCaps(int ring, int vertexStart, int triangleStart, Vector3 normal)
        {
            for (int side = 0; side < 2; side++)
            {
                int outer = side == 0 ? ring + 6 : ring + 13;
                int inner = side == 0 ? ring + 3 : ring + 8;
                int topOuter = side == 0 ? ring + 7 : ring + 12;
                int topInner = side == 0 ? ring + 2 : ring + 9;
                int i = vertexStart + side * 4;
                vertices[i] = vertices[outer]; vertices[i + 1] = vertices[inner];
                vertices[i + 2] = vertices[topOuter]; vertices[i + 3] = vertices[topInner];
                for (int j = 0; j < 4; j++)
                {
                    normals[i + j] = normal;
                    uvs[i + j] = new Vector2(j % 2, j / 2);
                }
                bool reverse = Vector3.Dot(Vector3.Cross(vertices[i + 2] - vertices[i], vertices[i + 1] - vertices[i]), normal) < 0;
                AddQuad(wallTriangles, triangleStart + side * 6, i, reverse ? i + 1 : i + 2,
                    reverse ? i + 2 : i + 1, i + 3);
            }
        }

        private static Vector3 GetForward(Vector3[] points, int index, bool closed)
        {
            int before = index == 0 ? (closed ? points.Length - 1 : 0) : index - 1;
            int after = index == points.Length - 1 ? (closed ? 0 : index) : index + 1;
            Vector3 forward = points[after] - points[before];
            if (forward.sqrMagnitude < 1e-10f) forward = points[after] - points[index];
            forward.Normalize();
            if (Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > .999f)
                throw new ArgumentException("Road tangent is vertical; this generator requires a board path.");
            return forward;
        }

        private static void AddQuad(int[] indices, int t, int a, int b, int c, int d)
        {
            indices[t] = a; indices[t + 1] = b; indices[t + 2] = c;
            indices[t + 3] = b; indices[t + 4] = d; indices[t + 5] = c;
        }

        private static void Resize<T>(ref T[] buffer, int count)
        {
            if (buffer == null || buffer.Length != count) buffer = new T[count];
        }

        private void ValidateDimensions()
        {
            if (!math.all(math.isfinite(new float3(roadWidth, wallWidth, wallHeight))) ||
                !math.all(math.isfinite(new float3(verticalOffset, textureLength, sampleDistance))) ||
                roadWidth <= 0 || wallWidth <= 0 || wallHeight <= 0 || textureLength <= 0 || sampleDistance <= 0)
                throw new InvalidOperationException("Road dimensions and UV length must be finite and positive.");
        }

        /// <summary>Reconstructed feedback: progress is normalized to 0..100.</summary>
        public void SetWarningByProgress(int progress)
        {
            if (meshRenderer == null) InitUI();
            if (wallColors == null) wallColors = new MaterialPropertyBlock();
            Color color = Color.Lerp(originalWallColor, Color.red, Mathf.Clamp01(progress * .01f));
            wallColors.SetColor(BaseColorId, color);
            wallColors.SetColor(ColorId, color);
            meshRenderer.SetPropertyBlock(wallColors, 1);
        }

        private void OnDestroy()
        {
            if (mesh == null) return;
            if (meshFilter != null && meshFilter.sharedMesh == mesh) meshFilter.sharedMesh = null;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
