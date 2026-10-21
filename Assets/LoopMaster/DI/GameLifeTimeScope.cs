using LoopMaster.Development.Scripts.Game.Session;
using Core.DI;
using Core.Domain.Commands;
using LoopMaster.Development.Scripts.Game.Map;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Input;
using LoopMaster.Development.Scripts.Util;
using LoopMaster.DI.ModuleInstaller;
using LoopMaster.Scripts.Input;
using LoopMaster.Scripts.Level;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;
using VitalRouter;
using VitalRouter.VContainer;

namespace LoopMaster.DI
{
    public class GameLifeTimeScope : LifetimeScope
    {
        [SerializeField] private Camera mainCamera;
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private GameAssetConfig gameAssetConfig;
        [SerializeField] private MapBuilder mapBuilder;

        [SerializeField] private CubeInstaller cubeInstaller;
        [SerializeField] private BoxInstaller boxInstaller;
        [SerializeField] private GameplayEntryPoint entryPoint;
        // [SerializeField] private LayerMask gameplayInputLayers = Physics.DefaultRaycastLayers;
        // [SerializeField] private float gameplayRaycastDistance = 1000f;
        private bool _playTest;
        protected override void Awake()
        {
            var currentScene = SceneManager.GetActiveScene();
            _playTest = currentScene.name == "Gameplay";
            if (_playTest)
            {
                entryPoint.ActiveBootLoader(true);
            }
            else
            {
                entryPoint.ActiveBootLoader(false);
            }
            base.Awake();
        }

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(mainCamera);
            // builder.RegisterInstance(new GameplayInputSettings(gameplayInputLayers.value, gameplayRaycastDistance));
            builder.RegisterModuleInstallerAsset(boxInstaller);
            builder.RegisterModuleInstallerAsset(cubeInstaller);
            builder.RegisterInstance(levelDatabase);
            builder.RegisterInstance(gameAssetConfig);
            builder.RegisterComponent(mapBuilder);
            builder.RegisterSelfAsEntryPoint<BoardController>(Lifetime.Scoped);
           
            builder.RegisterVitalRouter(routing =>
            {
                routing.MapComponent(entryPoint);
            });
            builder.Register<PuzzleSession>(Lifetime.Scoped);
            
            builder.RegisterModuleInstaller<GameInstaller>();
            builder.RegisterSelfAsEntryPoint<InputController>(Lifetime.Scoped).As<ITouch>();
            builder.RegisterBuildCallback(resolver =>
            {
                var board = resolver.Resolve<BoardController>();
                var router = resolver.Resolve<Router>();
                board.MapTo(router);
            });
            builder.RegisterBuildCallback(OnBuild);
        }
        private void OnBuild(IObjectResolver resolver)
        {
            if (_playTest)
            {
                var publisher = resolver.Resolve<ICommandPublisher>();
                PublishSceneReadyAsync(publisher).Forget(Debug.LogException);
            }
        }
        private static async UniTask PublishSceneReadyAsync(ICommandPublisher publisher) =>
            await publisher.PublishAsync(new SceneReadyCommand());
    }
}
