using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Core.DI
{
    [CreateAssetMenu(fileName = "AppLifeTimeScopeAutoBuild", menuName = "ScriptableObjects/AppLifeTimeScopeAutoBuild", order = 1)]
    public class AppLifeTimeScopeAutoBuild : ScriptableObject
    {
        static LifetimeScope rootLifetimeScopeInstance;
        
        [SerializeField]
        [Tooltip("Set the Prefab to be the parent of the entire Project.")]
        public LifetimeScope RootLifetimeScope;
        
#if UNITY_EDITOR
        public static void LoadInstanceFromPreloadAssets()
        {
            var preloadAsset = UnityEditor.PlayerSettings.GetPreloadedAssets().FirstOrDefault(x => x is AppLifeTimeScopeAutoBuild);
            var instance = preloadAsset as AppLifeTimeScopeAutoBuild;
            if (instance == null)
            {
                instance = UnityEditor.AssetDatabase.LoadAssetAtPath<AppLifeTimeScopeAutoBuild>("Assets/Core/DI/AppLifeTimeScopeAutoBuild.asset");
            }

            if (instance != null)
            {
                instance.OnDisable();
                instance.OnEnable();
                instance.GetOrCreateRootLifetimeScopeInstance();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RuntimeInitialize()
        {
            // For editor, we need to load the Preload asset manually.
            LoadInstanceFromPreloadAssets();
        }
#endif
        
        void OnEnable()
        {
#if UNITY_EDITOR
            if (Application.isPlaying)
            {
                var activeScene = SceneManager.GetActiveScene();
                if (activeScene.isLoaded)
                {
                    OnFirstSceneLoaded(activeScene, default);
                }
                else
                {
                    SceneManager.sceneLoaded -= OnFirstSceneLoaded;
                    SceneManager.sceneLoaded += OnFirstSceneLoaded;
                }
            }
#endif
        }

        void OnDisable()
        {
            
        }
        
        void OnFirstSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name is "SplashScene" or "DebugScene")
            {
                SceneManager.sceneLoaded -= OnFirstSceneLoaded;
                return;
            }

            if (RootLifetimeScope != null &&
                RootLifetimeScope.autoRun &&
                (rootLifetimeScopeInstance == null || rootLifetimeScopeInstance.Container == null))
            {
                GetOrCreateRootLifetimeScopeInstance();
            }
            SceneManager.sceneLoaded -= OnFirstSceneLoaded;
        }
        
        public LifetimeScope GetOrCreateRootLifetimeScopeInstance()
        {
            if (RootLifetimeScope != null && rootLifetimeScopeInstance == null)
            {
                var activeBefore = RootLifetimeScope.gameObject.activeSelf;
                RootLifetimeScope.gameObject.SetActive(false);

                rootLifetimeScopeInstance = Instantiate(RootLifetimeScope);
                //SetName(rootLifetimeScopeInstance, RootLifetimeScope);
                DontDestroyOnLoad(rootLifetimeScopeInstance);
                rootLifetimeScopeInstance.gameObject.SetActive(true);

                RootLifetimeScope.gameObject.SetActive(activeBefore);
            }
            return rootLifetimeScopeInstance;
        }
    }
}