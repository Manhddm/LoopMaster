using System;
using System.Linq;
using Core.Presentation.Lobby;
using Core.Presentation.Lobby.Home;
using Core.Presentation.Lobby.Shop;
using LoopMaster.Development.Scripts.Lobby;
using LoopMaster.DI;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZBase.UnityScreenNavigator.Core.Sheets;

public static class LobbyAssetBuilder
{
    const string HomePath = "Assets/LoopMaster/Development/Content/Home/Prefab/HomePage.prefab";
    const string ShopPath = "Assets/LoopMaster/Development/Content/Home/Prefab/ShopPage.prefab";
    const string LobbyPath = "Assets/LoopMaster/Development/Prefabs/UI/LobbyScreen.prefab";
    const string ScenePath = "Assets/LoopMaster/Development/Scenes/LobbyScene.unity";
    const string Nav = "Assets/LoopMaster/Development/Content/Home/Sprite/Navigation/";
    static TMP_FontAsset LobbyFont()
    {
        const string path = "Assets/LoopMaster/Development/Art/Fonts/LobbyNunito.asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font != null) return font;
        font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/LoopMaster/Development/Art/Fonts/TTF/Nunito-Black.ttf"));
        font.name = "LobbyNunito";
        AssetDatabase.CreateAsset(font, path);
        AssetDatabase.AddObjectToAsset(font.material, font);
        foreach (var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
        font.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 %:/+-.,!?");
        EditorUtility.SetDirty(font);
        return font;
    }
    static void FixText(GameObject root, TMP_FontAsset font)
    {
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.raycastTarget = false;
        }
    }
    static void Label(Transform parent, string name, string value, Vector2 position, Vector2 size, TMP_FontAsset font, int fontSize)
    {
        var r = Rect(name, parent); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = size; r.anchoredPosition = position;
        var text = r.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font; text.fontSharedMaterial = font.material;
        text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center; text.text = value; text.raycastTarget = false;
    }
    static void DecorateHome(GameObject home, TMP_FontAsset font)
    {
        var coin = Find(home, "CoinHud");
        var coinImage = coin.Find("Icon").GetComponent<UnityEngine.UI.Image>();
        coinImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/LoopMaster/Development/Content/Common/Sprite/img_btn_coin.asset");
        coinImage.preserveAspect = true;
        coin.Find("Text").GetComponent<TMP_Text>().text = "3952";
        var avatar = Find(home, "UrlImage");
        var avatarImage = avatar.GetComponent<UnityEngine.UI.Image>() ?? avatar.gameObject.AddComponent<UnityEngine.UI.Image>();
        avatarImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/LoopMaster/Development/Content/Profile/Sprites/avatar_default.asset");
        avatarImage.preserveAspect = true;
        foreach (var t in home.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.name == "TimeText") t.text = "06:53:44";
            if (t.name == "Countdown") t.text = "6h 53m";
        }
        var old = home.transform.Find("LobbyEventPreview");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var events = Rect("LobbyEventPreview", home.transform);
        var banner = Rect("Progress", events); banner.anchorMin = banner.anchorMax = new Vector2(.5f, 1); banner.anchoredPosition = new Vector2(0,-245); banner.sizeDelta = new Vector2(690,100);
        var bg = Image(banner,"img_btm_bg"); bg.type = UnityEngine.UI.Image.Type.Sliced;
        var track = Rect("Track",banner); track.anchorMin = new Vector2(.12f,.24f); track.anchorMax = new Vector2(.88f,.73f);
        var ti = track.gameObject.AddComponent<UnityEngine.UI.Image>(); ti.color = new Color(.26f,.025f,.48f); ti.raycastTarget=false;
        Label(banner,"ProgressText","36/3000",Vector2.zero,new Vector2(400,60),font,32);
        Label(banner,"Timer","12h 57m",new Vector2(0,-67),new Vector2(210,42),font,26);
        var reward = Rect("Reward",banner); reward.anchorMin=reward.anchorMax=new Vector2(.95f,.5f); reward.sizeDelta=new Vector2(90,90);
        var ri=reward.gameObject.AddComponent<UnityEngine.UI.Image>(); ri.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/LoopMaster/Development/Content/Common/Sprite/img_icon_coins_1.asset"); ri.preserveAspect=true; ri.raycastTarget=false;
        string[] paths={"StreakLine/Prefab/HomeEventStreakLine.prefab","RemoveAd/Prefab/HomeEventRemoveAd.prefab","ChallengeBundle/Prefab/HomeEventChallengeBundle.prefab"};
        Vector2[] positions={new(-295,-420),new(-295,-590),new(295,-590)};
        string[] timers={"12h 57m","START","3d 12h"};
        for(int i=0;i<paths.Length;i++)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LoopMaster/Development/Content/Events/"+paths[i]);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,events);
            PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var r=(RectTransform)go.transform; r.anchorMin=r.anchorMax=new Vector2(.5f,1); r.anchoredPosition=positions[i];
            foreach(var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach(var b in go.GetComponentsInChildren<UnityEngine.UI.Button>(true)) b.interactable=false;
            Label(go.transform,"PreviewTimer",timers[i],new Vector2(0,-66),new Vector2(160,40),font,24);
        }
        var pass=Rect("PassPreview",events); pass.anchorMin=pass.anchorMax=new Vector2(.5f,1); pass.anchoredPosition=new Vector2(295,-420); pass.sizeDelta=new Vector2(115,115);
        var pi=pass.gameObject.AddComponent<UnityEngine.UI.Image>(); pi.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Nav+"icon_cards.asset"); pi.preserveAspect=true; pi.raycastTarget=false;
        Label(pass,"Timer","18d 1h",new Vector2(0,-66),new Vector2(160,40),font,24);
    }
    static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
    static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }
    static UnityEngine.UI.Image Image(RectTransform r, string sprite)
    {
        var image = r.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Nav + sprite + ".asset");
        image.raycastTarget = false;
        return image;
    }
    static void Address(string path, string key)
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), settings.DefaultGroup).address = key;
        EditorUtility.SetDirty(settings);
    }
    [MenuItem("Tools/LoopMaster/Build Lobby Assets")]
    public static void Build()
    {
        var lobbyFont = LobbyFont();
        var home = PrefabUtility.LoadPrefabContents(HomePath);
        try
        {
            var sheet = home.GetComponent<HomeSheet>() ?? home.AddComponent<HomeSheet>();
            Set(sheet, "playButton", Find(home, "PlayBtn").GetComponent<UnityEngine.UI.Button>());
            Set(sheet, "settingsButton", Find(home, "SettingBtn").GetComponent<UnityEngine.UI.Button>());
            Set(sheet, "levelText", Find(home, "Snui_Text").GetComponent<TMP_Text>());
            var panel = home.transform.Find("LobbySettings");
            if (panel == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LoopMaster/Development/Content/Settings/Prefab/SettingsDialog.prefab");
                panel = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, home.transform)).transform;
                panel.name = "LobbySettings";
            }
            Set(sheet, "settingsPanel", panel.gameObject);
            var close = Find(panel.gameObject, "BackButton").GetComponent<UnityEngine.UI.Button>();
            Set(sheet, "closeSettingsButton", close);
            foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                if (button != close) button.interactable = false;
            panel.gameObject.SetActive(false);
            DecorateHome(home, lobbyFont);
            panel.SetAsLastSibling();
            FixText(home, lobbyFont);
            foreach (var t in home.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var graphic in home.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                graphic.raycastTarget = graphic.GetComponent<UnityEngine.UI.Button>() != null;
            PrefabUtility.SaveAsPrefabAsset(home, HomePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(home); }
        var shop = PrefabUtility.LoadPrefabContents(ShopPath);
        try
        {
            if (shop.GetComponent<ShopSheet>() == null) shop.AddComponent<ShopSheet>();
            FixText(shop, lobbyFont);
            foreach (var t in shop.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var button in shop.GetComponentsInChildren<UnityEngine.UI.Button>(true)) button.interactable = false;
            PrefabUtility.SaveAsPrefabAsset(shop, ShopPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(shop); }
        var lobby = Rect("LobbyScreen", null).gameObject;
        try
        {
            var screen = lobby.AddComponent<LobbyScreen>();
            var group = lobby.AddComponent<LobbyTabGroup>();
            var content = Rect("Sheets", lobby.transform);
            var container = content.gameObject.AddComponent<SheetContainer>();
            Set(group, "sheetContainer", container);
            Set(screen, "tabGroup", group);
            var bar = Rect("NavigationBar", lobby.transform);
            bar.anchorMax = new Vector2(1, 0); bar.pivot = new Vector2(.5f, 0); bar.sizeDelta = new Vector2(0, 160);
            Image(bar, "img_btm_bg");
            var selector = Rect("Selector", bar);
            Image(selector, "img_btm_click");
            Set(screen, "selector", selector);
            var font = lobbyFont;
            for (var index = 0; index < 2; index++)
            {
                string name = index == 0 ? "Shop" : "Home";
                var tab = Rect(name, bar);
                tab.anchorMin = new Vector2(index * .5f, 0); tab.anchorMax = new Vector2((index + 1) * .5f, 1);
                var hit = tab.gameObject.AddComponent<UnityEngine.UI.Image>(); hit.color = Color.clear;
                var button = tab.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
                Set(screen, index == 0 ? "shopButton" : "homeButton", button);
                var icon = Rect("Icon", tab); icon.anchorMin = icon.anchorMax = new Vector2(.5f, .65f); icon.sizeDelta = new Vector2(106, 106);
                Image(icon, "icon_" + name.ToLowerInvariant()).preserveAspect = true;
                var label = Rect("Label", tab); label.anchorMin = label.anchorMax = new Vector2(.5f, .15f); label.sizeDelta = new Vector2(250, 42);
                var text = label.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font; text.fontSize = 32; text.alignment = TextAlignmentOptions.Center; text.text = name.ToUpperInvariant(); text.raycastTarget = false;
            }
            PrefabUtility.SaveAsPrefabAsset(lobby, LobbyPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(lobby); }
        Address(HomePath, "HomeSheet"); Address(ShopPath, "ShopSheet"); Address(LobbyPath, "LobbyScreen");
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.isLoaded;
        if (!wasOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var roots = scene.GetRootGameObjects();
            foreach (var launcher in roots.SelectMany(x => x.GetComponentsInChildren<Core.DI.AppNavigationLauncher>(true)))
                launcher.gameObject.SetActive(false);
            var scopeRoot = roots.First(x => x.name == "LifeTimeScope");
            var scope = scopeRoot.GetComponent<LobbyLifetimeScope>() ?? scopeRoot.AddComponent<LobbyLifetimeScope>();
            var entry = scopeRoot.GetComponent<LobbyEntryPoint>() ?? scopeRoot.AddComponent<LobbyEntryPoint>();
            Set(scope, "entryPoint", entry);
            Set(scope, "bootstrap", AssetDatabase.LoadAssetAtPath<Core.DI.AppLifeTimeScopeAutoBuild>("Assets/Core/DI/AppLifeTimeScopeAutoBuild.asset"));
            var so = new SerializedObject(scope); so.FindProperty("parentReference.TypeName").stringValue = "Core.DI.AppLifetimeScope"; so.ApplyModifiedPropertiesWithoutUndo();
            Set(entry, "lobbyCamera", roots.SelectMany(x => x.GetComponentsInChildren<Camera>(true)).First());
            EditorSceneManager.SaveScene(scene);
        }
        finally { SceneManager.SetActiveScene(previous); if (!wasOpen) EditorSceneManager.CloseScene(scene, true); }
        var scenes = EditorBuildSettings.scenes.Where(x => x.path != ScenePath).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Lobby assets built: LobbyScreen -> HomeSheet / ShopSheet.");
    }
}
