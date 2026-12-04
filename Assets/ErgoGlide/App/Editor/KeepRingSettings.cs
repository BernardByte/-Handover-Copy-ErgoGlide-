using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Keeps the Manager's ring settings after Play stops, since they are usually tuned while wearing the ring.
/// </summary>
[InitializeOnLoad]
static class KeepRingSettings
{
    #region Fields

    static string tuned;

    #endregion

    #region Play Mode

    static KeepRingSettings()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        var manager = Object.FindAnyObjectByType<CubeSpawner>();
        if (manager == null)
            return;

        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            tuned = JsonUtility.ToJson(manager.ring);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && tuned != null && tuned != JsonUtility.ToJson(manager.ring))
        {
            JsonUtility.FromJsonOverwrite(tuned, manager.ring);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
    }

    #endregion
}