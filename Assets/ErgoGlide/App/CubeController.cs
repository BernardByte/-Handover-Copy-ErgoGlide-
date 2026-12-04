using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// Added to each spawned cube by CubeSpawner.
/// Grab/release: left mouse or ring button. Mode switch: Tab or tap. Move: WASD or hand tilt.
/// Turns green when it matches the target.
/// </summary>
public class CubeController : MonoBehaviour
{
    #region Constants

    const float LabelGap = 0.05f;  // metres above the cube

    // Axis panel, pixels
    const float PanelMargin = 16f;
    const float PanelWidth = 180f;
    const float PanelPadding = 8f;
    const float PanelRowHeight = 30f;

    static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.6f);

    // X, Y, Z rotation axes in Unity space, in key order 1-3
    static readonly Vector3[] DesignAxes = { Vector3.back, Vector3.right, Vector3.up };
    static readonly string[] AxisNames = { "X Roll", "Y Yaw", "Z Pitch" };

    // Brings each face of the cube to the top
    static readonly Quaternion[] FaceTurns =
    {
        Quaternion.identity,
        Quaternion.Euler(90f, 0f, 0f),
        Quaternion.Euler(180f, 0f, 0f),
        Quaternion.Euler(270f, 0f, 0f),
        Quaternion.Euler(0f, 0f, 90f),
        Quaternion.Euler(0f, 0f, 270f),
    };

    #endregion

    #region Fields

    CubeSpawner manager;
    Renderer cubeRenderer;
    SelectionOutlinePass outline;
    GUIStyle labelStyle, panelStyle;
    bool grabbed;
    Vector3 neutralUp;  // ring's up vector at grab time, tilt is relative to this
    Vector2 smoothedTilt;
    bool liftMode;
    int lockedAxis;
    CubeSpawner.RotationAxis startAxis;  // to pick up Inspector changes during Play
    GameObject guide;
    Material guideMaterial;
    Transform ghostBody;
    bool placed;
    MaterialPropertyBlock greenTint;  // per-renderer, the cube material is shared

    Color ModeColor => liftMode ? manager.liftModeColor : manager.tableModeColor;

    #endregion

    #region Setup

    /// <summary>
    /// Call once right after AddComponent.
    /// </summary>
    public void Setup(CubeSpawner owner, GameObject alignmentGuide, Material alignmentGuideMaterial, Transform targetGhostBody)
    {
        manager = owner;
        guide = alignmentGuide;
        guideMaterial = alignmentGuideMaterial;
        ghostBody = targetGhostBody;
        cubeRenderer = GetComponent<Renderer>();
        startAxis = manager.startLockedAxis;
        lockedAxis = (int)startAxis;
        greenTint = new MaterialPropertyBlock();

        // On the cube so it's removed with it. Before post so it gets tonemapped
        var volume = gameObject.AddComponent<CustomPassVolume>();
        volume.injectionPoint = CustomPassInjectionPoint.BeforePostProcess;

        outline = volume.AddPassOfType<SelectionOutlinePass>();
        outline.target = cubeRenderer;
        RefreshHighlight();
    }

    #endregion

    #region Input and Movement

    void Update()
    {
        var keyboard = Keyboard.current;
        bool keys = manager.keyboardAndMouse;
        if (keys && keyboard.digit1Key.wasPressedThisFrame) lockedAxis = 0;
        if (keys && keyboard.digit2Key.wasPressedThisFrame) lockedAxis = 1;
        if (keys && keyboard.digit3Key.wasPressedThisFrame) lockedAxis = 2;
        if (manager.startLockedAxis != startAxis)
        {
            startAxis = manager.startLockedAxis;
            lockedAxis = (int)startAxis;
        }

        if (keys && keyboard.gKey.wasPressedThisFrame) manager.showGuide = !manager.showGuide;
        if (keys && keyboard.rKey.wasPressedThisFrame) manager.guideRotates = !manager.guideRotates;
        if ((keys && Mouse.current.leftButton.wasPressedThisFrame) || manager.RingButton.WasPressedThisFrame)
        {
            grabbed = !grabbed;
            neutralUp = manager.RingImu.Up;  // current hand pose = level, so the cube doesn't jump
            smoothedTilt = Vector2.zero;
        }

        if (grabbed)
            MoveWhileGrabbed(keyboard);

        RefreshHighlight();
    }

    void MoveWhileGrabbed(Keyboard keyboard)
    {
        bool keysOn = manager.keyboardAndMouse;
        if ((keysOn && keyboard.tabKey.wasPressedThisFrame) || manager.RingImu.TappedThisFrame) liftMode = !liftMode;

        Rotate(keyboard);

        var keys = keysOn ? new Vector2(Axis(keyboard.dKey, keyboard.aKey), Axis(keyboard.wKey, keyboard.sKey)) : Vector2.zero;
        var velocity = Direction(keys) * manager.moveSpeed + Direction(RingTilt()) * manager.ring.speedAtFullTilt;

        transform.position = ClampToTable(transform.position + velocity * Time.deltaTime);

        // Checked every frame, the ring has no separate "drop" moment to check on
        placed = MatchesTarget();
    }

    // Clamp instead of normalize so small tilts stay slow. Lift mode only uses forward/back
    Vector3 Direction(Vector2 input)
    {
        return Vector3.ClampMagnitude(liftMode ? new Vector3(0f, input.y, 0f) : new Vector3(input.x, 0f, input.y), 1f);
    }

    // -1..1 per axis, from the hand's tilt since the grab
    Vector2 RingTilt()
    {
        var imu = manager.RingImu;
        var ring = manager.ring;
        if (!imu.HasData)
        {
            smoothedTilt = Vector2.zero;  // stop the cube if the connection drops
            return Vector2.zero;
        }

        if (neutralUp == Vector3.zero)
            neutralUp = imu.Up;  // grabbed before the first IMU sample

        var change = imu.Up - neutralUp;
        var tilt = new Vector2(TiltAmount(change[(int)ring.leftRightAxis]), TiltAmount(change[(int)ring.forwardBackAxis]));
        smoothedTilt = Vector2.Lerp(smoothedTilt, tilt, 1f - Mathf.Exp(-Time.deltaTime / ring.smoothing));

        return new Vector2(
            ring.invertTableLeftRight ? -smoothedTilt.x : smoothedTilt.x,
            (liftMode ? ring.invertLiftUpDown : ring.invertTableForwardBack) ? -smoothedTilt.y : smoothedTilt.y);
    }

    float TiltAmount(float change)
    {
        float degrees = Mathf.Asin(Mathf.Clamp(change, -1f, 1f)) * Mathf.Rad2Deg;
        return Mathf.InverseLerp(manager.ring.deadZone, manager.ring.fullTilt, Mathf.Abs(degrees)) * Mathf.Sign(degrees);
    }

    void Rotate(Keyboard keyboard)
    {
        bool keysOn = manager.keyboardAndMouse;
        var arrows = keysOn ? new Vector2(Axis(keyboard.rightArrowKey, keyboard.leftArrowKey), Axis(keyboard.upArrowKey, keyboard.downArrowKey)) : Vector2.zero;
        var degrees = arrows * (manager.keyRotateSpeed * Time.deltaTime) + RingBallDegrees();

        // Right button must be held, otherwise moving the mouse after a grab would turn the cube
        if (keysOn && Mouse.current.rightButton.isPressed)
            degrees += Mouse.current.delta.ReadValue() * manager.mouseRotateSpeed;

        // The two free axes, in X, Y, Z order
        int horizontalAxis = lockedAxis == 0 ? 1 : 0;
        int verticalAxis = lockedAxis == 2 ? 1 : 2;

        // World space, so the controls don't change with the cube's orientation
        transform.Rotate(DesignAxes[horizontalAxis], degrees.x, Space.World);
        transform.Rotate(DesignAxes[verticalAxis], degrees.y, Space.World);
    }

    Vector2 RingBallDegrees()
    {
        var ring = manager.ring;
        var ball = manager.RingBall.Delta;
        if (ring.swapBallAxes)
            ball = new Vector2(ball.y, ball.x);

        return new Vector2(ring.invertBallX ? -ball.x : ball.x, ring.invertBallY ? -ball.y : ball.y) * ring.ballDegreesPerCount;
    }

    static float Axis(KeyControl positive, KeyControl negative)
    {
        return (positive.isPressed ? 1f : 0f) - (negative.isPressed ? 1f : 0f);
    }

    // Uses world bounds so no corner goes through the table or past its edges at any rotation
    Vector3 ClampToTable(Vector3 position)
    {
        var extents = cubeRenderer.bounds.extents;
        float halfWidth = CubeSpawner.TableWidth / 2f, halfDepth = CubeSpawner.TableDepth / 2f;
        return new Vector3(
            Mathf.Clamp(position.x, extents.x - halfWidth, halfWidth - extents.x),
            Mathf.Clamp(position.y, CubeSpawner.TableHeight + extents.y, manager.MaxCubeHeight),
            Mathf.Clamp(position.z, extents.z - halfDepth, halfDepth - extents.z));
    }

    #endregion

    #region Target Match

    // A cube has 24 orientations that look the same, any of them counts
    bool MatchesTarget()
    {
        if (Vector3.Distance(transform.position, ghostBody.position) > manager.matchDistance)
            return false;

        foreach (var face in FaceTurns)
        for (int spin = 0; spin < 4; spin++)
        {
            if (Quaternion.Angle(transform.rotation, ghostBody.rotation * face * Quaternion.Euler(0f, spin * 90f, 0f)) <= manager.matchAngle)
                return true;
        }

        return false;
    }

    #endregion

    #region Visual Feedback

    void RefreshHighlight()
    {
        outline.enabled = grabbed;
        outline.color = ModeColor;
        outline.width = manager.outlineWidth;
        outline.glowStrength = manager.glowStrength;
        outline.glowReach = manager.glowReach;
        guide.SetActive(grabbed && manager.showGuide);
        guideMaterial.SetColor("_UnlitColor", ModeColor);
        greenTint.SetColor("_BaseColor", manager.placedColor);
        cubeRenderer.SetPropertyBlock(placed ? greenTint : null);
        ghostBody.GetChild(0).gameObject.SetActive(!placed);  // hide the ghost fill, it tints the green cube
    }

    void OnGUI()
    {
        DrawAxisPanel();

        if (!grabbed && !placed)
            return;

        labelStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold };
        labelStyle.normal.textColor = placed ? manager.placedColor : ModeColor;

        var above = transform.position + Vector3.up * (cubeRenderer.bounds.extents.y + LabelGap);
        var screen = Camera.main.WorldToScreenPoint(above);
        GUI.Label(new Rect(screen.x - 80f, Screen.height - screen.y - 24f, 160f, 24f), placed ? "Placed" : liftMode ? "Lift mode" : "Table mode", labelStyle);
    }

    void DrawAxisPanel()
    {
        panelStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 15,
            padding = new RectOffset(10, 10, 0, 0),
            normal = { textColor = Color.white },
        };

        bool keys = manager.keyboardAndMouse;  // only show key hints when keys are enabled
        int rowCount = AxisNames.Length + 3;  // + guide, guide rotate, ring status
        float height = PanelRowHeight * rowCount + PanelPadding * 2f;
        DrawRounded(new Rect(PanelMargin, PanelMargin, PanelWidth, height), PanelColor, 10f);

        for (int axis = 0; axis < AxisNames.Length; axis++)
        {
            var row = PanelRow(axis);
            bool locked = axis == lockedAxis;
            if (locked)
                DrawRounded(row, ModeColor, 6f);

            GUI.Label(row, $"{(keys ? $"{axis + 1}   " : "")}{AxisNames[axis]}{(locked ? "   locked" : "")}", panelStyle);
        }

        GUI.Label(PanelRow(AxisNames.Length), $"{(keys ? "G   " : "")}Guide {(manager.showGuide ? "on" : "off")}", panelStyle);
        GUI.Label(PanelRow(AxisNames.Length + 1), $"{(keys ? "R   " : "")}Guide rotate {(manager.guideRotates ? "on" : "off")}", panelStyle);
        GUI.Label(PanelRow(AxisNames.Length + 2), $"Ring {(manager.RingLink.IsConnected ? "connected" : "not connected")}", panelStyle);
    }

    static Rect PanelRow(int index)
    {
        float left = PanelMargin + PanelPadding;
        return new Rect(left, left + PanelRowHeight * index, PanelWidth - PanelPadding * 2f, PanelRowHeight);
    }

    static void DrawRounded(Rect rect, Color color, float radius)
    {
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
    }

    #endregion
}
