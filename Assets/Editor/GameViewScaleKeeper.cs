using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    [InitializeOnLoad]
    internal static class GameViewScaleKeeper
    {
        private const float DesiredScale = 0.25f;

        private static readonly System.Type GameViewType =
            typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");

        private static readonly MethodInfo SnapZoom =
            GameViewType?.GetMethod(
                "SnapZoom",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[] { typeof(float) },
                null);

        static GameViewScaleKeeper()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += RestoreScale;
        }

        private static void RestoreScale()
        {
            if (!EditorApplication.isPlaying ||
                GameViewType == null || SnapZoom == null)
                return;

            // Chỉ tìm cửa sổ đang mở; không tạo Game View mới.
            foreach (var view in Resources.FindObjectsOfTypeAll(GameViewType))
            {
                SnapZoom.Invoke(view, new object[] { DesiredScale });
                ((EditorWindow)view).Repaint();
            }
        }
    }
}