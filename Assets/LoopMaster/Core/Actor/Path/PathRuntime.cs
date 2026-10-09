using System;
using UnityEngine;
using UnityEngine.Splines;

namespace LoopMaster.Core.Actor.Path
{
    public sealed class PathRuntime
    {
        private readonly Spline _spline;
        public int Capacity { get; }
        public int Occupied { get; internal set; }
        public int Reserved { get; internal set; }
        internal LoopMaster.Development.Scripts.Game.Boxs.Box EmittingBox;
        internal void Reset()
        {
            Occupied = Reserved = 0;
            EmittingBox = null;
        }
        public int Available => Capacity - Occupied - Reserved;
        public float Length { get; }
        public bool IsClosed => _spline.Closed;

        public PathRuntime(Spline spline, int capacity)
        {
            if (spline == null || spline.Count < 2 || capacity < 1)
                throw new ArgumentException("Path requires a spline and positive capacity.");
            Length = spline.GetLength();
            if (float.IsNaN(Length) || float.IsInfinity(Length) || Length <= .0001f)
                throw new ArgumentException("Path has no usable length.", nameof(spline));
            _spline = spline;
            Capacity = capacity;
            // Allocate/cache geometry during binding, not when the first slice moves.
            _spline.Warmup();
        }

        // Open level geometry also loops in the existing gameplay. Preserve that rule.
        public float Wrap(float distance) => Mathf.Repeat(distance, Length);

        public Vector3 GetPosition(float distance) =>
            (Vector3)SplineUtility.EvaluatePosition(_spline, Wrap(distance) / Length);

        public void GetPose(float distance, out Vector3 position, out Vector3 tangent)
        {
            SplineUtility.Evaluate(_spline, Wrap(distance) / Length,
                out var splinePosition, out var splineTangent, out _);
            position = (Vector3)splinePosition;
            tangent = (Vector3)splineTangent;
        }

        public float Project(Vector3 position, out float squaredDistance)
        {
            SplineUtility.GetNearestPoint(_spline, position,
                out _, out float t, resolution: 16, iterations: 3);
            Vector3 nearest = (Vector3)SplineUtility.EvaluatePosition(_spline, t);
            squaredDistance = (position - nearest).sqrMagnitude;
            // Refine the approximate native parameter against the actual curve.
            // This is a bind-time query, never part of per-slice movement.
            for (int i = 0; i < 4; i++)
            {
                Vector3 tangent = (Vector3)SplineUtility.EvaluateTangent(_spline, t);
                if (tangent.sqrMagnitude <= 1e-10f) break;
                float correction = Vector3.Dot(position - nearest, tangent.normalized) / Length;
                if (Mathf.Abs(correction) <= 1e-7f) break;
                float candidate = _spline.Closed ? Mathf.Repeat(t + correction, 1f) : Mathf.Clamp01(t + correction);
                Vector3 candidatePosition = (Vector3)SplineUtility.EvaluatePosition(_spline, candidate);
                float candidateSquared = (position - candidatePosition).sqrMagnitude;
                if (candidateSquared >= squaredDistance) break;
                t = candidate;
                nearest = candidatePosition;
                squaredDistance = candidateSquared;
            }
            return Wrap(t * Length);
        }
    }
}
