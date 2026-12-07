#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeyondTheBlue.Editor
{
    /// <summary>
    /// Automatically opens Step0_SkyArena.unity once when the Unity Editor launches
    /// so you never land on an empty Untitled scene.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenStep0Scene
    {
        private const string SessionKey = "BeyondTheBlue_AutoOpenedStep0";
        private const string TargetScene = "Assets/_Project/Scenes/Step0_SkyArena.unity";

        static AutoOpenStep0Scene()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (SessionState.GetBool(SessionKey, false))
                return;

            EditorApplication.delayCall += TryOpenOnStartup;
        }

        private static void TryOpenOnStartup()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);

            if (!File.Exists(TargetScene))
                return;

            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) || active.path.EndsWith("SampleScene.unity"))
            {
                EditorSceneManager.OpenScene(TargetScene, OpenSceneMode.Single);
                Debug.Log("[BeyondTheBlue] Auto-opened Step0_SkyArena.unity — press Play!");
            }
        }
    }
}
#endif
