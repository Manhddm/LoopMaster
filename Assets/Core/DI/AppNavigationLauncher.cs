using Core.Presentation.Shared;
using UnityEngine;
using VContainer;
using ZBase.UnityScreenNavigator.Core;

namespace Core.DI
{
    public class AppNavigationLauncher : UnityScreenNavigatorLauncher
    {
        [Inject] private TransitionService _transitionService;

        protected override void OnPostCreateContainers()
        {
            UnityScreenNavigatorSettings.Initialize();
            var rootCanvas = GetComponent<Canvas>(); 
            _transitionService.FindContainer(this, rootCanvas);
        }
    }
}
