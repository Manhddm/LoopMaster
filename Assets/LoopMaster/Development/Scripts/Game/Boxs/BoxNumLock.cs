using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using JSAM;
using LitMotion;
using LoopMaster.Development.Scripts.Util;
using TMPro;
using UnityEngine;
using DelayType = Cysharp.Threading.Tasks.DelayType;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    /// <summary>
    /// Lớp phủ băng của khay số (BoxNumLock): hiển thị số lần hoàn thành còn lại, chạy hiệu ứng
    /// hạt băng nhỏ khi giảm điểm và phá vỡ lớp vỏ khi chỉ số chạm 0. Luật khóa nằm ở <see cref="Box"/>.
    /// </summary>
    public class BoxNumLock : MonoBehaviour
    {
        private const float StepDelaySeconds = 0.45f;
        private const float ScaleUpDuration = 0.20f;
        private const float ScaleHoldDelay = 0.02f;
        private const float ScaleDownDuration = 0.10f;
        private const float ScaleSettleDuration = 0.10f;
        private const float UnlockParticleDelay = 0.30f;
        private const float UnlockHideShellDelay = 0.05f;
        private const float UnlockDeactivateDelay = 0.90f;

        private static readonly Vector3 ScaleUpTarget = new Vector3(1.85f, 1.85f, 1.85f);
        private static readonly Vector3 ScaleDownTarget = new Vector3(0.80f, 0.80f, 0.80f);

        [Header("Hiển thị")]
        [SerializeField] private TMP_Text countText;
        [SerializeField] private GameObject counterRoot;
        [SerializeField] private GameObject iceRoot;
        [SerializeField] private Canvas canvas;

        [Header("Hiệu ứng hạt (Particle)")]
        [SerializeField] private ParticleSystem decParticle;
        [SerializeField] private ParticleSystem unlockParticle;
        [SerializeField] private ParticleSystem[] breakParticles;
        [SerializeField] private float breakDelay = 0.8f;

        private CancellationTokenSource _stateCts;

        public int BoxId { get; private set; } = -1;
        public int Count { get; private set; }
        public bool IsBroken { get; private set; }
        public Canvas Canvas => canvas;

        private void Awake()
        {
            Debug.Assert(countText != null, $"[BoxNumLock] countText chưa được gán trên {name}!", this);
            Debug.Assert(counterRoot != null, $"[BoxNumLock] counterRoot chưa được gán trên {name}!", this);
            Debug.Assert(iceRoot != null, $"[BoxNumLock] iceRoot chưa được gán trên {name}!", this);
            Debug.Assert(decParticle != null, $"[BoxNumLock] decParticle (IceCubeSmall) chưa được gán trên {name}!", this);
            Debug.Assert(unlockParticle != null, $"[BoxNumLock] unlockParticle (IceCube) chưa được gán trên {name}!", this);
        }

        private void OnDestroy()
        {
            CancelStateAnimation();
        }

        public void Bind(int boxId, int count)
        {
            CancelStateAnimation();
            BoxId = boxId;
            IsBroken = false;
            Count = Mathf.Max(0, count);
            countText.text = Count.ToString();
            countText.transform.localScale = Vector3.one;
            counterRoot.SetActive(true);
            iceRoot.SetActive(true);
        }

        public void SetCount(int count)
        {
            int nextCount = Mathf.Max(0, count);
            if (nextCount == Count) return;

            bool decreased = nextCount < Count;
            Count = nextCount;

            if (decreased && gameObject.activeInHierarchy)
            {
                PlayUpdateLockStateAsync(Count).Forget();
            }
            else
            {
                CancelStateAnimation();
                countText.text = Count.ToString();
                countText.transform.localScale = Vector3.one;
            }
        }

        public void Break() => BreakAsync().Forget();

        private async UniTaskVoid PlayUpdateLockStateAsync(int targetCount)
        {
            CancelStateAnimation();
            _stateCts = CancellationTokenSource.CreateLinkedTokenSource(this.GetCancellationTokenOnDestroy());
            CancellationToken token = _stateCts.Token;

            await UniTask.Delay(TimeSpan.FromSeconds(StepDelaySeconds), DelayType.UnscaledDeltaTime,
                cancellationToken: token);

            countText.text = targetCount.ToString();
            Transform textTr = countText.transform;
            await MotionHelper.ScaleAsync(textTr, ScaleUpTarget, ScaleUpDuration, Ease.OutQuad, token);

            await UniTask.Delay(TimeSpan.FromSeconds(ScaleHoldDelay), DelayType.UnscaledDeltaTime,
                cancellationToken: token);

            await MotionHelper.ScaleAsync(textTr, ScaleDownTarget, ScaleDownDuration, Ease.InQuad, token);

            decParticle.gameObject.SetActive(true);
            decParticle.Play(true);

            await MotionHelper.ScaleAsync(textTr, Vector3.one, ScaleSettleDuration, Ease.OutQuad, token);
        }

        private async UniTaskVoid BreakAsync()
        {
            if (IsBroken) return;
            IsBroken = true;

            CancellationToken token = this.GetCancellationTokenOnDestroy();

            // Khớp chuẩn nhịp bản gốc (BoxNumLock::UnLock): chờ 0.45s, phát SFX snow_blast,
            // chờ tiếp 0.30s (đúng nhịp chữ số vừa đập xuống 0.8x), nổ hạt vỡ băng lớn (IceCube),
            // sau 0.05s mới tắt vỏ băng + bảng số, rồi chờ 0.90s cho hạt bay hết trước khi tắt object.
            await UniTask.Delay(TimeSpan.FromSeconds(StepDelaySeconds), DelayType.UnscaledDeltaTime,
                cancellationToken: token);

            // AudioManager là optional: có thể chưa tồn tại trong EditMode test / scene không có audio.
            if (AudioManager.Instance != null) AudioManager.PlaySound(LoopMasterAudioSounds.snow_blast);

            await UniTask.Delay(TimeSpan.FromSeconds(UnlockParticleDelay), DelayType.UnscaledDeltaTime,
                cancellationToken: token);

            if (unlockParticle != null)
            {
                unlockParticle.gameObject.SetActive(true);
                unlockParticle.Play(true);
            }
            else if (breakParticles != null)
            {
                // Fallback an toàn nếu prefab cũ chưa gán unlockParticle riêng.
                for (int i = 0; i < breakParticles.Length; i++)
                    if (breakParticles[i] != null) breakParticles[i].Play();
            }

            await UniTask.Delay(TimeSpan.FromSeconds(UnlockHideShellDelay), DelayType.UnscaledDeltaTime,
                cancellationToken: token);

            counterRoot.SetActive(false);
            iceRoot.SetActive(false);

            await UniTask.Delay(TimeSpan.FromSeconds( Mathf.Max(UnlockDeactivateDelay, breakDelay)),
                DelayType.UnscaledDeltaTime, cancellationToken: token);

            gameObject.SetActive(false);
        }

        private void CancelStateAnimation()
        {
            if (_stateCts != null)
            {
                _stateCts.Cancel();
                _stateCts.Dispose();
                _stateCts = null;
            }
        }
    }
}
