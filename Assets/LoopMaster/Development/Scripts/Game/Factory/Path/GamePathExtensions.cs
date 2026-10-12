using System;
using LoopMaster.Core.Actor.Path;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace LoopMaster.Development.Scripts.Game.Factory.Path
{
    public static class GamePathExtensions
    {
        public static Spline ToSpline(this GamePath path)
        {
            if (path?.ControlPoints == null || path.ControlPoints.Count < 2)
                throw new FormatException("A path requires at least two control points.");
            var points = path.ControlPoints;
            if (points.Count > 4096)
                throw new FormatException("Path exceeds the knot budget.");
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                if (point == null || !math.all(math.isfinite((float3)point.Position)) ||
                    !math.all(math.isfinite((float3)point.InTangent)) ||
                    !math.all(math.isfinite((float3)point.OutTangent)))
                    throw new FormatException("Path contains an invalid control point.");
            }

            bool closed = path.IsCircle == 1 || path.ControlPoints[0].Position ==  path.ControlPoints[^1].Position;
            bool repeatedEnd = closed &&
                (points[0].Position - points[points.Count - 1].Position).sqrMagnitude < 1e-10f;
            int count = repeatedEnd ? points.Count - 1 : points.Count;
            if (count < 2)
                throw new FormatException("A path requires at least two distinct control points.");

            var knots = new BezierKnot[count];
            for (int i = 0; i < count; i++)
            {
                var point = points[i];
                // JSON handles are absolute; Unity tangents are relative to each knot.
                var incoming = i == 0 && repeatedEnd ? points[points.Count - 1] : point;
                knots[i] = new BezierKnot(point.Position,
                    incoming.InTangent - point.Position,
                    point.OutTangent - point.Position, quaternion.identity);
            }
            // BezierKnot construction uses Broken tangents, preserving both source handles.
            var spline = new Spline(knots, closed);
            float length = spline.GetLength();
            if (!math.isfinite(length) || length <= .0001f)
                throw new FormatException("Path length must be finite and greater than zero.");
            return spline;
        }
        
    }
}
