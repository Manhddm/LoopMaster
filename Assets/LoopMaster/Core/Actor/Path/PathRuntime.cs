using System;
using UnityEngine;

namespace LoopMaster.Core.Actor.Path
{
    public sealed class PathRuntime
    {
        private readonly Vector3[] _points;
        private readonly float[] _distances;
        public int Capacity { get; }
        public int Occupied { get; internal set; }
        public int Reserved { get; internal set; }
        internal int EmittingBoxId = -1;
        public int Available => Capacity - Occupied - Reserved;
        public float Length { get; }
        public bool IsClosed { get; }

        public PathRuntime(Vector3[] points, bool closed, int capacity)
        {
            if (points == null || points.Length < 2 || capacity < 1)
                throw new ArgumentException("Path requires points and a positive capacity.");
            _points = points;
            IsClosed = closed;
            Capacity = capacity;
            _distances = new float[closed ? points.Length + 1 : points.Length];
            for (int i = 1; i < _distances.Length; i++)
                _distances[i] = _distances[i - 1] + Vector3.Distance(points[i - 1], points[i % points.Length]);
            Length = _distances[_distances.Length - 1];
            if (float.IsNaN(Length) || float.IsInfinity(Length) || Length <= .0001f)
                throw new ArgumentException("Path has no usable length.");
        }

        public float Wrap(float distance) => Mathf.Repeat(distance, Length);

        public Vector3 GetPosition(float distance)
        {
            distance = Wrap(distance);
            int low = 0, high = _distances.Length - 1;
            while (high - low > 1)
            {
                int middle = (low + high) >> 1;
                if (_distances[middle] <= distance) low = middle;
                else high = middle;
            }
            float length = _distances[high] - _distances[low];
            return Vector3.Lerp(_points[low], _points[high % _points.Length],
                length > 0 ? (distance - _distances[low]) / length : 0);
        }

        public float Project(Vector3 position, out float squaredDistance)
        {
            squaredDistance = float.MaxValue;
            float best = 0;
            for (int i = 1; i < _distances.Length; i++)
            {
                Vector3 start = _points[i - 1], delta = _points[i % _points.Length] - start;
                float t = delta.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(position - start, delta) / delta.sqrMagnitude) : 0;
                float distance = (position - (start + delta * t)).sqrMagnitude;
                if (distance >= squaredDistance) continue;
                squaredDistance = distance;
                best = _distances[i - 1] + (_distances[i] - _distances[i - 1]) * t;
            }
            return Wrap(best);
        }
    }
}
