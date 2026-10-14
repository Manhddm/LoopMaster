using System;
using Core.Presentation.Lobby.Home;
using Core.Presentation.Lobby.Shop;
using Cysharp.Threading.Tasks;
using UnityEngine;
using ZBase.UnityScreenNavigator.Core.Sheets;
using ZBase.UnityScreenNavigator.Core.Views;
using ZBase.UnityScreenNavigator.Core;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyTabGroup : MonoBehaviour
    {
        [SerializeField] private SheetContainer sheetContainer;
        private readonly int[] _sheetIds = new int[2];
        public bool IsReady { get; private set; }
        public bool IsInTransition => sheetContainer.IsInTransition;

        public async UniTask InitializeAsync(Action<HomeSheet> homeLoaded, Action<ShopSheet> shopLoaded)
        {
            _sheetIds[0] = await sheetContainer.RegisterAsync<ShopSheet>(new SheetOptions("ShopSheet",
                (_, sheet, _) => shopLoaded((ShopSheet)sheet), poolingPolicy: PoolingPolicy.DisablePooling));
            _sheetIds[1] = await sheetContainer.RegisterAsync<HomeSheet>(new SheetOptions("HomeSheet",
                (_, sheet, _) => homeLoaded((HomeSheet)sheet), poolingPolicy: PoolingPolicy.DisablePooling));
            await sheetContainer.ShowAsync(_sheetIds[1], false);
            IsReady = true;
        }

        public async UniTask<bool> SelectAsync(int index)
        {
            if (!IsReady || IsInTransition || index < 0 || index >= _sheetIds.Length) return false;
            if (sheetContainer.ActiveSheetId != _sheetIds[index])
                await sheetContainer.ShowAsync(_sheetIds[index], false);
            return true;
        }
    }
}
