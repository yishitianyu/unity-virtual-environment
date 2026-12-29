using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ThreeFloorBuilder
{
    const string Base = "Assets/ThreeFloorCafe";
    static Material wall, wood, frame, glass;
    static int checks;

    [MenuItem("CozyCafe/Build Three Floor Empty Rooms")]
    public static void Build()
    {
        Directory.CreateDirectory(Base + "/Shared");
        for (int i = 1; i <= 3; i++) Directory.CreateDirectory(Base + "/Floor" + i);
        AssetDatabase.Refresh();
        wall = Mat("Plaster", new Color(.86f, .83f, .75f));
        wood = Mat("Floor", new Color(.47f, .32f, .21f));
        frame = Mat("Frames", new Color(.16f, .22f, .21f));
        glass = Mat("WindowGlass", new Color(.53f, .77f, .84f, .18f), true);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        for (int i = 1; i <= 3; i++)
        {
            var root = new GameObject("Floor" + i);
            Box(root, "FloorSlab", new Vector3(0, -.1f, 0), new Vector3(8, .2f, 6), wood);
            // Doorway into the shared stairwell at the front-right corner.
            Box(root, "RightWall", new Vector3(4, 1.5f, .55f), new Vector3(.2f, 3, 4.9f), wall);
            Box(root, "StairDoorHeader", new Vector3(4, 2.6f, -2.45f), new Vector3(.2f, .8f, 1.1f), wall);
            Box(root, "BackWall", new Vector3(0, 1.5f, 3), new Vector3(8, 3, .2f), wall);
            WindowWall(root, "Left", true);
            WindowWall(root, "Front", false, i == 1);
            var content = new GameObject("Decorate_This_Floor");
            content.transform.SetParent(root.transform, false);
            PrefabUtility.SaveAsPrefabAsset(root, Base + "/Floor" + i + "/Floor" + i + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
        var shared = new GameObject("Shared_Stairs_And_Roof");
        Box(shared, "Roof", new Vector3(0, 9.5f, 0), new Vector3(8.4f, .2f, 6.4f), frame);
        for (int f = 0; f < 3; f++)
        {
            float y = f * 3.2f;
            Box(shared, "Landing_" + f, new Vector3(5.6f, y - .1f, -2.55f), new Vector3(3.2f, .2f, .9f), wood);
            if (f == 2) continue;
            Box(shared, "HalfLanding_" + f, new Vector3(5.6f, y + 1.5f, 2.25f), new Vector3(3.2f, .2f, 1.5f), wood);
            for (int s = 0; s < 10; s++)
            {
                float h = (s + 1) * .16f;
                Box(shared, "Stair_" + f + "_A_" + s, new Vector3(4.8f, y + h - .08f, -1.92f + s * .36f), new Vector3(1.2f, .16f, .36f), wood);
                Box(shared, "Stair_" + f + "_B_" + s, new Vector3(6.4f, y + 1.6f + h - .08f, 1.32f - s * .36f), new Vector3(1.2f, .16f, .36f), wood);
            }
            Rail(shared, "FlightA_" + f, new Vector3(5.45f, y + 1, -2.1f), new Vector3(5.45f, y + 2.6f, 1.5f));
            Rail(shared, "FlightB_" + f, new Vector3(7.05f, y + 2.6f, 1.5f), new Vector3(7.05f, y + 4.2f, -2.1f));
            Rail(shared, "FlightBInner_" + f, new Vector3(5.75f, y + 2.6f, 1.5f), new Vector3(5.75f, y + 4.2f, -2.1f));
            Rail(shared, "RearRail_" + f, new Vector3(4.1f, y + 2.6f, 2.95f), new Vector3(7.1f, y + 2.6f, 2.95f));
            Rail(shared, "RearSideRail_" + f, new Vector3(7.12f, y + 2.6f, 1.5f), new Vector3(7.12f, y + 2.6f, 2.95f));
        }
        for (int f = 1; f <= 2; f++)
        {
            Rail(shared, "LandingFront_" + f, new Vector3(4.1f, f * 3.2f + 1, -2.98f), new Vector3(7.1f, f * 3.2f + 1, -2.98f));
            // Floor 2 needs an opening at the start of the next flight.
            float railStart = f == 1 ? 5.42f : 4.1f;
            Rail(shared, "LandingVoid_" + f, new Vector3(railStart, f * 3.2f + 1, -2.1f), new Vector3(5.75f, f * 3.2f + 1, -2.1f));
        }
        Rail(shared, "TopSide", new Vector3(7.12f, 7.4f, -2.98f), new Vector3(7.12f, 7.4f, -2.1f));
        Box(shared, "Foundation", new Vector3(1.5f, -.32f, 0), new Vector3(12, .24f, 7), frame);
        PrefabUtility.SaveAsPrefabAsset(shared, Base + "/Shared/Shared.prefab");
        UnityEngine.Object.DestroyImmediate(shared);
        for (int i = 1; i <= 3; i++)
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            InstantiateFloor(i);
            SetupView(new Vector3(0, (i - 1) * 3.2f + 1.2f, 0), new Vector3(13, 12, -16));
            EditorSceneManager.SaveScene(scene, Base + "/Floor" + i + "/Floor" + i + "_Work.unity");
        }
        scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        for (int i = 1; i <= 3; i++) InstantiateFloor(i);
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "/Shared/Shared.prefab"));
        SetupView(new Vector3(1.4f, 4.1f, 0), new Vector3(17, 13, -20));
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
        Validate();
        Directory.CreateDirectory("Preview");
        Capture("Preview/ThreeFloor_Exterior.png");
        foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            if (go.name.StartsWith("Front") || go.name.StartsWith("Left") || go.name == "Roof") go.SetActive(false);
        Capture("Preview/ThreeFloor_Cutaway.png");
        EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/MainScene.unity", true) };
        AssetDatabase.SaveAssets();
        File.WriteAllText("Preview/validation.txt", "PASS: " + checks + " geometry and prefab checks. Three independent floor prefabs, 3 work scenes, main scene, 40 stair treads.\n");
        Debug.Log("THREE_FLOOR_BUILD_OK checks=" + checks);
    }

    static Material Mat(string name, Color color, bool transparent = false)
    {
        string path = Base + "/Shared/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        if (transparent)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10);
            m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
        }
        EditorUtility.SetDirty(m); return m;
    }

    static GameObject Box(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
        go.transform.SetParent(parent.transform, false); go.transform.localPosition = pos; go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat; return go;
    }

    static void WindowWall(GameObject parent, string prefix, bool left, bool door = false)
    {
        float length = left ? 6 : 8;
        Action<string, float, float, float, float, Material> part = (n, u, y, w, h, m) =>
            Box(parent, prefix + n, left ? new Vector3(-4, y, u) : new Vector3(u, y, -3), left ? new Vector3(.2f, h, w) : new Vector3(w, h, .2f), m);
        part("Header", 0, 2.65f, length, .7f, wall);
        if (door)
        {
            part("SillL", -2.3f, .45f, 3.4f, .9f, wall); part("SillR", 2.3f, .45f, 3.4f, .9f, wall);
            part("DoorFrameL", -.65f, 1.15f, .1f, 2.3f, frame); part("DoorFrameR", .65f, 1.15f, .1f, 2.3f, frame);
        }
        else part("Sill", 0, .45f, length, .9f, wall);
        part("CornerL", -length / 2 + .1f, 1.6f, .2f, 1.4f, wall);
        part("CornerR", length / 2 - .1f, 1.6f, .2f, 1.4f, wall);
        if (door)
        {
            part("GlassL", -2.3f, 1.6f, 3.2f, 1.4f, glass); part("GlassR", 2.3f, 1.6f, 3.2f, 1.4f, glass);
        }
        else { part("Glass", 0, 1.6f, length - .4f, 1.4f, glass); part("Mullion", 0, 1.6f, .08f, 1.4f, frame); }
    }

    static void Rail(GameObject parent, string name, Vector3 a, Vector3 b)
    {
        var beam = Box(parent, name, (a + b) / 2, new Vector3(.07f, .07f, Vector3.Distance(a, b)), frame);
        beam.transform.rotation = Quaternion.LookRotation(b - a);
        int count = Mathf.CeilToInt(Vector3.Distance(a, b) / .35f);
        for (int i = 0; i <= count; i++) Box(parent, name + "_Post" + i, Vector3.Lerp(a, b, (float)i / count) - Vector3.up * .5f, new Vector3(.045f, 1, .045f), frame);
    }

    static void InstantiateFloor(int i)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Base + "/Floor" + i + "/Floor" + i + ".prefab"));
        go.transform.position = new Vector3(0, (i - 1) * 3.2f, 0);
    }

    static void SetupView(Vector3 target, Vector3 offset)
    {
        var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
        camera.transform.position = target + offset; camera.transform.LookAt(target);
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.73f, .8f, .84f);
        camera.fieldOfView = 38; camera.nearClipPlane = .1f; camera.farClipPlane = 100;
        var light = new GameObject("Daylight").AddComponent<Light>(); light.type = LightType.Directional;
        light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, -30, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.65f, .65f, .65f);
    }

    static void Require(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }

    static void Validate()
    {
        Physics.SyncTransforms(); int steps = 0;
        foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
        {
            if (go.name.StartsWith("Stair_")) steps++;
            if (go.GetComponent<BoxCollider>()) Require(go.transform.lossyScale.x > 0 && go.transform.lossyScale.y > 0 && go.transform.lossyScale.z > 0, "Invalid geometry: " + go.name);
        }
        Require(steps == 40, "Expected 40 stair treads");
        for (int i = 1; i <= 3; i++)
        {
            var root = GameObject.Find("Floor" + i);
            Require(PrefabUtility.IsPartOfPrefabInstance(root), "Missing floor prefab link");
            Require(root.transform.Find("Decorate_This_Floor").childCount == 0, "Room is not empty");
            Require(Mathf.Abs(root.transform.position.y - (i - 1) * 3.2f) < .001f, "Incorrect floor elevation");
            Require(!Physics.Raycast(new Vector3(3, (i - 1) * 3.2f + 1, -2.45f), Vector3.right, 1.7f), "Blocked stair doorway");
        }
        Require(!Physics.Raycast(new Vector3(0, 1, -4), Vector3.forward, 2), "Blocked main entrance");
        for (int f = 0; f < 2; f++)
            for (int flight = 0; flight < 2; flight++)
                for (int s = 0; s < 10; s++)
                {
                    float top = f * 3.2f + flight * 1.6f + (s + 1) * .16f;
                    var p = new Vector3(flight == 0 ? 4.8f : 6.4f, top + .01f, flight == 0 ? -1.92f + s * .36f : 1.32f - s * .36f);
                    Require(!Physics.Raycast(p, Vector3.up, 2), "Insufficient stair headroom");
                    Require(Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var hit, .4f) && Mathf.Abs(hit.point.y - top) < .001f, "Incorrect tread elevation");
                }
    }

    static void Capture(string path)
    {
        var camera = Camera.main; var rt = new RenderTexture(1600, 1200, 24); camera.targetTexture = rt;
        camera.Render(); RenderTexture.active = rt; var image = new Texture2D(1600, 1200, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 1200), 0, 0); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(image);
    }
}
