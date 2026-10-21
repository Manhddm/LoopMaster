using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion.Animation;
using MXEngine.MXEngine.MVP;
using R3;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Lobby.Navigators
{
    public class NavigatorView : AppView<NavigatorViewState>
    {
        [SerializeField] private Button selectButton;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private bool isScale = true;
        [ShowIf("isScale", true),SerializeField] private RectTransform iconRect;
        [ShowIf("isScale", true),SerializeField] private LitMotionAnimation zoomAnimation;
        
        protected override UniTask Initialize(NavigatorViewState state)
        {
            selectButton.SubscribeToCommand(state.SwitchCommand, () => "navigator")
                .AddTo(this);
            state.IsSelected
                .Index()
                .Subscribe(_ =>
                {
                    if (isScale)
                    {
                        PlaySelector(_);
                    }
                })
                .AddTo(this);
            return UniTask.CompletedTask;
        }

        private void PlaySelector((int Index, bool IsSelected) obj)
        {
            bool isPlayAnimation = obj.Index != 0;
            bool isSelected = obj.IsSelected;
            PlaySelector(isSelected);
        }

        [Button]
        public void PlaySelector(bool isSelected)
        {
            if (isSelected)
            {
                titleText.gameObject.SetActive(true);
                zoomAnimation.Restart();
            }
            else
            {
                titleText.gameObject.SetActive(false);
                zoomAnimation.Stop();
            }
        }
    }
}