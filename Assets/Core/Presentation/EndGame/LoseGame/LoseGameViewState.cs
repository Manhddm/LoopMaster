using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.EndGame.LoseGame
{
    public class LoseGameViewState : ViewState
    {
        public ReactiveProperty<int> ReviveGoldAmount { get; } = new ();
        public ReactiveCommand WatchAdsCommand { get; } = new();
        public ReactiveCommand SpendGoldCommand { get; } = new();
        public ReactiveCommand CloseCommand { get; } = new();
        public ReactiveProperty<bool> EnableContinueGroup { get; } = new(true);
        public ReactiveProperty<bool> CanShowWatchAdsButton { get; } = new();
        // public ReactiveProperty<float> ReviveTime { get; } = new();
        // public ReactiveCommand<ShopItemMetadata> PurchaseBundleCommand { get; } = new();
        // public ShopItemMetadata ReviveBundleMetadata { get; set; }
    }
}