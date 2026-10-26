using System;
using Cysharp.Threading.Tasks;
using JSAM;
using TMPro;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    /// <summary>
    /// Lớp phủ băng của khay số (BoxNumLock): hiển thị số lần hoàn thành còn lại và phá vỡ lớp vỏ
    /// khi chỉ số chạm 0. Luật khóa nằm ở <see cref="Box"/>, lớp này chỉ lo hình ảnh.
    /// </summary>
    public class BoxNumLock : MonoBehaviour
    {
        [Header("Hiển thị")]
        [SerializeField] private TMP_Text countText;
        [SerializeField] private GameObject counterRoot;
        [SerializeField] private GameObject iceRoot;
        [SerializeField] private Canvas canvas;

        [Header("Vỡ băng")]
        [SerializeField] private ParticleSystem[] breakParticles;
        [SerializeField] private float breakDelay = 0.8f;

        public int BoxId { get; private set; } = -1;
        public int Count { get; private set; }
        public bool IsBroken { get; private set; }
        public Canvas Canvas => canvas;

        public void Bind(int boxId, int count)
        {
            BoxId = boxId;
            SetCount(count);
        }

        public void SetCount(int count)
        {
            Count = Mathf.Max(0, count);
            countText.text = Count.ToString();
        }

        public void Break() => BreakAsync().Forget();

        private async UniTaskVoid BreakAsync()
        {
            if (IsBroken) return;
            IsBroken = true;

            // Ẩn vỏ băng + bảng số, để lại các hệ hạt đã đặt sẵn trong prefab chạy hiệu ứng vỡ.
            if (counterRoot != null) counterRoot.SetActive(false);
            if (iceRoot != null) iceRoot.SetActive(false);
            if (breakParticles != null)
            {
                for (int i = 0; i < breakParticles.Length; i++)
                    if (breakParticles[i] != null) breakParticles[i].Play();
            }
            // AudioManager là optional: có thể chưa tồn tại trong EditMode test / scene không có audio.
            if (AudioManager.Instance != null) AudioManager.PlaySound(LoopMasterAudioSounds.snow_blast);

            // Không dùng scaled time: overlay phải biến mất kể cả khi game đang pause/chậm dần để thua.
            await UniTask.Delay(TimeSpan.FromSeconds(breakDelay), DelayType.UnscaledDeltaTime,
                cancellationToken: this.GetCancellationTokenOnDestroy());

            gameObject.SetActive(false);
        }
    }
}
