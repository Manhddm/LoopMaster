using System;
using LoopMaster.Core.Actor.Path;
using UnityEngine;

namespace LoopMaster.Scripts.Map
{
    /// <summary>Samples absolute cubic Bezier handles from the original level schema.</summary>
    public static class GamePathSampler
    {
        public static Vector3[] Sample(GamePath path, float sectionDistance, int subdivision = 100)
        {
            if (path?.ControlPoints == null || path.ControlPoints.Count < 2)
                throw new FormatException("A path requires at least two control points.");
            if (float.IsNaN(sectionDistance) || float.IsInfinity(sectionDistance) || sectionDistance < 0)
                throw new FormatException("Path section distance must be finite and non-negative.");
            if (subdivision < 1 || subdivision > 4096)
                throw new ArgumentOutOfRangeException(nameof(subdivision));
            var controlPoints = path.ControlPoints;
            foreach (var point in controlPoints)
            {
                if (point == null || !IsFinite(point.Position) || !IsFinite(point.InTangent) || !IsFinite(point.OutTangent))
                    throw new FormatException("Path contains an invalid control point.");
            }
            bool isClose = path.IsCircle == 1;
            int count = controlPoints.Count;
            bool repeatedEnd = isClose && (controlPoints[0].Position - controlPoints[count - 1].Position).sqrMagnitude < .0000000001f;
            if (repeatedEnd) count--;
            if (count < 2)
                throw new FormatException("A path requires at least two distinct control points.");
            int segments = isClose ? count : count - 1;
            if ((long)segments * subdivision > 1000000)
                throw new FormatException("Path exceeds the sampling budget.");
            var samples = new Vector3[segments * subdivision + 1];
            var distances = new float[samples.Length];
            int cursor = 0;
            for (int segment = 0; segment < segments; segment++)
            {
                var start = controlPoints[segment];
                var end = repeatedEnd && segment == segments - 1
                    ? controlPoints[count]
                    : controlPoints[(segment + 1) % count];
                Vector3 startPosition = start.Position;
                Vector3 outgoingHandle = start.OutTangent;
                Vector3 incomingHandle = end.InTangent;
                Vector3 endPosition = end.Position;
                for (int j = 0; j < subdivision; j++)
                {
                    float normalizedTime = (float)j / subdivision;
                    float inverseTime = 1 - normalizedTime;
                    samples[cursor++] = inverseTime * inverseTime * inverseTime * startPosition
                                        + 3 * inverseTime * inverseTime * normalizedTime * outgoingHandle
                                        + 3 * inverseTime * normalizedTime * normalizedTime * incomingHandle
                                        + normalizedTime * normalizedTime * normalizedTime * endPosition;
                }
            }
            samples[cursor] = isClose ? samples[0] : controlPoints[count - 1].Position;
            for (int i = 1; i < samples.Length; i++) distances[i] = distances[i - 1] + Vector3.Distance(samples[i - 1], samples[i]);
            var totalLength = distances[distances.Length - 1];
            if (float.IsNaN(totalLength) || float.IsInfinity(totalLength) || totalLength <= .00001f)
                throw new FormatException("Path length must be finite and greater than zero.");
            float requestedSteps = totalLength / (sectionDistance > 0 ? sectionDistance : .2f);
            if (requestedSteps > 99999)
                throw new FormatException("Path exceeds the road sample budget.");
            int steps = Mathf.CeilToInt(requestedSteps);
            steps = Mathf.Max(isClose ? 3 : 1, steps);
            var points = new Vector3[isClose ? steps : steps + 1];
            float spacing = totalLength / steps;
            cursor = 1;
            for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
            {
                float distance = pointIndex * spacing;
                while (cursor < distances.Length - 1 && distances[cursor] < distance)
                    cursor++;
                float span = distances[cursor] - distances[cursor - 1];
                points[pointIndex] = Vector3.Lerp(samples[cursor - 1], samples[cursor],
                    span > 0 ? (distance - distances[cursor - 1]) / span : 0);
            }
            if (!isClose)
                points[points.Length - 1] = controlPoints[count - 1].Position;
            return points;
        }

        public static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x)
                && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
                && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

    }
}
