using UnityEditor;
using UnityEngine;

/// <summary>
/// Shows the connection state in Play mode.
/// </summary>
[CustomEditor(typeof(SerialLink))]
sealed class SerialLinkEditor : Editor
{
    #region Inspector

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying)
            return;

        var link = (SerialLink)target;
        EditorGUILayout.LabelField("Connected", link.IsConnected ? "Yes" : "No");
        EditorGUILayout.LabelField("Lines per second", link.LinesPerSecond.ToString());
    }

    #endregion
}