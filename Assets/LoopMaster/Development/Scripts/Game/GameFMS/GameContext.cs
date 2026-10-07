using System;
using R3;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class GameContext
    {
        public Action OnRetry { get; set; }
        public Action OnBackToLobby { get; set; }
        public ReactiveProperty<bool> IsBoosterBusy { get; } = new();
    }
}