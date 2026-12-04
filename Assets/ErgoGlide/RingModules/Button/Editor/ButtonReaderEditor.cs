using UnityEditor;
using UnityEngine;

/// <summary>
/// Shows the live button state in Play mode.
/// </summary>
[CustomEditor(typeof(ButtonReader))]
sealed class ButtonReaderEditor : Editor
{
    #region Inspector

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying)
            EditorGUILayout.LabelField("Held", ((ButtonReader)target).IsHeld ? "Yes" : "No");
    }

    #endregion
}