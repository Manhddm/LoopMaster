using System;

namespace LoopMaster.Development.Scripts.Util
{
    public class GameConfig
    {
        public const int MAX_ENERGY = 5;
        public const int RESTORE_ENERGY = 1;
        public const int LEVEL_BACK_TO_LOBBY = 5;
        public const int WIN_COIN_REWARD = 20;
        
        public static readonly TimeSpan EnergyRestoreTimeSpan = TimeSpan.FromMinutes(30);

        public const string DEFAULT_POSITION = "other";
        public const string WIN_CLAIM_POSITION = "win_level";

        public const int ADD_EXTRA_SLOT_FROM_REVICE = 2;
    }
}