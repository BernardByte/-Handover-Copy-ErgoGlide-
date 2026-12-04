using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Spawns the cube with its target ghost and alignment guide, and draws the table grid.
/// Also holds the task and ring settings shown in the Inspector.
/// </summary>
public class CubeSpawner : MonoBehaviour
{
    #region Constants

    // Metres. RoomBuilder uses these for the table, so changing them means rebuilding the room and rebaking
    public const float TableWidth = 1.6f;
    public const float TableDepth = 1f;
    public const float TableHeight = 0.75f;

    const float DashLength = 0.02f;
    const float DashGap = 0.012f;
    const float LineThickness = 0.005f;
    const float FootprintLift = 0.002f;  // avoids z-fighting with the table
    const float GridSpacing = 0.2f;
    const float GridLineWidth = 0.003f;
    const float GridLineHeight = 0.001f;

    const string DropLineName = "Drop Line";
    const string FootprintName = "Footprint";

    static readonly Color GridColor = new Color(0.25f, 0.27f, 0.3f, 0.22f);

    static readonly float[] Signs = { -1f, 1f };

    #endregion

    #region Inspector

    public enum RotationAxis { XRoll, YYaw, ZPitch }  // same order as keys 1-3
    public enum SensorAxis { X, Y, Z }

    [Header("Target match")]
    [Tooltip("Metres. Max distance from the target that still counts as placed.")]
    [Min(0f)] public float matchDistance = 0.03f;
    [Tooltip("Degrees. Max angle from the target that still counts as placed.")]
    [Range(0f, 45f)] public float matchAngle = 15f;

    [Header("Speeds")]
    [Tooltip("Metres per second.")]
    [Min(0f)] public float moveSpeed = 0.3f;
    [Tooltip("Degrees per pixel of mouse movement.")]
    [Min(0f)] public float mouseRotateSpeed = 0.25f;
    [Tooltip("Degrees per second on the arrow keys.")]
    [Min(0f)] public float keyRotateSpeed = 60f;

    [Header("Input")]
    [Tooltip("Off: only the ring controls the cube. Space still spawns a cube.")]
    public bool keyboardAndMouse = true;

    /// <summary>
    /// Ring tuning. Kept after Play stops, see KeepRingSettings.
    /// </summary>
    [System.Serializable]
    public class RingSettings
    {
        [Header("Connection")]
        [Tooltip("Windows port name, e.g. COM4. Check Device Manager. Can be changed during Play.")]
        public string port = "COM4";

        [Header("Button: grab and release")]
        [Tooltip("Seconds ignored after a press (debounce).")]
        [Range(0f, 1f)] public float pressGuard = 0.15f;

        [Header("Ball: rotate the cube")]
        [Tooltip("Degrees per count of ball movement.")]
        [Range(0.01f, 1f)] public float ballDegreesPerCount = 0.25f;
        public bool swapBallAxes;
        [Tooltip("On by default, same as the ring's original firmware.")]
        public bool invertBallX = true;
        [Tooltip("On by default, same as the ring's original firmware.")]
        public bool invertBallY = true;

        [Header("Tilt: move the cube")]
        [Tooltip("IMU axis for tilting left/right.")]
        public SensorAxis leftRightAxis = SensorAxis.X;
        [Tooltip("IMU axis for tilting forward/back.")]
        public SensorAxis forwardBackAxis = SensorAxis.Y;
        public bool invertTableLeftRight = true;
        public bool invertTableForwardBack;
        public bool invertLiftUpDown;
        [Tooltip("Degrees around the grab pose that are ignored.")]
        [Range(0f, 30f)] public float deadZone = 5f;
        [Tooltip("Degrees of tilt for full speed.")]
        [Range(5f, 90f)] public float fullTilt = 30f;
        [Tooltip("Metres per second at full tilt.")]
        [Range(0.01f, 1f)] public float speedAtFullTilt = 0.3f;
        [Tooltip("Seconds. Higher filters more tremor but adds lag.")]
        [Range(0.01f, 0.5f)] public float smoothing = 0.08f;
        [Tooltip("Accelerometer blend. Higher follows the hand faster, lower is steadier.")]
        [Range(0.001f, 0.2f)] public float handFollow = 0.02f;

        [Header("Tap: switch Table and Lift")]
        [Tooltip("G. Lower = easier taps, but more false ones. Check Strongest Jump on the Imu Reader while tapping.")]
        [Range(0.2f, 3f)] public float tapThreshold = 0.8f;
        [Tooltip("Seconds ignored after a tap, so the rebound doesn't count.")]
        [Range(0.05f, 1f)] public float tapLockout = 0.3f;
    }

    public RingSettings ring = new RingSettings();

    [Header("Start state")]
    [Tooltip("Locked axis for a new cube.")]
    public RotationAxis startLockedAxis = RotationAxis.ZPitch;
    [Tooltip("Toggle with G.")]
    public bool showGuide = true;
    [Tooltip("Toggle with R. On: the guide square turns with the cube. Off: it copies the target's square.")]
    public bool guideRotates;

    [Header("Cube and target")]
    [Tooltip("Metres, edge length. Used on the next spawn.")]
    [Range(0.05f, 0.4f)] public float cubeSize = 0.2f;
    [Tooltip("Metres from the table centre (x sideways, y depth). Used on the next spawn.")]
    public Vector2 cubeStart = new Vector2(-0.4f, -0.15f);
    [Tooltip("Metres. Max height of a target above the table. Used on the next spawn.")]
    [Min(0f)] public float maxTargetLift = 0.35f;

    [Header("Colours")]
    public Color tableModeColor = new Color(0.1f, 0.4f, 1f);
    public Color liftModeColor = new Color(0.55f, 0.15f, 1f);
    public Color placedColor = new Color(0.1f, 0.7f, 0.2f);

    [Header("Selection outline")]
    [Tooltip("Pixels.")]
    [Range(1f, 8f)] public float outlineWidth = 3f;
    [Range(0f, 1f)] public float glowStrength = 0.75f;
    [Tooltip("Pixels.")]
    [Range(8f, 64f)] public float glowReach = 36f;

    #endregion

    #region Fields

    // Set by RoomBuilder
    public Material cubeMaterial;
    public Material ghostLineMaterial;
    public Material ghostFillMaterial;

    GameObject cube, ghost, guide;
    Material guideMaterial;
    Quaternion targetTurn;

    // Keeps the cube on the table at any rotation
    float HalfDiagonal => cubeSize * Mathf.Sqrt(3f) / 2f;

    #endregion

    #region Properties

    /// <summary>
    /// Highest allowed cube centre.
    /// </summary>
    public float MaxCubeHeight => TableHeight + HalfDiagonal + maxTargetLift;

    /// <summary>
    /// Null before the first spawn.
    /// </summary>
    public Transform CurrentCube { get; private set; }

    /// <summary>
    /// Target pose of the current cube.
    /// </summary>
    public Transform CurrentTarget { get; private set; }

    public SerialLink RingLink { get; private set; }
    public ButtonReader RingButton { get; private set; }
    public TrackballReader RingBall { get; private set; }
    public ImuReader RingImu { get; private set; }

    #endregion

    #region Unity Methods

    void Awake()
    {
        RingButton = FindOrAdd<ButtonReader>();
        RingBall = FindOrAdd<TrackballReader>();
        RingImu = FindOrAdd<ImuReader>();
        RingLink = GetComponent<SerialLink>();
        ApplyRingSettings();
    }

    // Pushes Inspector changes to the readers during Play
    void OnValidate()
    {
        if (RingImu != null)
            ApplyRingSettings();
    }

    void Start()
    {
        guideMaterial = new Material(ghostLineMaterial);
        BuildGrid();
    }

    void Update()
    {
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
            Spawn();
    }

    // LateUpdate so the guide uses this frame's cube position
    void LateUpdate()
    {
        if (guide != null && guide.activeSelf)
        {
            PlaceMarker(guide.transform, cube.transform.position, cube.transform.rotation);
            guide.transform.Find(FootprintName).localRotation = guideRotates ? FootprintTurn(cube.transform.rotation) : targetTurn;
        }
    }

    #endregion

    #region Ring Setup

    void ApplyRingSettings()
    {
        RingLink.port = ring.port;
        RingButton.pressGuard = ring.pressGuard;
        RingImu.accelerometerBlend = ring.handFollow;
        RingImu.tapThreshold = ring.tapThreshold;
        RingImu.tapLockout = ring.tapLockout;
    }

    T FindOrAdd<T>() where T : Component
    {
        return TryGetComponent(out T existing) ? existing : gameObject.AddComponent<T>();
    }

    #endregion

    #region Spawning

    /// <summary>
    /// Replaces the cube, ghost and guide with a new set.
    /// </summary>
    public void Spawn()
    {
        Destroy(cube);
        Destroy(ghost);
        Destroy(guide);

        var targetPosition = RandomTargetPosition();
        var targetRotation = Random.rotation;

        ghost = BuildMarker(ghostLineMaterial);
        PlaceMarker(ghost.transform, targetPosition, targetRotation);
        targetTurn = FootprintTurn(targetRotation);
        ghost.transform.Find(FootprintName).localRotation = targetTurn;
        CurrentTarget = AddGhostBody(ghost.transform, targetPosition, targetRotation);

        guide = BuildMarker(guideMaterial);

        cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Cube";
        cube.transform.position = new Vector3(cubeStart.x, TableHeight + cubeSize / 2f, cubeStart.y);
        cube.transform.localScale = Vector3.one * cubeSize;
        cube.GetComponent<MeshRenderer>().sharedMaterial = cubeMaterial;
        cube.AddComponent<CubeController>().Setup(this, guide, guideMaterial, CurrentTarget);
        CurrentCube = cube.transform;
    }

    // Right half of the table only, so the target never overlaps the start position
    Vector3 RandomTargetPosition()
    {
        float halfDepth = TableDepth / 2f - HalfDiagonal;
        return new Vector3(
            Random.Range(0f, TableWidth / 2f - HalfDiagonal),
            TableHeight + HalfDiagonal + Random.Range(0f, maxTargetLift),
            Random.Range(-halfDepth, halfDepth));
    }

    #endregion

    #region Geometry

    void BuildGrid()
    {
        var material = new Material(ghostFillMaterial);
        material.SetColor("_UnlitColor", GridColor);

        var grid = new GameObject("Grid").transform;
        grid.position = Vector3.up * (TableHeight + GridLineHeight / 2f);

        for (float x = GridSpacing - TableWidth / 2f; x < TableWidth / 2f - GridSpacing / 2f; x += GridSpacing)
            AddBar(grid, Vector3.right * x, Quaternion.identity, new Vector3(GridLineWidth, GridLineHeight, TableDepth), material);

        for (float z = GridSpacing - TableDepth / 2f; z < TableDepth / 2f - GridSpacing / 2f; z += GridSpacing)
            AddBar(grid, Vector3.forward * z, Quaternion.identity, new Vector3(TableWidth, GridLineHeight, GridLineWidth), material);
    }

    // Drop line + footprint square. The root is never rotated so the line stays vertical
    GameObject BuildMarker(Material lineMaterial)
    {
        float half = cubeSize / 2f;
        var root = new GameObject("Marker").transform;

        // Full height here, PlaceMarker hides the dashes above the cube
        AddDashedLine(AddChild(root, DropLineName), Vector3.zero, Vector3.up * (MaxCubeHeight - TableHeight), lineMaterial);

        var footprint = AddChild(root, FootprintName);
        foreach (var side in Signs)
        {
            AddDashedLine(footprint, new Vector3(side * half, 0f, -half), new Vector3(side * half, 0f, half), lineMaterial);
            AddDashedLine(footprint, new Vector3(-half, 0f, side * half), new Vector3(half, 0f, side * half), lineMaterial);
        }

        return root.gameObject;
    }

    void PlaceMarker(Transform marker, Vector3 centre, Quaternion rotation)
    {
        marker.position = new Vector3(centre.x, TableHeight + FootprintLift, centre.z);

        // Vertical half extent of the rotated cube, from the Y row of the rotation matrix
        var matrix = Matrix4x4.Rotate(rotation);
        float halfHeight = cubeSize / 2f * (Mathf.Abs(matrix.m10) + Mathf.Abs(matrix.m11) + Mathf.Abs(matrix.m12));
        float lineTop = centre.y - halfHeight - marker.position.y;

        foreach (Transform dash in marker.Find(DropLineName))
            dash.gameObject.SetActive(dash.localPosition.y < lineTop);
    }

    // Uses the flattest cube edge, so the square is stable at any tilt and the same for
    // orientations that look identical
    static Quaternion FootprintTurn(Quaternion rotation)
    {
        var flattest = rotation * Vector3.right;
        foreach (var edge in new[] { rotation * Vector3.up, rotation * Vector3.forward })
        {
            if (Mathf.Abs(edge.y) < Mathf.Abs(flattest.y))
                flattest = edge;
        }

        return Quaternion.Euler(0f, Mathf.Atan2(flattest.x, flattest.z) * Mathf.Rad2Deg, 0f);
    }

    // Transparent dashed cube at the target pose
    Transform AddGhostBody(Transform marker, Vector3 centre, Quaternion rotation)
    {
        float half = cubeSize / 2f;
        var body = AddChild(marker, "Body");
        body.SetPositionAndRotation(centre, rotation);

        AddBar(body, Vector3.zero, Quaternion.identity, Vector3.one * cubeSize, ghostFillMaterial);  // keep as first child, CubeController hides it

        foreach (var a in Signs)
        foreach (var b in Signs)
        {
            AddDashedLine(body, new Vector3(-half, a * half, b * half), new Vector3(half, a * half, b * half), ghostLineMaterial);
            AddDashedLine(body, new Vector3(a * half, -half, b * half), new Vector3(a * half, half, b * half), ghostLineMaterial);
            AddDashedLine(body, new Vector3(a * half, b * half, -half), new Vector3(a * half, b * half, half), ghostLineMaterial);
        }

        return body;
    }

    static Transform AddChild(Transform parent, string childName)
    {
        var child = new GameObject(childName).transform;
        child.SetParent(parent, false);
        return child;
    }

    static void AddDashedLine(Transform parent, Vector3 from, Vector3 to, Material material)
    {
        float length = Vector3.Distance(from, to);
        var direction = (to - from) / length;
        var rotation = Quaternion.LookRotation(direction);

        for (float start = 0f; start < length; start += DashLength + DashGap)
        {
            float dash = Mathf.Min(DashLength, length - start);
            AddBar(parent, from + direction * (start + dash / 2f), rotation, new Vector3(LineThickness, LineThickness, dash), material);
        }
    }

    static void AddBar(Transform parent, Vector3 position, Quaternion rotation, Vector3 size, Material material)
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(bar.GetComponent<Collider>());  // visual only
        bar.transform.SetParent(parent, false);
        bar.transform.SetLocalPositionAndRotation(position, rotation);
        bar.transform.localScale = size;

        var meshRenderer = bar.GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    #endregion
}
