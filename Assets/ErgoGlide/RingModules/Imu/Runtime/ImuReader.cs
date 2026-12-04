using UnityEngine;

/// <summary>
/// Acceleration, rotation rate, up direction and tap detection from the "I" lines sent by the ring.
/// </summary>
[DefaultExecutionOrder(-90), RequireComponent(typeof(SerialLink))]
public sealed class ImuReader : MonoBehaviour
{
    #region Constants

    const float CountsPerG = 8192f;       // accel, +-4 g range
    const float CountsPerDegree = 16.4f;  // gyro, +-2000 deg/s range
    const float SampleSeconds = 0.01f;    // firmware sends at 100 Hz
    const float StaleSeconds = 0.2f;
    const float PeakHoldSeconds = 2f;

    #endregion

    #region Inspector

    [Tooltip("How much of each accelerometer sample goes into the up direction. Higher follows faster, lower is smoother.")]
    [Range(0.001f, 0.2f)] public float accelerometerBlend = 0.02f;
    [Tooltip("G. Sum of the accelerometer change over all axes between two samples that counts as a tap.")]
    [Min(0f)] public float tapThreshold = 0.9f;
    [Tooltip("Seconds ignored after a tap, so the rebound doesn't count.")]
    [Min(0f)] public float tapLockout = 0.3f;

    #endregion

    #region Fields

    readonly int[] values = new int[6];  // ax, ay, az, gx, gy, gz
    float sinceTap = 1f;
    float sincePeak;
    float lastSampleTime;
    bool pendingTap;

    #endregion

    #region Properties

    public bool HasData => Up != Vector3.zero && Time.unscaledTime - lastSampleTime < StaleSeconds;

    /// <summary>
    /// In g.
    /// </summary>
    public Vector3 Acceleration { get; private set; }

    /// <summary>
    /// In deg/s.
    /// </summary>
    public Vector3 AngularVelocity { get; private set; }

    /// <summary>
    /// Unit up vector in sensor axes. Zero until the first sample.
    /// </summary>
    public Vector3 Up { get; private set; }

    /// <summary>
    /// Largest jump in the last 2 s, in g. Useful for setting the tap threshold.
    /// </summary>
    public float StrongestJump { get; private set; }

    public int TapCount { get; private set; }
    public bool TappedThisFrame { get; private set; }

    #endregion

    #region Unity Methods

    void Awake()
    {
        GetComponent<SerialLink>().Listen('I', OnLine);
    }

    void Update()
    {
        TappedThisFrame = pendingTap;
        pendingTap = false;
    }

    #endregion

    #region Parsing

    void OnLine(string[] fields)
    {
        if (!SerialLink.TryParse(fields, values))
            return;

        var acceleration = new Vector3(values[0], values[1], values[2]) / CountsPerG;
        AngularVelocity = new Vector3(values[3], values[4], values[5]) / CountsPerDegree;
        lastSampleTime = Time.unscaledTime;

        if (Up == Vector3.zero)
        {
            Up = acceleration.normalized;
        }
        else
        {
            DetectTap(acceleration);

            // Complementary filter: gyro for fast moves, a bit of accel to cancel drift
            var turned = Up + Vector3.Cross(Up, AngularVelocity * Mathf.Deg2Rad) * SampleSeconds;
            Up = Vector3.Lerp(turned, acceleration.normalized, accelerometerBlend).normalized;
        }

        Acceleration = acceleration;
    }

    void DetectTap(Vector3 acceleration)
    {
        sinceTap += SampleSeconds;
        sincePeak += SampleSeconds;

        var change = acceleration - Acceleration;
        float jump = Mathf.Abs(change.x) + Mathf.Abs(change.y) + Mathf.Abs(change.z);

        if (jump >= StrongestJump || sincePeak >= PeakHoldSeconds)
        {
            StrongestJump = jump;
            sincePeak = 0f;
        }

        if (jump < tapThreshold || sinceTap < tapLockout)
            return;

        sinceTap = 0f;
        pendingTap = true;
        TapCount++;
    }

    #endregion
}