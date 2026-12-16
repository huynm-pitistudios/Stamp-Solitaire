using UnityEditor;
using UnityEditor.SceneManagement;

namespace BuuCuc.Editor
{
    public static class BuuCucSceneMenu
    {
        const string c_ScenePath = "Assets/GameAssets/BuuCuc/Scenes/BuuCucPrototype.unity";

        [MenuItem("BuuCuc/Open Prototype Scene")]
        public static void OpenPrototype()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(c_ScenePath);
        }
    }
}
