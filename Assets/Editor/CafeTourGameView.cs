using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CafeTourGameView
{
    static CafeTourGameView()
    {
        EditorApplication.delayCall += Maximize;
    }

    [MenuItem("CozyCafe/Maximize Tour Game View")]
    public static void Maximize()
    {
        var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var window = EditorWindow.GetWindow(type);
        window.Show();
        window.Focus();
        window.maximized = true;
    }
}
