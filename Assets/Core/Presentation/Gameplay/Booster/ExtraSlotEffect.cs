using System;
using LitMotion;
using LitMotion.Extensions;
using UnityEngine;

namespace Core.Presentation.Gameplay.Booster
{
    public sealed class ExtraSlotEffect : MonoBehaviour
    {
        [SerializeField] private RectTransform overlay;
        [SerializeField] private RectTransform flyingIcon;
        [SerializeField, Min(0.01f)] private float flyToCenterDuration = 0.27f;
        [SerializeField, Min(0f)] private float holdDuration = 0.1f;
        [SerializeField, Min(0.01f)] private float flyToHudDuration = 0.27f;

        private MotionHandle _sequence;
        private Action _impact, _complete, _cancel;
        public bool IsPlaying { get; private set; }

        public bool Play(Transform button, Transform progressBar, Action badge, Action impact, Action complete, Action cancel)
        {
            if (IsPlaying || !isActiveAndEnabled) return false;
            _impact = impact;
            _complete = complete;
            _cancel = cancel;
            IsPlaying = true;

            // All three points share the gameplay Canvas world space.
            var center = overlay.TransformPoint(overlay.rect.center);
            flyingIcon.position = button.position;
            // flyingIcon.localScale = Vector3.one * 0.4f;
            flyingIcon.gameObject.SetActive(true);

            _sequence = LSequence.Create()
                .Append(LMotion.Create(button.position, center, flyToCenterDuration)
                    .WithEase(Ease.OutBack).BindToPosition(flyingIcon))
                .Join(LMotion.Create(Vector3.one * 0.25f, Vector3.one, flyToCenterDuration/2)
                    .WithEase(Ease.Linear).BindToLocalScale(flyingIcon))
                .AppendInterval(holdDuration)
                .Append(LMotion.Create(center, progressBar.position, flyToHudDuration)
                    .WithEase(Ease.InBack).BindToPosition(flyingIcon))
                .Join(LMotion.Create(Vector3.one, Vector3.one * 0.25f, flyToHudDuration/2)
                    .WithEase(Ease.InBack).BindToLocalScale(flyingIcon))
                .Insert(0.13f, LMotion.Create(0f, 1f, 0f)
                    .WithOnComplete(badge).Bind(static _ => { }))
                .Run(builder => builder.WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .WithOnComplete(OnArrived));
            return true;
        }

        private void OnArrived()
        {
            flyingIcon.gameObject.SetActive(false);
            _impact?.Invoke();
            if (!IsPlaying) return;
            var callback = _complete;
            ClearPlayback();
            callback?.Invoke();
        }

        public void Cancel()
        {
            if (!IsPlaying) return;
            _sequence.TryCancel();
            var callback = _cancel;
            ClearPlayback();
            callback?.Invoke();
        }

        private void ClearPlayback()
        {
            IsPlaying = false;
            flyingIcon.gameObject.SetActive(false);
            _impact = _complete = _cancel = null;
        }

        private void OnDisable() => Cancel();
    }
}
