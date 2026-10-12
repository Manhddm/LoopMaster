using LoopMaster.DI;
using UnityEngine;
using VContainer;

namespace Core.DI
{
    [CreateAssetMenu(fileName = "UINavigatorInstaller", menuName = "ModuleInstaller/UINavigatorInstaller")]
    public class UINavigatorInstaller : ScriptableObject, IModuleInstaller
    {
        [SerializeField] private AppNavigationLauncher navigationLauncher;

        public void Register(IContainerBuilder builder)
        {
            builder.RegisterBuildCallback(CreateLauncher);
        }

        private void CreateLauncher(IObjectResolver resolver)
        {
            var appNavigationLauncher = Instantiate(navigationLauncher);
            appNavigationLauncher.name = "AppNavigationLauncher";
            //DontDestroyOnLoad(appNavigationLauncher.gameObject);
            resolver.Inject(appNavigationLauncher);
        }
    }
}