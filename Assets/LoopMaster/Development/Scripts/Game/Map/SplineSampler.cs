using UnityEngine;
using UnityEngine.Splines;
using System;
using Unity.Mathematics;
namespace LoopMaster.Development.Scripts.Game.Map
{
    public static class SplineSampler
    {
        private const int MaxSamples = 100000;

        public static int GetSampleCount(Spline spline, float sampleDistance = .2f)
        {
            if (spline == null || spline.Count < 2)
            {
                throw new ArgumentException("Spline must have at least 2 points.");
            }
            if (!math.isfinite(sampleDistance) || sampleDistance < 0)
                throw new ArgumentOutOfRangeException(nameof(sampleDistance));
            float length = spline.GetLength();
            if (!math.isfinite(length) || length <= .0001f)
                throw new ArgumentException("Spline has no usable length.", nameof(spline));
            float requestedSteps = length / (sampleDistance > 0 ? sampleDistance : .2f);
            if (!math.isfinite(requestedSteps) || requestedSteps > MaxSamples - 1)
                throw new ArgumentException("Spline exceeds the road sample budget.", nameof(sampleDistance));
            int steps = Mathf.Max(spline.Closed ? 3 : 1, Mathf.CeilToInt(requestedSteps));
            return spline.Closed ? steps : steps + 1;
        }

        /// <summary>Build-time mesh samples. Movement evaluates the spline directly.</summary>
        public static Vector3[] Sample(Spline spline, float sampleDistance = .2f)
        {
            int count = GetSampleCount(spline, sampleDistance);
            int steps = spline.Closed ? count : count - 1;
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
                points[i] = (Vector3)SplineUtility.EvaluatePosition(spline, (float)i / steps);
            return points;
        }
        
    }
}
