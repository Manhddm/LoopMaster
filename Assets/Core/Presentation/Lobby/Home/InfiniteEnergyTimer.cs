using System;
using Core.Utility;
using TMPro;
using UnityEngine;

namespace Core.Presentation.Lobby.Home
{
    public class InfiniteEnergyTimer : MonoBehaviour
    {
        [SerializeField] private TMP_Text timerText;

        public void UpdateTimer(TimeSpan time)
        {
            timerText.text = time.TimeFormatSimple();
        }
    }
}