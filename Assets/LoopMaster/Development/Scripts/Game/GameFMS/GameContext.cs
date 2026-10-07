using System;
using LoopMaster.Core.Data;
using R3;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class GameContext
    {
        public LevelGameData LevelGameData { get; set; }
        public Action OnRetry { get; set; }
        public Action OnBackToLobby { get; set; }
        public ReactiveProperty<bool> IsBoosterBusy { get; } = new();
    }
}