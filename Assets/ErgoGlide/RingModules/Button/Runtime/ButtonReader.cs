using UnityEngine;

/// <summary>
/// Button state from the "P" lines sent by the ring.
/// </summary>
[DefaultExecutionOrder(-90), RequireComponent(typeof(SerialLink))]
public sealed class ButtonReader : MonoBehaviour
{
    #region Inspector

    [Tooltip("Seconds ignored after a press (debounce).")]
    [Min(0f)] public float pressGuard = 0.15f;

    #endregion

    #region Fields

    readonly int[] values = new int[1];
    bool pendingPress, pendingRelease;  // latched until the next Update so short presses aren't lost
    float lastPressTime = float.NegativeInfinity;

    #endregion

    #region Properties

    public bool IsHeld { get; private set; }
    public bool WasPressedThisFrame { get; private set; }
    public bool WasReleasedThisFrame { get; private set; }

    #endregion

    #region Unity Methods

    void Awake()
    {
        GetComponent<SerialLink>().Listen('P', OnLine);
    }

    void Update()
    {
        WasPressedThisFrame = pendingPress;
        WasReleasedThisFrame = pendingRelease;
        pendingPress = pendingRelease = false;
    }

    #endregion

    #region Parsing

    void OnLine(string[] fields)
    {
        if (!SerialLink.TryParse(fields, values))
            return;

        bool held = values[0] == 1;
        if (held && !IsHeld && Time.unscaledTime - lastPressTime >= pressGuard)
        {
            pendingPress = true;
            lastPressTime = Time.unscaledTime;
        }

        if (!held && IsHeld) pendingRelease = true;
        IsHeld = held;
    }

    #endregion
}