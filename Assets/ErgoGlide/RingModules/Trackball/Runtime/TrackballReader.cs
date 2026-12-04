using UnityEngine;

/// <summary>
/// Ball movement from the "B" lines sent by the ring.
/// </summary>
[DefaultExecutionOrder(-90), RequireComponent(typeof(SerialLink))]
public sealed class TrackballReader : MonoBehaviour
{
    #region Fields

    readonly int[] values = new int[2];  // dx, dy
    Vector2 pending;                     // summed between frames

    #endregion

    #region Properties

    /// <summary>
    /// Sensor counts since the last frame.
    /// </summary>
    public Vector2 Delta { get; private set; }

    #endregion

    #region Unity Methods

    void Awake()
    {
        GetComponent<SerialLink>().Listen('B', OnLine);
    }

    void Update()
    {
        Delta = pending;
        pending = Vector2.zero;
    }

    #endregion

    #region Parsing

    void OnLine(string[] fields)
    {
        if (SerialLink.TryParse(fields, values))
            pending += new Vector2(values[0], values[1]);
    }

    #endregion
}