using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LitMotion;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Util
{
    /// <summary>
    /// Gom các Tween dùng chung về một chỗ. Tween UI/feedback luôn chạy unscaled để không bị đơ
    /// khi Time.timeScale = 0 (pause hoặc pha chậm dần để thua).
    /// </summary>
    public static class MotionHelper
    {
        /// <summary>Scale Transform từ giá trị hiện tại về <paramref name="to"/>; await được.</summary>
        public static UniTask ScaleAsync(Transform target, Vector3 to, float duration, Ease ease,
            CancellationToken cancellationToken = default)
        {
            if (target == null) return UniTask.CompletedTask;
            return LMotion.Create(target.localScale, to, duration)
                .WithEase(ease)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .Bind(target, static (scale, tr) =>
                {
                    if (tr != null) tr.localScale = scale;
                })
                .ToUniTask(cancellationToken);
        }

        /// <summary>Tween một giá trị float kèm callback; trả handle để người gọi tự huỷ.</summary>
        public static MotionHandle Fade(float from, float to, float duration, Ease ease,
            Action<float> onValue, Action onComplete = null)
        {
            var builder = LMotion.Create(from, to, duration)
                .WithEase(ease)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale);
            if (onComplete != null) builder = builder.WithOnComplete(onComplete);
            return builder.Bind(onValue);
        }

        /// <summary>
        /// Tween Time.timeScale. Luôn dùng unscaled scheduler để chính tween không tự làm chậm mình.
        /// </summary>
        public static MotionHandle TimeScaleTo(float from, float to, float duration)
        {
            return LMotion.Create(from, to, duration)
                .WithEase(Ease.Linear)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .Bind(static value => Time.timeScale = value);
        }
    }
}
