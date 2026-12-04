using UnityEditor;
using UnityEngine;

/// <summary>
/// Shows live IMU values in Play mode.
/// </summary>
[CustomEditor(typeof(ImuReader))]
sealed class ImuReaderEditor : Editor
{
    #region Inspector

    public override bool RequiresConstantRepaint() => Application.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying)
            return;

        var imu = (ImuReader)target;
        EditorGUILayout.LabelField("Receiving", imu.HasData ? "Yes" : "No");
        EditorGUILayout.Vector3Field("Acceleration (g)", imu.Acceleration);
        EditorGUILayout.Vector3Field("Rotation rate (deg/s)", imu.AngularVelocity);
        EditorGUILayout.Vector3Field("Up", imu.Up);
        EditorGUILayout.LabelField("Strongest jump, last 2 s (g)", imu.StrongestJump.ToString("F2"));
        EditorGUILayout.LabelField("Taps", imu.TapCount.ToString());
    }

    #endregion
}