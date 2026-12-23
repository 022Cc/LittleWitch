using LittleWitch.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Editor
{
    internal static class EditorWorldPreview
    {
        [InitializeOnLoadMethod]
        static void Install()
        {
            WorldArea.LoadPreviewWorld = path => EditorSceneManager.LoadSceneAsyncInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.None));
        }
    }
}
