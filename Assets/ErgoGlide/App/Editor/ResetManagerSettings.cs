using UnityEditor;
using UnityEngine;

/// <summary>
/// "Reset Settings, Keep Materials" in the Manager's context menu.
/// Unity's Reset would also clear the material references.
/// </summary>
static class ResetManagerSettings
{
    #region Constants

    const string MenuPath = "CONTEXT/CubeSpawner/Reset Settings, Keep Materials";

    #endregion

    #region Menu

    [MenuItem(MenuPath)]
    static void ResetSettings(MenuCommand command)
    {
        var manager = (CubeSpawner)command.context;

        // Temp component with the default values. No Awake runs in edit mode, so no port is opened
        var holder = new GameObject { hideFlags = HideFlags.HideAndDontSave };
        var defaults = holder.AddComponent<CubeSpawner>();
        defaults.cubeMaterial = manager.cubeMaterial;
        defaults.ghostLineMaterial = manager.ghostLineMaterial;
        defaults.ghostFillMaterial = manager.ghostFillMaterial;

        // Copy via JSON so the hide flags aren't copied
        Undo.RecordObject(manager, "Reset Manager settings");
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(defaults), manager);
        Object.DestroyImmediate(holder);
    }

    [MenuItem(MenuPath, true)]
    static bool CanReset() => !EditorApplication.isPlaying;

    #endregion
}