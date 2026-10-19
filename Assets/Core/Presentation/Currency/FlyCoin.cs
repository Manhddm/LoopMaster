using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Core.Presentation.Currency
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class FlyCoin : MonoBehaviour
    {
        [BoxGroup("Tham Chiếu UI", CenterLabel = true)]
        [SerializeField, Required] private Image coinImage;
        [BoxGroup("Tham Chiếu UI")]
        [SerializeField] private CanvasGroup canvasGroup;
        [BoxGroup("Tham Chiếu UI")]
        [SerializeField] private Sprite[] sprites;

        [BoxGroup("1. Cảm Giác Xoay (Flipbook Feel)", CenterLabel = true)]
        [Tooltip("Khoảng thời gian đổi giữa các frame sprite xoay đồng xu")]
        [SerializeField, Range(0.005f, 0.1f)]
        private float frameInterval = 0.02f;

        [BoxGroup("2. Cảm Giác Bung Xu (Scatter Feel)", CenterLabel = true)]
        [Tooltip("Bán kính bung đồng xu ra xung quanh vị trí bắt đầu")]
        [SerializeField]
        private float scatterRadius = 15f;

        [BoxGroup("2. Cảm Giác Bung Xu (Scatter Feel)")]
        [Tooltip("Thời gian bung ra của đồng xu")]
        [SerializeField, Range(0.05f, 1f)]
        private float scatterDuration = 0.22f;

        [BoxGroup("2. Cảm Giác Bung Xu (Scatter Feel)")]
        [Tooltip("Đường cong nảy/bung")]
        [SerializeField]
        private Ease scatterEase = Ease.OutCubic;

        [BoxGroup("2. Cảm Giác Bung Xu (Scatter Feel)")]
        [Tooltip("Scale khi đồng xu vừa xuất hiện")]
        [SerializeField]
        private Vector3 startScale = new Vector3(0.35f, 0.35f, 0.35f);

        [BoxGroup("2. Cảm Giác Bung Xu (Scatter Feel)")]
        [Tooltip("Scale lớn nhất khi đồng xu bung ra")]
        [SerializeField]
        private Vector3 scatterScale = Vector3.one;

        [BoxGroup("3. Cảm Giác Bay Về Đích (Fly Feel)", CenterLabel = true)]
        [Tooltip("Thời gian bay từ điểm bung đến điểm đích trên HUD")]
        [SerializeField, Range(0.1f, 1.5f)]
        private float flyDuration = 0.45f;

        [BoxGroup("3. Cảm Giác Bay Về Đích (Fly Feel)")]
        [Tooltip("Đường cong gia tốc khi lao về HUD")]
        [SerializeField]
        private Ease flyEase = Ease.InBack;

        [BoxGroup("3. Cảm Giác Bay Về Đích (Fly Feel)")]
        [Tooltip("Scale khi đồng xu chạm vào icon HUD")]
        [SerializeField]
        private Vector3 endScale = new Vector3(0.65f, 0.65f, 0.65f);

        [BoxGroup("3. Cảm Giác Bay Về Đích (Fly Feel)")]
        [Tooltip("Độ cong võng của quỹ đạo Bezier (px). Càng lớn đường cong càng võng đẹp.")]
        [SerializeField, Range(-200f, 200f)]
        private float curveArc = 60f;

        [BoxGroup("4. Cảm Giác Đàn Xu (Burst Stagger)", CenterLabel = true)]
        [Tooltip("Độ trễ giữa từng đồng xu liên tiếp để tạo chuỗi bay nối đuôi nhau")]
        [SerializeField, Range(0.01f, 0.2f)]
        private float staggerDelay = 0.04f;

        [BoxGroup("Odin Preview & Test Feel", CenterLabel = true)]
        [Tooltip("Kéo Transform đích (ví dụ CoinHud) vào đây. Nếu để trống sẽ dùng Offset bên dưới.")]
        [SerializeField] private Transform previewTargetTransform;

        [BoxGroup("Odin Preview & Test Feel")]
        [Tooltip("Offset đích mặc định nếu không kéo Transform đích (ví dụ góc trên HUD)")]
        [SerializeField] private Vector3 previewTargetOffset = new Vector3(-350f, 750f, 0f);

        [BoxGroup("Odin Preview & Test Feel")]
        [Tooltip("Số lượng xu khi test bay cả đàn (Burst)")]
        [SerializeField, Range(1, 30)] private int previewBurstCount = 10;

        private RectTransform _rectTransform;
        private bool _isPlaying;
        private bool _isLoop = true;
        private int _frameIndex;
        private float _timer;

        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = transform as RectTransform);
        public CanvasGroup CanvasGroup => canvasGroup;
        public float FrameInterval => frameInterval;
        public float ScatterRadius => scatterRadius;
        public float ScatterDuration => scatterDuration;
        public float FlyDuration => flyDuration;
        public float StaggerDelay => staggerDelay;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            if (coinImage == null)
            {
                coinImage = GetComponent<Image>();
            }
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }
        }

        public void Play(bool isLoop = true, int startFrame = 0)
        {
            _isLoop = isLoop;
            _isPlaying = true;
            _timer = 0f;

            if (sprites != null && sprites.Length > 0)
            {
                _frameIndex = Mathf.Abs(startFrame) % sprites.Length;
                if (coinImage != null)
                {
                    coinImage.sprite = sprites[_frameIndex];
                }
            }
        }

        public void Stop()
        {
            _isPlaying = false;
        }

        public void SetFrame(int index)
        {
            if (sprites != null && sprites.Length > 0 && coinImage != null)
            {
                _frameIndex = Mathf.Clamp(index, 0, sprites.Length - 1);
                coinImage.sprite = sprites[_frameIndex];
            }
        }

        private void Update()
        {
            if (!_isPlaying || sprites == null || sprites.Length == 0 || coinImage == null)
                return;

            _timer += Time.unscaledDeltaTime;
            if (_timer < frameInterval)
                return;

            _timer -= frameInterval;
            _frameIndex++;
            if (_frameIndex >= sprites.Length)
            {
                if (_isLoop)
                {
                    _frameIndex = 0;
                }
                else
                {
                    _frameIndex = sprites.Length - 1;
                    _isPlaying = false;
                }
            }

            coinImage.sprite = sprites[_frameIndex];
        }

        /// <summary>
        /// Thực thi trọn vẹn quỹ đạo bay của 1 đồng xu từ vị trí xuất phát đến đích trên HUD.
        /// </summary>
        public async UniTask PlayFlyToTargetAsync(
            Vector3 startWorldPos,
            Transform targetTr,
            int index,
            int totalCount,
            Action onImpact = null,
            CancellationToken token = default)
        {
            Transform coinTr = transform;
            coinTr.SetAsLastSibling();
            coinTr.position = startWorldPos;
            coinTr.localScale = startScale;
            gameObject.SetActive(true);
            Play(true, index * 3);

            float angle = (index / (float)Mathf.Max(1, totalCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
            float radius = scatterRadius * UnityEngine.Random.Range(0.6f, 1.05f);

            Transform parentTr = coinTr.parent != null ? coinTr.parent : coinTr;
            Vector3 localStart = parentTr.InverseTransformPoint(startWorldPos);
            Vector3 localScatter = localStart + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            Vector3 scatterWorldPos = parentTr.TransformPoint(localScatter);

            // Pha 1: Bung ra xung quanh vị trí ban đầu
            var scatterPosTask = LMotion.Create(startWorldPos, scatterWorldPos, scatterDuration)
                .WithEase(scatterEase)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .BindToPosition(coinTr)
                .ToUniTask(token);

            var scatterScaleTask = LMotion.Create(startScale, scatterScale, scatterDuration)
                .WithEase(Ease.OutBack)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .BindToLocalScale(coinTr)
                .ToUniTask(token);

            await UniTask.WhenAll(scatterPosTask, scatterScaleTask);

            // Delay giữa các đồng xu để tạo chuỗi bay nối đuôi
            float delay = index * staggerDelay;
            if (delay > 0f)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(delay), ignoreTimeScale: true, cancellationToken: token);
            }

            Vector3 targetWorldPos = targetTr != null ? targetTr.position : (startWorldPos + previewTargetOffset);
            Vector3 midWorldPos = Vector3.Lerp(scatterWorldPos, targetWorldPos, 0.45f)
                + new Vector3(Mathf.Cos(angle) * curveArc, Mathf.Sin(angle) * curveArc * 0.4f + Mathf.Abs(curveArc), 0f);

            // Pha 2: Bay theo đường cong Bezier về phía HUD
            var flyPosTask = LMotion.Create(0f, 1f, flyDuration)
                .WithEase(flyEase)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .Bind(t =>
                {
                    if (coinTr == null) return;
                    float u = 1f - t;
                    Vector3 pos = (u * u * scatterWorldPos) + (2f * u * t * midWorldPos) + (t * t * targetWorldPos);
                    coinTr.position = pos;
                })
                .ToUniTask(token);

            var flyScaleTask = LMotion.Create(scatterScale, endScale, flyDuration)
                .WithEase(Ease.InQuad)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .BindToLocalScale(coinTr)
                .ToUniTask(token);

            await UniTask.WhenAll(flyPosTask, flyScaleTask);

            onImpact?.Invoke();
            Stop();
            gameObject.SetActive(false);
        }

        // ====================================================================
        // ODIN INSPECTOR PREVIEW & TEST CONTROLS
        // ====================================================================

        [ButtonGroup("Odin Preview & Test Feel/SpinGroup")]
        [Button("▶ Test Xoay Coin (Spin)", ButtonSizes.Medium)]
        [GUIColor(0.4f, 0.8f, 1f)]
        public void PreviewSpin()
        {
            if (coinImage == null) coinImage = GetComponent<Image>();
            Play(true);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                StartEditorSpinPreview();
            }
#endif
        }

        [ButtonGroup("Odin Preview & Test Feel/SpinGroup")]
        [Button("⏹ Dừng Xoay", ButtonSizes.Medium)]
        [GUIColor(1f, 0.5f, 0.5f)]
        public void StopPreviewSpin()
        {
            Stop();
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                StopEditorSpinPreview();
            }
#endif
        }

        [ButtonGroup("Odin Preview & Test Feel/FlyGroup")]
        [Button("🚀 Preview Bay 1 Xu", ButtonSizes.Large)]
        [GUIColor(0.3f, 1f, 0.5f)]
        public void PreviewSingleCoinFly()
        {
            StartFlyPreview(1);
        }

        [ButtonGroup("Odin Preview & Test Feel/FlyGroup")]
        [Button("💥 Preview Cả Đàn Xu (Burst)", ButtonSizes.Large)]
        [GUIColor(1f, 0.85f, 0.2f)]
        public void PreviewBurstCoinFly()
        {
            StartFlyPreview(Mathf.Max(1, previewBurstCount));
        }

        [Button("⏹ Dừng & Reset Preview", ButtonSizes.Medium)]
        [GUIColor(1f, 0.35f, 0.35f)]
        public void StopAndResetPreview()
        {
            Stop();
#if UNITY_EDITOR
            StopEditorPreview();
#endif
        }

        private void StartFlyPreview(int count)
        {
            if (coinImage == null) coinImage = GetComponent<Image>();
            if (sprites == null || sprites.Length == 0)
            {
                Debug.LogWarning("[FlyCoin] Chưa gán mảng sprites!");
                return;
            }

            Vector3 startPos = transform.position;
            Vector3 targetPos = previewTargetTransform != null
                ? previewTargetTransform.position
                : (transform.position + previewTargetOffset);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                StartEditorFlyPreview(count, startPos, targetPos);
                return;
            }
#endif
            PlayFlyPreviewPlayModeAsync(count, startPos, targetPos).Forget();
        }

        private async UniTaskVoid PlayFlyPreviewPlayModeAsync(int count, Vector3 startPos, Vector3 targetPos)
        {
            Vector3 originalLocalPos = transform.localPosition;
            Vector3 originalLocalScale = transform.localScale;

            List<FlyCoin> spawnedList = new();
            try
            {
                List<UniTask> tasks = new();
                for (int i = 0; i < count; i++)
                {
                    FlyCoin coin = (i == 0) ? this : Instantiate(this, transform.parent);
                    if (i > 0)
                    {
                        spawnedList.Add(coin);
                    }
                    int index = i;
                    tasks.Add(coin.PlayFlyToTargetAsync(startPos, previewTargetTransform, index, count, null, this.GetCancellationTokenOnDestroy()));
                }

                await UniTask.WhenAll(tasks);
                await UniTask.Delay(TimeSpan.FromSeconds(0.35f), ignoreTimeScale: true);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Debug.LogWarning($"[FlyCoin Preview] {ex.Message}");
            }
            finally
            {
                foreach (var clone in spawnedList)
                {
                    if (clone != null && clone.gameObject != null)
                    {
                        Destroy(clone.gameObject);
                    }
                }
                gameObject.SetActive(true);
                transform.localPosition = originalLocalPos;
                transform.localScale = originalLocalScale;
                Stop();
            }
        }

#if UNITY_EDITOR
        private struct EditorCoinState
        {
            public GameObject Instance;
            public RectTransform RectTr;
            public Image Img;
            public Vector3 StartPos;
            public Vector3 ScatterPos;
            public Vector3 TargetPos;
            public Vector3 MidPos;
            public float Delay;
            public int FrameIndex;
            public float FrameTimer;
            public bool Reached;
        }

        private static readonly List<EditorCoinState> _editorCoins = new();
        private static readonly List<GameObject> _editorClones = new();
        private static double _lastEditorTime;
        private static float _editorElapsedTime;
        private static bool _isEditorSpinning;
        private static bool _isEditorFlying;
        private static Vector3 _savedLocalPos;
        private static Vector3 _savedLocalScale;
        private static FlyCoin _activePreviewInstance;

        private void StartEditorSpinPreview()
        {
            _activePreviewInstance = this;
            _isEditorSpinning = true;
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private void StopEditorSpinPreview()
        {
            _isEditorSpinning = false;
            if (!_isEditorFlying)
            {
                EditorApplication.update -= OnEditorUpdate;
            }
        }

        private void StartEditorFlyPreview(int count, Vector3 startPos, Vector3 targetPos)
        {
            StopEditorPreview();

            _activePreviewInstance = this;
            _savedLocalPos = transform.localPosition;
            _savedLocalScale = transform.localScale;
            _editorCoins.Clear();
            _editorClones.Clear();
            _isEditorFlying = true;
            _editorElapsedTime = 0f;
            _lastEditorTime = EditorApplication.timeSinceStartup;

            for (int i = 0; i < count; i++)
            {
                GameObject go;
                RectTransform rt;
                Image img;

                if (i == 0)
                {
                    go = gameObject;
                    rt = transform as RectTransform;
                    img = coinImage;
                }
                else
                {
                    go = Instantiate(gameObject, transform.parent);
                    go.hideFlags = HideFlags.DontSave;
                    _editorClones.Add(go);
                    rt = go.GetComponent<RectTransform>();
                    img = go.GetComponent<Image>();
                }

                go.SetActive(true);
                rt.position = startPos;
                rt.localScale = startScale;

                float angle = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                float radius = scatterRadius * UnityEngine.Random.Range(0.6f, 1.05f);
                Vector3 scatterPos = startPos + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                Vector3 midPos = Vector3.Lerp(scatterPos, targetPos, 0.45f)
                    + new Vector3(Mathf.Cos(angle) * curveArc, Mathf.Sin(angle) * curveArc * 0.4f + Mathf.Abs(curveArc), 0f);

                _editorCoins.Add(new EditorCoinState
                {
                    Instance = go,
                    RectTr = rt,
                    Img = img,
                    StartPos = startPos,
                    ScatterPos = scatterPos,
                    TargetPos = targetPos,
                    MidPos = midPos,
                    Delay = i * staggerDelay,
                    FrameIndex = (i * 3) % Mathf.Max(1, sprites.Length),
                    FrameTimer = 0f,
                    Reached = false
                });
            }

            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
        }

        private static void StopEditorPreview()
        {
            _isEditorFlying = false;
            _isEditorSpinning = false;
            EditorApplication.update -= OnEditorUpdate;

            foreach (var clone in _editorClones)
            {
                if (clone != null)
                {
                    DestroyImmediate(clone);
                }
            }
            _editorClones.Clear();
            _editorCoins.Clear();

            if (_activePreviewInstance != null)
            {
                _activePreviewInstance.gameObject.SetActive(true);
                _activePreviewInstance.transform.localPosition = _savedLocalPos;
                _activePreviewInstance.transform.localScale = _savedLocalScale;
                _activePreviewInstance.Stop();
            }

            SceneView.RepaintAll();
        }

        private static void OnEditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = (float)(now - _lastEditorTime);
            _lastEditorTime = now;
            if (dt > 0.05f) dt = 0.05f;

            if (_isEditorSpinning && _activePreviewInstance != null && !_isEditorFlying)
            {
                _activePreviewInstance.UpdateFrameInEditor(dt);
                SceneView.RepaintAll();
            }

            if (!_isEditorFlying || _editorCoins.Count == 0 || _activePreviewInstance == null)
            {
                return;
            }

            _editorElapsedTime += dt;
            FlyCoin cfg = _activePreviewInstance;
            bool allFinished = true;

            for (int i = 0; i < _editorCoins.Count; i++)
            {
                var coin = _editorCoins[i];
                if (coin.Instance == null || coin.RectTr == null) continue;

                // Cập nhật hoạt ảnh xoay sprite
                coin.FrameTimer += dt;
                if (coin.FrameTimer >= cfg.frameInterval)
                {
                    coin.FrameTimer -= cfg.frameInterval;
                    if (cfg.sprites != null && cfg.sprites.Length > 0)
                    {
                        coin.FrameIndex = (coin.FrameIndex + 1) % cfg.sprites.Length;
                        if (coin.Img != null)
                        {
                            coin.Img.sprite = cfg.sprites[coin.FrameIndex];
                        }
                    }
                }

                float t = _editorElapsedTime;
                float scatterDur = cfg.scatterDuration;
                float flyDur = cfg.flyDuration;
                float startFlyTime = scatterDur + coin.Delay;
                float totalCoinTime = startFlyTime + flyDur;

                if (t < totalCoinTime)
                {
                    allFinished = false;
                }

                if (t <= scatterDur)
                {
                    // Pha 1: Bung
                    float p = Mathf.Clamp01(t / Mathf.Max(0.001f, scatterDur));
                    float easeP = EaseUtility.Evaluate(p, cfg.scatterEase);
                    coin.RectTr.position = Vector3.Lerp(coin.StartPos, coin.ScatterPos, easeP);
                    coin.RectTr.localScale = Vector3.Lerp(cfg.startScale, cfg.scatterScale, easeP);
                }
                else if (t < startFlyTime)
                {
                    // Chờ delay
                    coin.RectTr.position = coin.ScatterPos;
                    coin.RectTr.localScale = cfg.scatterScale;
                }
                else if (t < totalCoinTime)
                {
                    // Pha 2: Bay Bezier về HUD
                    float p = Mathf.Clamp01((t - startFlyTime) / Mathf.Max(0.001f, flyDur));
                    float easeP = EaseUtility.Evaluate(p, cfg.flyEase);
                    float u = 1f - easeP;
                    Vector3 pos = (u * u * coin.ScatterPos) + (2f * u * easeP * coin.MidPos) + (easeP * easeP * coin.TargetPos);
                    coin.RectTr.position = pos;
                    coin.RectTr.localScale = Vector3.Lerp(cfg.scatterScale, cfg.endScale, easeP);
                }
                else
                {
                    // Đã tới đích
                    coin.RectTr.position = coin.TargetPos;
                    coin.RectTr.localScale = Vector3.zero;
                    coin.Reached = true;
                }

                _editorCoins[i] = coin;
            }

            SceneView.RepaintAll();

            if (allFinished && _editorElapsedTime > 0.6f)
            {
                StopEditorPreview();
            }
        }

        private void UpdateFrameInEditor(float dt)
        {
            if (sprites == null || sprites.Length == 0 || coinImage == null) return;
            _timer += dt;
            if (_timer >= frameInterval)
            {
                _timer -= frameInterval;
                _frameIndex = (_frameIndex + 1) % sprites.Length;
                coinImage.sprite = sprites[_frameIndex];
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 startPos = transform.position;
            Vector3 targetPos = previewTargetTransform != null
                ? previewTargetTransform.position
                : (transform.position + previewTargetOffset);

            // Vẽ vòng tròn bung xu
            Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.65f);
            Gizmos.DrawWireSphere(startPos, scatterRadius);

            // Vẽ đường cong quỹ đạo bay dự kiến
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.75f);
            Vector3 midPos = Vector3.Lerp(startPos, targetPos, 0.45f) + new Vector3(0f, Mathf.Abs(curveArc), 0f);
            Vector3 prevPt = startPos;
            int segments = 16;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                float u = 1f - t;
                Vector3 pt = (u * u * startPos) + (2f * u * t * midPos) + (t * t * targetPos);
                Gizmos.DrawLine(prevPt, pt);
                prevPt = pt;
            }

            // Vẽ điểm đích
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.85f);
            Gizmos.DrawWireSphere(targetPos, 25f);
        }
#endif
    }
}
