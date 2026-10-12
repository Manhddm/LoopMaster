using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using TMPro;
using UnityEngine;

namespace LoopMaster.Development.Scripts.UI.Gameplay
{
    public class GameplayScreen : Screen<GameplayScreenState>
    {
        [SerializeField] private TMP_Text textCurrentLevel;
        
        public override UniTask InitializeState(GameplayScreenState state, Memory<object> args)
        {
            textCurrentLevel.text = $"{state.CurrentLevel}";
            return UniTask.CompletedTask;
        }
    }
}