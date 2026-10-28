using System;
using System.Collections.Generic;
using System.Threading;
using Core.Presentation.Energy;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;

namespace Core.Presentation.Currency
{
    public class CurrencyEndgameActivity : Activity<CurrencyEndGameViewState>
    {
        [Header("Views")]
        [SerializeField] private CurrencyView goldView;
        [SerializeField] private EnergyView energyView;

        [Header("Hiệu Ứng Fly Coin")]
        [SerializeField] private FlyCoin flyCoinPrefab;
        [SerializeField] private RectTransform flyCoinContainer;
        [SerializeField, Min(1)] private int defaultFlyCoinCount = 10;

        private readonly List<FlyCoin> _coinPool = new();
        private DisposableBag _bag;

        public CurrencyView GoldView => goldView;
        public EnergyView EnergyView => energyView;

        protected override void Awake()
        {
            base.Awake();
#if UNITY_EDITOR
            if (flyCoinPrefab == null)
            {
                flyCoinPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<FlyCoin>("Assets/LoopMaster/Development/Content/Common/Prefab/FlyCoin.prefab");
            }
#endif
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (flyCoinPrefab == null)
            {
                flyCoinPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<FlyCoin>("Assets/LoopMaster/Development/Content/Common/Prefab/FlyCoin.prefab");
            }
        }
#endif

        public override UniTask InitializeState(CurrencyEndGameViewState state, Memory<object> args)
        {
            if (energyView != null)
            {
                energyView.gameObject.SetActive(state.CanShowEnergy);
            }
            return UniTask.CompletedTask;
        }

        public void HoldGoldAutoUpdate(bool hold)
        {
            if (goldView != null)
            {
                goldView.SetHoldAutoUpdate(hold);
            }
        }

        public async UniTask PlayFlyCoinsAsync(
            Vector3 startWorldPos,
            int count = -1,
            CancellationToken token = default)
        {
            if (goldView == null)
            {
                return;
            }

            int coinCount = count > 0 ? count : defaultFlyCoinCount;

            // Nếu không có prefab FlyCoin thì fallback cập nhật số tiền trực tiếp
            if (flyCoinPrefab == null)
            {
                await goldView.UpdateCurrentAmountAsync(0.5f);
                return;
            }

            Transform targetTr = goldView.IconTransform;
            Transform parent = flyCoinContainer != null ? flyCoinContainer : (transform as RectTransform);
            if (parent != null)
            {
                startWorldPos.z = parent.position.z;
            }

            EnsureCoinPool(coinCount);

            var tasks = new List<UniTask>(coinCount + 1);
            bool firstImpacted = false;

            for (int i = 0; i < coinCount; i++)
            {
                FlyCoin coin = _coinPool[i];
                int coinIndex = i;
                tasks.Add(AnimateSingleCoinAsync(coin, coinIndex, coinCount, startWorldPos, targetTr, () =>
                {
                    goldView.PlayReceiveImpact();
                    if (!firstImpacted)
                    {
                        firstImpacted = true;
                        tasks.Add(goldView.UpdateCurrentAmountAsync(0.55f));
                    }
                }, token));
            }

            await UniTask.WhenAll(tasks);
            await UniTask.Delay(TimeSpan.FromSeconds(0.25f), ignoreTimeScale: true, cancellationToken: token);
        }

        private async UniTask AnimateSingleCoinAsync(
            FlyCoin coin,
            int index,
            int totalCount,
            Vector3 startWorldPos,
            Transform targetTr,
            Action onImpact,
            CancellationToken token)
        {
            if (coin == null)
                return;

            await coin.PlayFlyToTargetAsync(startWorldPos, targetTr, index, totalCount, onImpact, token);
        }

        private void EnsureCoinPool(int requiredCount)
        {
            Transform parent = flyCoinContainer != null ? flyCoinContainer : transform;
            while (_coinPool.Count < requiredCount)
            {
                FlyCoin instance = Instantiate(flyCoinPrefab, parent);
                instance.gameObject.SetActive(false);
                _coinPool.Add(instance);
            }
        }

        public override void DidExit(Memory<object> args)
        {
            _bag.Clear();
            ResetCoinPool();
        }

        private void ResetCoinPool()
        {
            for (int i = 0; i < _coinPool.Count; i++)
            {
                if (_coinPool[i] != null)
                {
                    _coinPool[i].Stop();
                    _coinPool[i].gameObject.SetActive(false);
                }
            }
        }

        protected override void OnDestroy()
        {
            _bag.Dispose();
            for (int i = 0; i < _coinPool.Count; i++)
            {
                if (_coinPool[i] != null && _coinPool[i].gameObject != null)
                {
                    Destroy(_coinPool[i].gameObject);
                }
            }
            _coinPool.Clear();
        }
    }
}
