using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// Tools > ErgoGlide > Build Room. Generates the room scene.
/// Overwrites the scene, materials and lighting settings, so the lighting has to be baked again afterwards.
/// </summary>
public static class RoomBuilder
{
    #region Constants

    const string Root = "Assets/ErgoGlide";
    const string SceneDir = Root + "/Scenes";
    const string ScenePath = SceneDir + "/Room.unity";
    const string MaterialDir = Root + "/Materials";
    const string SettingsDir = Root + "/Settings";

    // Inner room size, metres
    const float RoomWidth = 4f;
    const float RoomDepth = 4f;
    const float RoomHeight = 2.8f;
    const float WallThickness = 0.2f;

    // From CubeSpawner so the cube limits match the table
    const float TableWidth = CubeSpawner.TableWidth;
    const float TableDepth = CubeSpawner.TableDepth;
    const float TableHeight = CubeSpawner.TableHeight;

    const float TopThickness = 0.04f;
    const float LegSize = 0.05f;

    #endregion

    #region Menu

    [MenuItem("Tools/ErgoGlide/Build Room")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Directory.CreateDirectory(SceneDir);
        Directory.CreateDirectory(MaterialDir);
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        BuildRoom();
        BuildTable();
        BuildLight();
        BuildCamera();
        BuildVolume();
        BuildProbes();
        BuildTask();
        Lightmapping.lightingSettings = CreateLightingSettings();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        EditorApplication.ExecuteMenuItem("Window/Rendering/Lighting");
    }

    #endregion

    #region Scene

    static void BuildRoom()
    {
        var wall = CreateMaterial("Wall", new Color(0.85f, 0.85f, 0.85f), 0.25f);
        var ceiling = CreateMaterial("Ceiling", new Color(0.9f, 0.9f, 0.9f), 0.15f);
        var floor = CreateMaterial("Floor", new Color(0.68f, 0.69f, 0.7f), 0.35f);

        float outerWidth = RoomWidth + 2f * WallThickness;
        float outerDepth = RoomDepth + 2f * WallThickness;
        float wallOffsetX = (RoomWidth + WallThickness) / 2f;
        float wallOffsetZ = (RoomDepth + WallThickness) / 2f;
        float midHeight = RoomHeight / 2f;

        var room = new GameObject("Room").transform;
        Box("Floor", new Vector3(0f, -WallThickness / 2f, 0f), new Vector3(outerWidth, WallThickness, outerDepth), floor, room);
        Box("Ceiling", new Vector3(0f, RoomHeight + WallThickness / 2f, 0f), new Vector3(outerWidth, WallThickness, outerDepth), ceiling, room);
        Box("Wall Back", new Vector3(0f, midHeight, wallOffsetZ), new Vector3(outerWidth, RoomHeight, WallThickness), wall, room);
        Box("Wall Front", new Vector3(0f, midHeight, -wallOffsetZ), new Vector3(outerWidth, RoomHeight, WallThickness), wall, room);
        Box("Wall Left", new Vector3(-wallOffsetX, midHeight, 0f), new Vector3(WallThickness, RoomHeight, RoomDepth), wall, room);
        Box("Wall Right", new Vector3(wallOffsetX, midHeight, 0f), new Vector3(WallThickness, RoomHeight, RoomDepth), wall, room);
    }

    static void BuildTable()
    {
        var top = CreateMaterial("TableTop", new Color(0.78f, 0.8f, 0.82f), 0.45f);
        var legs = CreateMaterial("TableLeg", new Color(0.35f, 0.36f, 0.38f), 0.55f, 1f);

        var table = new GameObject("Table").transform;
        Box("Top", new Vector3(0f, TableHeight - TopThickness / 2f, 0f), new Vector3(TableWidth, TopThickness, TableDepth), top, table);

        float legHeight = TableHeight - TopThickness;
        float legX = TableWidth / 2f - LegSize * 2f;
        float legZ = TableDepth / 2f - LegSize * 2f;
        foreach (var sx in new[] { -1f, 1f })
        foreach (var sz in new[] { -1f, 1f })
            Box("Leg", new Vector3(sx * legX, legHeight / 2f, sz * legZ), new Vector3(LegSize, legHeight, LegSize), legs, table);
    }

    static void BuildLight()
    {
        var go = new GameObject("Ceiling Light");
        go.transform.SetPositionAndRotation(new Vector3(0f, RoomHeight - 0.1f, 0f), Quaternion.Euler(90f, 0f, 0f));

        var hd = go.AddHDLight(LightType.Rectangle);
        hd.EnableShadows(true);
        hd.SetShadowResolution(2048);

        var light = go.GetComponent<Light>();
        light.areaSize = new Vector2(2.4f, 1.2f);  // metres
        light.lightUnit = LightUnit.Nits;
        light.intensity = 2200f;
        light.useColorTemperature = true;
        light.colorTemperature = 6500f;  // neutral white
        // Mixed: realtime shadows for the cube, baked bounce light
        light.lightmapBakeType = LightmapBakeType.Mixed;
    }

    static void BuildCamera()
    {
        var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(HDAdditionalCameraData)) { tag = "MainCamera" };
        var position = new Vector3(0f, 1.45f, -1.25f);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(new Vector3(0f, 0.85f, 0.1f) - position));

        var camera = go.GetComponent<Camera>();
        camera.fieldOfView = 50f;
        camera.nearClipPlane = 0.05f;
        go.GetComponent<HDAdditionalCameraData>().dithering = true;
    }

    static void BuildVolume()
    {
        const string path = SettingsDir + "/RoomVolume.asset";
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var environment = Add<VisualEnvironment>(profile);
        environment.skyType.Override(0);
        environment.skyAmbientMode.Override(SkyAmbientMode.Static);

        var exposure = Add<Exposure>(profile);
        exposure.mode.Override(ExposureMode.Fixed);
        exposure.fixedExposure.Override(7f);  // EV100, no rebake needed to change it

        Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);

        var occlusion = Add<ScreenSpaceAmbientOcclusion>(profile);
        occlusion.intensity.Override(1f);
        occlusion.radius.Override(0.6f);

        var contact = Add<ContactShadows>(profile);
        contact.enable.Override(true);
        contact.length.Override(0.15f);

        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(0.15f);
        bloom.threshold.Override(1f);

        var volume = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static void BuildProbes()
    {
        new GameObject("Probe Volume", typeof(ProbeVolume)).GetComponent<ProbeVolume>().mode = ProbeVolume.Mode.Global;

        var reflection = new GameObject("Reflection Probe", typeof(HDAdditionalReflectionData)).GetComponent<HDAdditionalReflectionData>();
        reflection.transform.position = new Vector3(0f, RoomHeight / 2f, 0f);
        reflection.mode = ProbeSettings.Mode.Baked;
        reflection.influenceVolume.shape = InfluenceShape.Box;
        reflection.influenceVolume.boxSize = new Vector3(RoomWidth, RoomHeight, RoomDepth);
    }

    static void BuildTask()
    {
        var ghostColor = new Color(1f, 0.45f, 0.1f);
        var spawner = new GameObject("Manager", typeof(CubeSpawner)).GetComponent<CubeSpawner>();
        spawner.cubeMaterial = CreateMaterial("Cube", new Color(0.9f, 0.35f, 0.05f), 0.4f);
        spawner.ghostLineMaterial = CreateUnlitMaterial("GhostLine", ghostColor, false);
        ghostColor.a = 0.2f;
        spawner.ghostFillMaterial = CreateUnlitMaterial("GhostFill", ghostColor, true);
    }

    #endregion

    #region Helpers

    static LightingSettings CreateLightingSettings()
    {
        var settings = new LightingSettings
        {
            bakedGI = true,
            realtimeGI = false,
            mixedBakeMode = MixedLightingMode.IndirectOnly,
            lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
            lightmapResolution = 30,
            lightmapMaxSize = 2048,
            directSampleCount = 64,
            indirectSampleCount = 1024,
            environmentSampleCount = 64,
            maxBounces = 6,
        };
        AssetDatabase.CreateAsset(settings, SettingsDir + "/RoomLighting.lighting");
        return settings;
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var component = profile.Add<T>();
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    static Material CreateMaterial(string name, Color color, float smoothness, float metallic = 0f)
    {
        var material = new Material(Shader.Find("HDRP/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        AssetDatabase.CreateAsset(material, $"{MaterialDir}/{name}.mat");
        return material;
    }

    static Material CreateUnlitMaterial(string name, Color color, bool transparent)
    {
        var material = new Material(Shader.Find("HDRP/Unlit"));
        material.SetColor("_UnlitColor", color);
        HDMaterial.SetSurfaceType(material, transparent);
        AssetDatabase.CreateAsset(material, $"{MaterialDir}/{name}.mat");
        return material;
    }

    static void Box(string name, Vector3 center, Vector3 size, Material material, Transform parent)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.position = center;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        box.isStatic = true;
    }

    #endregion
}
