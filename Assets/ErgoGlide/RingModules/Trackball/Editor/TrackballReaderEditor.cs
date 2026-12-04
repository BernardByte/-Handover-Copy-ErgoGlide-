using UnityEditor;
using UnityEngine;

/// <summary>
/// Shows the live ball delta in Play mode.
/// </summary>
[CustomEditor(typeof(TrackballReader))]
sealed class TrackballReaderEditor : Editor
{
    #region Inspector

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying)
            EditorGUILayout.Vector2Field("Delta this frame", ((TrackballReader)target).Delta);
    }

    #endregion
}