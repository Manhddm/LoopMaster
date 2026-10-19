using System;
using LoopMaster.Core.Actor.Path;
using Unity.Mathematics;
using UnityEngine;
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

            Vector3 p0 = points[0].Position;
            Vector3 pEnd = points[points.Count - 1].Position;
            float dx = p0.x - pEnd.x;
            float dz = p0.z - pEnd.z;
            float sqrDistXZ = dx * dx + dz * dz;
            float sqrDist3D = (p0 - pEnd).sqrMagnitude;

            bool closed = path.IsCircle == 1 || path.ControlPoints[0].Position == path.ControlPoints[^1].Position;
            // Dữ liệu float từ file JSON thường có sai số làm tròn (đặc biệt ở trục Y),
            // nên nếu đường khép kín có điểm đầu và điểm cuối gần nhau (sqrDist < 0.05 hoặc XZ < 0.01)
            // thì điểm cuối chắc chắn là điểm lặp lại để đóng vòng.
            bool repeatedEnd = closed && (sqrDist3D < 0.05f || sqrDistXZ < 0.01f);
            int count = repeatedEnd ? points.Count - 1 : points.Count;
            if (count < 2)
                throw new FormatException("A path requires at least two distinct control points.");

            var knots = new BezierKnot[count];
            for (int i = 0; i < count; i++)
            {
                var point = points[i];
                // JSON handles are absolute; Unity tangents are relative to each knot.
                var incoming = i == 0 && repeatedEnd ? points[points.Count - 1] : point;
                Vector3 position = point.Position;
                if (i == 0 && repeatedEnd && Mathf.Abs(position.y - incoming.Position.y) < 0.1f)
                    position.y = incoming.Position.y;

                knots[i] = new BezierKnot(position,
                    incoming.InTangent - position,
                    point.OutTangent - position, quaternion.identity);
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
