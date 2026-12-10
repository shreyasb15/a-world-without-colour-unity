using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AWWC.Painting.Editor
{
    /// <summary>
    /// Builds the painting prototype's content as ordinary Unity assets: materials, meshes,
    /// tool data, prefabs and the "PaintingPrototype" scene. Everything it creates can then be
    /// edited by hand in Unity.
    ///
    /// Materials, tool assets and Paint Settings are only created when missing, so edits to them
    /// survive a rebuild. Prefabs and the scene are regenerated from scratch.
    /// Menu: AWWC > Rebuild Painting Prototype.
    /// </summary>
    public static class PrototypeBuilder
    {
        const string Root = "Assets/_Project";
        const string MaterialsDir = Root + "/Materials";
        const string PaintableMaterialsDir = MaterialsDir + "/Paintable";
        const string PropMaterialsDir = MaterialsDir + "/Props";
        const string MeshesDir = Root + "/Meshes/Primitives";
        const string PrefabsDir = Root + "/Prefabs";
        const string PropPrefabsDir = PrefabsDir + "/Props";
        const string ToolsDir = Root + "/Tools";
        const string SettingsDir = Root + "/Settings";
        const string ScenesDir = Root + "/Scenes";
        public const string ScenePath = ScenesDir + "/PaintingPrototype.unity";
        const string InputPath = Root + "/Input/PainterControls.inputactions";
        const string PaintableShaderName = "AWWC/Paintable Lit";
        const string StampShaderPath = Root + "/Shaders/PaintStamp.shader";

        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        // The "true colours" that come back when each kind of object is painted.
        static readonly (string name, string hex)[] PaintableColours =
        {
            ("Road", "#4A6FA5"), ("RoadLine", "#F2C94C"), ("Sidewalk", "#E8D5B0"), ("Curb", "#D9826A"),
            ("Grass", "#6DBE45"), ("Path", "#D8C3A0"),
            ("FenceBoard", "#A0612F"), ("FencePost", "#7A4524"),
            ("WallCream", "#F3E6C8"), ("WallBlue", "#A9CCE3"), ("RoofTerracotta", "#C8553D"), ("RoofSlate", "#5D6D7E"),
            ("DoorGreen", "#2E8B57"), ("DoorYellow", "#F4B942"), ("Window", "#8FD3F4"), ("FlowerBox", "#8E5A3C"),
            ("Chimney", "#B5523B"),
            ("CarYellow", "#F2C230"), ("CarBlue", "#3E7CC9"), ("CarWindow", "#BFE6F7"), ("Tyre", "#2B2B2B"),
            ("Headlight", "#FFF4C2"),
            ("Hydrant", "#D7263D"), ("Trunk", "#8B5A2B"), ("Leaves", "#4CAF50"), ("LeavesDark", "#3E8E41"),
            ("LampPole", "#2F4F4F"), ("LampHead", "#FFE08A"), ("Bin", "#3C8D5A"),
            ("BenchWood", "#B07040"), ("BenchMetal", "#444C55"),
        };

        // Ordinary (non-paintable) URP Lit materials.
        static readonly (string name, string hex)[] PropColours =
        {
            ("Ground", "#9C9C9C"), ("CityBlock", "#B4B4B6"),
            ("BarrierRed", "#E03C31"), ("BarrierWhite", "#F5F5F5"),
            ("BucketRed", "#E04848"), ("BucketYellow", "#F2C94C"), ("BucketGreen", "#4CAF50"), ("BucketBlue", "#3E7CC9"),
            ("BucketPaint", "#2F6FE0"), ("Pallet", "#B08050"),
            ("TruckBody", "#F4EEE2"), ("TruckTrim", "#E04848"), ("TruckGlass", "#9FD8F0"), ("TruckInterior", "#3A3F55"), ("TruckTyre", "#2B2B2B"),
            ("BrushHandle", "#C0502A"), ("RollerHandle", "#2D5DA8"), ("ToolMetal", "#B8BCC2"), ("ToolTip", "#F2F2F2"),
        };

        [MenuItem("AWWC/Rebuild Painting Prototype", priority = 0)]
        static void BuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild Painting Prototype",
                    "This regenerates the prototype's prefabs and the PaintingPrototype scene, replacing any edits made to them.\n\n" +
                    "Materials, tool assets and Paint Settings are kept if they already exist.",
                    "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>Entry point for batch mode: -executeMethod AWWC.Painting.Editor.PrototypeBuilder.BuildFromCommandLine</summary>
        public static void BuildFromCommandLine()
        {
            Build();
            Debug.Log("AWWC: painting prototype built.");
        }

        public static void Build()
        {
            MeshCache.Clear();
            MaterialCache.Clear();
            foreach (var dir in new[] { PaintableMaterialsDir, PropMaterialsDir, MeshesDir, PropPrefabsDir, ToolsDir, SettingsDir, ScenesDir })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();

            HudBuilder.ConfigureSprites();
            FeedbackBuilder.ConfigureTextures();
            CreateMaterials();
            var settings = CreatePaintSettings();
            var tools = CreateTools();
            ApplyToolPresentation(tools);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (actions == null) throw new FileNotFoundException("Missing input actions at " + InputPath);

            var catalogue = ShopBuilder.CreateUpgrades();
            var props = CreatePropPrefabs();
            var player = CreatePlayerPrefab(actions, tools, catalogue);
            var hud = HudBuilder.Create($"{PrefabsDir}/HUD.prefab");
            var row = ShopBuilder.CreateRowPrefab($"{PrefabsDir}/ShopRow.prefab");
            var shop = ShopBuilder.CreateShopPrefab($"{PrefabsDir}/ShopUI.prefab", row,
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/sfx_purchase.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/sfx_denied.wav"));

            CreateScene(settings, props, player, hud, shop, actions);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ assets

        static void CreateMaterials()
        {
            var paintable = Shader.Find(PaintableShaderName);
            if (paintable == null) throw new FileNotFoundException("Shader not found: " + PaintableShaderName);
            var lit = Shader.Find("Universal Render Pipeline/Lit");

            foreach (var (name, hex) in PaintableColours)
                MaterialCache[name] = GetOrCreateMaterial($"{PaintableMaterialsDir}/M_{name}.mat", paintable, hex, null);
            foreach (var (name, hex) in PropColours)
                MaterialCache[name] = GetOrCreateMaterial($"{PropMaterialsDir}/M_{name}.mat", lit, hex, m => m.SetFloat("_Smoothness", 0.2f));
        }

        static Material GetOrCreateMaterial(string path, Shader shader, string hex, System.Action<Material> setup)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            ColorUtility.TryParseHtmlString(hex, out var colour);
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", colour);
            setup?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static PaintSettings CreatePaintSettings()
        {
            string path = SettingsDir + "/PaintSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PaintSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PaintSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            if (settings.stampShader == null)
            {
                settings.stampShader = AssetDatabase.LoadAssetAtPath<Shader>(StampShaderPath);
                EditorUtility.SetDirty(settings);
            }
            return settings;
        }

        static PaintToolDefinition[] CreateTools()
        {
            return new[]
            {
                GetOrCreateTool("Tool_Brush", t =>
                {
                    t.displayName = "Brush";
                    t.description = "Small and precise. The only tool for fine details.";
                    t.reach = 3f; t.halfWidth = 0f; t.radius = 0.22f;
                    t.edgeSoftness = 0.03f; t.edgeNoise = 0.35f; t.edgeNoiseFrequency = 4f; t.maxStrokeJoin = 1f;
                }),
                GetOrCreateTool("Tool_Roller", t =>
                {
                    t.displayName = "Roller";
                    t.description = "A wide stripe in one pass. Great on walls and floors.";
                    t.reach = 4f; t.halfWidth = 0.3f; t.radius = 0.14f;
                    t.edgeSoftness = 0.03f; t.edgeNoise = 0.2f; t.edgeNoiseFrequency = 3f; t.maxStrokeJoin = 1.5f;
                }),
                GetOrCreateTool("Tool_WideRoller", t =>
                {
                    t.displayName = "Wide Roller";
                    t.description = "A 2 m roller on an extension pole. Reaches the second floor.";
                    t.reach = 5.5f; t.halfWidth = 0.9f; t.radius = 0.18f;
                    t.edgeSoftness = 0.04f; t.edgeNoise = 0.18f; t.edgeNoiseFrequency = 2f; t.maxStrokeJoin = 2f;
                }),
            };
        }

        /// <summary>Fills in icon, sound pitch and splatter for tools that don't have an icon yet.</summary>
        static void ApplyToolPresentation(PaintToolDefinition[] tools)
        {
            (string icon, float pitch, float splatter)[] looks =
            {
                ("icon_brush.png", 1.25f, 28f),
                ("icon_roller.png", 1.0f, 45f),
                ("icon_wide_roller.png", 0.82f, 70f),
            };
            for (int i = 0; i < tools.Length && i < looks.Length; i++)
            {
                if (tools[i].icon != null) continue;
                tools[i].icon = HudBuilder.LoadSprite(looks[i].icon);
                tools[i].paintSoundPitch = looks[i].pitch;
                tools[i].splatterPerSecond = looks[i].splatter;
                EditorUtility.SetDirty(tools[i]);
            }
        }

        static PaintToolDefinition GetOrCreateTool(string name, System.Action<PaintToolDefinition> setup)
        {
            string path = $"{ToolsDir}/{name}.asset";
            var tool = AssetDatabase.LoadAssetAtPath<PaintToolDefinition>(path);
            if (tool != null) return tool;
            tool = ScriptableObject.CreateInstance<PaintToolDefinition>();
            setup(tool);
            AssetDatabase.CreateAsset(tool, path);
            return tool;
        }

        /// <summary>Faces of a box (in the part's own space) that are hidden against something else.</summary>
        [System.Flags]
        enum Hide { None = 0, PosX = 1, NegX = 2, PosY = 4, NegY = 8, PosZ = 16, NegZ = 32, EndsZ = PosZ | NegZ, SidesX = PosX | NegX }

        static readonly (Hide flag, Vector3 dir)[] HideDirs =
        {
            (Hide.PosX, Vector3.right), (Hide.NegX, Vector3.left), (Hide.PosY, Vector3.up),
            (Hide.NegY, Vector3.down), (Hide.PosZ, Vector3.forward), (Hide.NegZ, Vector3.back),
        };

        /// <summary>
        /// A primitive mesh with the given size baked in and paint UVs added, saved as an asset.
        /// Hidden faces are left out so they don't count as surface that can never be painted:
        /// the ones listed in <paramref name="hide"/>, and (if <paramref name="dropDownFacing"/>)
        /// any face that points at the ground once rotated by <paramref name="euler"/>.
        /// </summary>
        static Mesh PaintMesh(PrimitiveType type, Vector3 size, Hide hide, bool dropDownFacing, Vector3 euler)
        {
            string key = $"{type}_{F(size.x)}x{F(size.y)}x{F(size.z)}";
            if (hide != Hide.None) key += $"_h{(int)hide}";
            if (dropDownFacing) key += euler == Vector3.zero ? "_d" : $"_d{F(euler.x)}_{F(euler.y)}_{F(euler.z)}";
            if (MeshCache.TryGetValue(key, out var cached)) return cached;
            string path = $"{MeshesDir}/{key}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                var rotation = Quaternion.Euler(euler);
                mesh = PaintUVTools.CreatePaintableCopy(BuiltinMesh(type), size, key, n =>
                {
                    if (dropDownFacing && (rotation * n).y < -0.5f) return false;
                    foreach (var (flag, dir) in HideDirs)
                        if ((hide & flag) != 0 && Vector3.Dot(n, dir) > 0.9f) return false;
                    return true;
                });
                AssetDatabase.CreateAsset(mesh, path);
            }
            MeshCache[key] = mesh;
            return mesh;
        }

        static Mesh BuiltinMesh(PrimitiveType type) => Resources.GetBuiltinResource<Mesh>(type + ".fbx");

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', 'p');

        // ------------------------------------------------------------------ part helpers

        /// <summary>A paintable piece of a prop: own mesh (size baked in), collider and PaintableSurface.</summary>
        static GameObject Paintable(Transform parent, string name, PrimitiveType type, Vector3 size, Vector3 pos, string material,
            Vector3 euler = default, bool collider = true, Hide hide = Hide.None)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            // Spheres keep their undersides (you can stand under a tree); boxes and cylinders don't.
            var mesh = PaintMesh(type, size, hide, type != PrimitiveType.Sphere, euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialCache[material];
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<PaintableSurface>();
            go.isStatic = true;
            return go;
        }

        /// <summary>A plain, non-paintable primitive (scaled transform).</summary>
        static GameObject Plain(Transform parent, string name, PrimitiveType type, Vector3 scale, Vector3 pos, string material, Vector3 euler = default, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = BuiltinMesh(type);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialCache[material];
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ props

        class Props
        {
            public GameObject streetSegment, fence, houseA, houseB, carYellow, carBlue, tree, hydrant, lamp, bin, bench, bucket, barrier, shopTruck;
        }

        static Props CreatePropPrefabs()
        {
            var p = new Props();
            p.streetSegment = SavePrefab(BuildStreetSegment(), $"{PropPrefabsDir}/StreetSegment.prefab");
            p.fence = SavePrefab(BuildFence(), $"{PropPrefabsDir}/FenceSection.prefab");
            p.houseA = SavePrefab(BuildHouse("House_A", "WallCream", "RoofTerracotta", "DoorGreen"), $"{PropPrefabsDir}/House_A.prefab");
            p.houseB = SavePrefab(BuildHouse("House_B", "WallBlue", "RoofSlate", "DoorYellow"), $"{PropPrefabsDir}/House_B.prefab");
            p.carYellow = SavePrefab(BuildCar("Car_Yellow", "CarYellow"), $"{PropPrefabsDir}/Car_Yellow.prefab");
            p.carBlue = SavePrefab(BuildCar("Car_Blue", "CarBlue"), $"{PropPrefabsDir}/Car_Blue.prefab");
            p.tree = SavePrefab(BuildTree(), $"{PropPrefabsDir}/Tree.prefab");
            p.hydrant = SavePrefab(BuildHydrant(), $"{PropPrefabsDir}/Hydrant.prefab");
            p.lamp = SavePrefab(BuildLamp(), $"{PropPrefabsDir}/StreetLamp.prefab");
            p.bin = SavePrefab(BuildBin(), $"{PropPrefabsDir}/Bin.prefab");
            p.bench = SavePrefab(BuildBench(), $"{PropPrefabsDir}/Bench.prefab");
            p.bucket = SavePrefab(BuildPaintBucket(), $"{PrefabsDir}/PaintBucket_Refill.prefab");
            p.shopTruck = SavePrefab(BuildShopTruck(), $"{PrefabsDir}/PaintsAndCo_Truck.prefab");
            p.barrier = SavePrefab(BuildBarrier(), $"{PropPrefabsDir}/ConstructionBarrier.prefab");
            return p;
        }

        // A 20 m stretch of street running along +Z: road, lane dashes, curbs, sidewalks, verges.
        static GameObject BuildStreetSegment()
        {
            var root = new GameObject("StreetSegment").transform;
            Paintable(root, "Road", PrimitiveType.Cube, new Vector3(8f, 0.2f, 20f), new Vector3(0f, -0.1f, 10f), "Road", hide: Hide.SidesX | Hide.EndsZ);
            for (int i = 0; i < 4; i++)
                Paintable(root, $"LaneDash_{i}", PrimitiveType.Cube, new Vector3(0.2f, 0.04f, 2.5f), new Vector3(0f, 0.005f, 2.5f + i * 5f), "RoadLine", collider: false);
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                Paintable(root, $"Curb_{s}", PrimitiveType.Cube, new Vector3(0.25f, 0.34f, 20f), new Vector3(side * 4.125f, 0.0f, 10f), "Curb", hide: Hide.EndsZ);
                // The sidewalk's road-side face is hidden behind the curb.
                Paintable(root, $"Sidewalk_{s}", PrimitiveType.Cube, new Vector3(2.75f, 0.3f, 20f), new Vector3(side * 5.625f, 0.0f, 10f), "Sidewalk",
                    hide: Hide.EndsZ | (side < 0 ? Hide.PosX : Hide.NegX));
            }
            Paintable(root, "Verge_L", PrimitiveType.Cube, new Vector3(8f, 0.2f, 20f), new Vector3(-11f, -0.05f, 10f), "Grass", hide: Hide.SidesX | Hide.EndsZ);
            Paintable(root, "Verge_R", PrimitiveType.Cube, new Vector3(4f, 0.2f, 20f), new Vector3(9f, -0.05f, 10f), "Grass", hide: Hide.SidesX | Hide.EndsZ);
            return root.gameObject;
        }

        // A 4 m wooden fence panel running along +Z.
        static GameObject BuildFence()
        {
            var root = new GameObject("FenceSection").transform;
            Paintable(root, "Post_A", PrimitiveType.Cube, new Vector3(0.15f, 1.8f, 0.15f), new Vector3(0f, 0.9f, 0f), "FencePost");
            Paintable(root, "Post_B", PrimitiveType.Cube, new Vector3(0.15f, 1.8f, 0.15f), new Vector3(0f, 0.9f, 4f), "FencePost");
            Paintable(root, "Boards", PrimitiveType.Cube, new Vector3(0.08f, 1.5f, 3.85f), new Vector3(0f, 0.85f, 2f), "FenceBoard", hide: Hide.EndsZ);
            Paintable(root, "TopRail", PrimitiveType.Cube, new Vector3(0.14f, 0.12f, 4f), new Vector3(0f, 1.66f, 2f), "FencePost");
            return root.gameObject;
        }

        // A small house facing +X (towards the road when placed on the left side).
        static GameObject BuildHouse(string name, string wall, string roof, string door)
        {
            var root = new GameObject(name).transform;
            Paintable(root, "Walls", PrimitiveType.Cube, new Vector3(6f, 3.2f, 7f), new Vector3(0f, 1.6f, 0f), wall, hide: Hide.PosY);
            Paintable(root, "Roof", PrimitiveType.Cube, new Vector3(4.6f, 4.6f, 7.4f), new Vector3(0f, 3.2f, 0f), roof, new Vector3(0f, 0f, 45f));
            Paintable(root, "Chimney", PrimitiveType.Cube, new Vector3(0.6f, 1.6f, 0.6f), new Vector3(-1.2f, 5.2f, 1.8f), "Chimney");
            Paintable(root, "Door", PrimitiveType.Cube, new Vector3(0.1f, 2.1f, 1.1f), new Vector3(3.03f, 1.05f, 0f), door, hide: Hide.NegX);
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                Paintable(root, $"Window_{(z < 0 ? "A" : "B")}", PrimitiveType.Cube, new Vector3(0.1f, 1.1f, 1.3f), new Vector3(3.03f, 1.8f, z), "Window", hide: Hide.NegX);
                Paintable(root, $"FlowerBox_{(z < 0 ? "A" : "B")}", PrimitiveType.Cube, new Vector3(0.35f, 0.3f, 1.4f), new Vector3(3.2f, 1.1f, z), "FlowerBox", hide: Hide.NegX);
            }
            Paintable(root, "Path", PrimitiveType.Cube, new Vector3(2f, 0.12f, 1.2f), new Vector3(4f, 0.06f, 0f), "Path", collider: false);
            return root.gameObject;
        }

        // A boxy car pointing along +Z.
        static GameObject BuildCar(string name, string body)
        {
            var root = new GameObject(name).transform;
            Paintable(root, "Body", PrimitiveType.Cube, new Vector3(1.8f, 0.7f, 4.2f), new Vector3(0f, 0.7f, 0f), body);
            // The cabin is all glass with a painted roof on top.
            Paintable(root, "Cabin", PrimitiveType.Cube, new Vector3(1.56f, 0.5f, 2.1f), new Vector3(0f, 1.3f, -0.2f), "CarWindow", hide: Hide.PosY);
            Paintable(root, "CabinRoof", PrimitiveType.Cube, new Vector3(1.66f, 0.1f, 2.3f), new Vector3(0f, 1.6f, -0.2f), body);
            foreach (float x in new[] { -0.6f, 0.6f })
                Paintable(root, $"Headlight_{(x < 0 ? "L" : "R")}", PrimitiveType.Cube, new Vector3(0.35f, 0.18f, 0.06f), new Vector3(x, 0.82f, 2.1f), "Headlight", collider: false, hide: Hide.NegZ);
            int i = 0;
            foreach (float x in new[] { -0.86f, 0.86f })
            foreach (float z in new[] { -1.35f, 1.35f })
                Paintable(root, $"Wheel_{i++}", PrimitiveType.Cylinder, new Vector3(0.7f, 0.15f, 0.7f), new Vector3(x, 0.35f, z), "Tyre", new Vector3(0f, 0f, 90f));
            return root.gameObject;
        }

        static GameObject BuildTree()
        {
            var root = new GameObject("Tree").transform;
            Paintable(root, "Trunk", PrimitiveType.Cylinder, new Vector3(0.35f, 1.5f, 0.35f), new Vector3(0f, 1.5f, 0f), "Trunk", hide: Hide.PosY);
            Paintable(root, "Leaves_Main", PrimitiveType.Sphere, new Vector3(2.6f, 2.4f, 2.6f), new Vector3(0f, 3.7f, 0f), "Leaves");
            Paintable(root, "Leaves_A", PrimitiveType.Sphere, new Vector3(1.9f, 1.8f, 1.9f), new Vector3(0.7f, 4.4f, 0.3f), "LeavesDark");
            Paintable(root, "Leaves_B", PrimitiveType.Sphere, new Vector3(1.6f, 1.5f, 1.6f), new Vector3(-0.7f, 4.2f, -0.4f), "Leaves");
            return root.gameObject;
        }

        static GameObject BuildHydrant()
        {
            var root = new GameObject("Hydrant").transform;
            Paintable(root, "Body", PrimitiveType.Cylinder, new Vector3(0.35f, 0.4f, 0.35f), new Vector3(0f, 0.4f, 0f), "Hydrant", hide: Hide.PosY);
            Paintable(root, "Cap", PrimitiveType.Sphere, new Vector3(0.36f, 0.3f, 0.36f), new Vector3(0f, 0.82f, 0f), "Hydrant");
            Paintable(root, "Nozzles", PrimitiveType.Cylinder, new Vector3(0.14f, 0.28f, 0.14f), new Vector3(0f, 0.55f, 0f), "Hydrant", new Vector3(0f, 0f, 90f), collider: false);
            return root.gameObject;
        }

        // A street lamp whose arm reaches out along +X.
        static GameObject BuildLamp()
        {
            var root = new GameObject("StreetLamp").transform;
            Paintable(root, "Pole", PrimitiveType.Cylinder, new Vector3(0.14f, 2.2f, 0.14f), new Vector3(0f, 2.2f, 0f), "LampPole");
            Paintable(root, "Arm", PrimitiveType.Cube, new Vector3(1.3f, 0.1f, 0.1f), new Vector3(0.6f, 4.3f, 0f), "LampPole");
            Paintable(root, "Head", PrimitiveType.Cube, new Vector3(0.6f, 0.16f, 0.4f), new Vector3(1.2f, 4.22f, 0f), "LampHead");
            return root.gameObject;
        }

        static GameObject BuildBin()
        {
            var root = new GameObject("Bin").transform;
            Paintable(root, "Body", PrimitiveType.Cylinder, new Vector3(0.6f, 0.45f, 0.6f), new Vector3(0f, 0.45f, 0f), "Bin", hide: Hide.PosY);
            Paintable(root, "Lid", PrimitiveType.Cylinder, new Vector3(0.66f, 0.04f, 0.66f), new Vector3(0f, 0.93f, 0f), "BenchMetal");
            return root.gameObject;
        }

        // A bench facing +X.
        static GameObject BuildBench()
        {
            var root = new GameObject("Bench").transform;
            Paintable(root, "Seat", PrimitiveType.Cube, new Vector3(0.5f, 0.08f, 1.8f), new Vector3(0f, 0.45f, 0f), "BenchWood");
            Paintable(root, "Back", PrimitiveType.Cube, new Vector3(0.06f, 0.5f, 1.8f), new Vector3(-0.22f, 0.78f, 0f), "BenchWood");
            foreach (float z in new[] { -0.8f, 0.8f })
                Paintable(root, $"Leg_{(z < 0 ? "A" : "B")}", PrimitiveType.Cube, new Vector3(0.45f, 0.42f, 0.08f), new Vector3(0f, 0.21f, z), "BenchMetal");
            return root.gameObject;
        }

        // The colourful paint bucket the player refills from. Not paintable.
        static GameObject BuildPaintBucket()
        {
            var root = new GameObject("PaintBucket_Refill");
            var t = root.transform;
            Plain(t, "Pallet", PrimitiveType.Cube, new Vector3(1.8f, 0.2f, 1.8f), new Vector3(0f, 0.1f, 0f), "Pallet");
            string[] stripes = { "BucketRed", "BucketYellow", "BucketGreen", "BucketBlue" };
            for (int i = 0; i < stripes.Length; i++)
                Plain(t, $"Stripe_{i}", PrimitiveType.Cylinder, new Vector3(1.4f, 0.15f, 1.4f), new Vector3(0f, 0.35f + i * 0.3f, 0f), stripes[i]);
            Plain(t, "Paint", PrimitiveType.Cylinder, new Vector3(1.3f, 0.02f, 1.3f), new Vector3(0f, 1.42f, 0f), "BucketPaint");
            Plain(t, "Rim", PrimitiveType.Cylinder, new Vector3(1.46f, 0.03f, 1.46f), new Vector3(0f, 1.4f, 0f), "ToolMetal");
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.75f, 0f);
            box.size = new Vector3(1.8f, 1.5f, 1.8f);
            var station = root.AddComponent<RefillStation>();
            station.prompt = "Refill paint";
            return root;
        }

        // Red/white construction barrier across X (16 m), with a solid collider. Not paintable.
        // The Paints & Co. truck: a van facing +Z with its serving hatch on the +X side. Not paintable.
        static GameObject BuildShopTruck()
        {
            var root = new GameObject("PaintsAndCo_Truck");
            var t = root.transform;
            Plain(t, "Body", PrimitiveType.Cube, new Vector3(2.3f, 2.3f, 4.6f), new Vector3(0f, 1.55f, -0.4f), "TruckBody");
            Plain(t, "Cab", PrimitiveType.Cube, new Vector3(2.2f, 1.7f, 1.5f), new Vector3(0f, 1.2f, 2.65f), "TruckTrim");
            Plain(t, "Windscreen", PrimitiveType.Cube, new Vector3(2.0f, 0.6f, 0.06f), new Vector3(0f, 1.65f, 3.41f), "TruckGlass", shadows: false);
            Plain(t, "Stripe", PrimitiveType.Cube, new Vector3(2.32f, 0.22f, 4.62f), new Vector3(0f, 0.75f, -0.4f), "TruckTrim");
            int w = 0;
            foreach (float x in new[] { -1.05f, 1.05f })
            foreach (float z in new[] { -1.9f, 2.4f })
                Plain(t, $"Wheel_{w++}", PrimitiveType.Cylinder, new Vector3(0.8f, 0.14f, 0.8f), new Vector3(x, 0.4f, z), "TruckTyre", new Vector3(0f, 0f, 90f));

            // Serving hatch with shelves of paint cans
            Plain(t, "Hatch", PrimitiveType.Cube, new Vector3(0.06f, 1.2f, 3.2f), new Vector3(1.13f, 1.95f, -0.4f), "TruckInterior", shadows: false);
            string[] canColours = { "BucketRed", "BucketYellow", "BucketGreen", "BucketBlue", "BarrierWhite" };
            var random = new System.Random(4);
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float y = 1.48f + shelf * 0.4f;
                Plain(t, $"Shelf_{shelf}", PrimitiveType.Cube, new Vector3(0.3f, 0.04f, 3.1f), new Vector3(1.0f, y - 0.02f, -0.4f), "Pallet", shadows: false);
                for (int c = 0; c < 9; c++)
                    Plain(t, $"Can_{shelf}_{c}", PrimitiveType.Cylinder, new Vector3(0.2f, 0.12f, 0.2f), new Vector3(1.03f, y + 0.12f, -1.8f + c * 0.35f),
                        canColours[random.Next(canColours.Length)], shadows: false);
            }
            Plain(t, "Counter", PrimitiveType.Cube, new Vector3(0.45f, 0.08f, 3.3f), new Vector3(1.32f, 1.33f, -0.4f), "Pallet");

            // Striped awning over the hatch
            for (int i = 0; i < 7; i++)
                Plain(t, $"Awning_{i}", PrimitiveType.Cube, new Vector3(0.9f, 0.05f, 0.5f), new Vector3(1.5f, 2.72f, -1.9f + i * 0.5f),
                    i % 2 == 0 ? "TruckTrim" : "BarrierWhite", new Vector3(0f, 0f, -14f));

            // Giant paint can on the roof
            Plain(t, "RoofCan", PrimitiveType.Cylinder, new Vector3(1.2f, 0.45f, 1.2f), new Vector3(0f, 3.15f, -1.4f), "BucketRed");
            Plain(t, "RoofCanPaint", PrimitiveType.Cylinder, new Vector3(1.1f, 0.02f, 1.1f), new Vector3(0f, 3.61f, -1.4f), "BucketYellow");

            // Sign board with the shop name on both sides
            Plain(t, "SignBoard", PrimitiveType.Cube, new Vector3(0.12f, 0.7f, 2.6f), new Vector3(0f, 3.1f, 0.6f), "TruckTrim");
            SignText(t, "Sign_Right", new Vector3(0.07f, 3.1f, 0.6f), -90f);
            SignText(t, "Sign_Left", new Vector3(-0.07f, 3.1f, 0.6f), 90f);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.6f, 0.3f);
            box.size = new Vector3(2.5f, 3.2f, 6.4f);
            var station = root.AddComponent<ShopStation>();
            station.prompt = "Open Paints & Co.";
            return root;
        }

        static void SignText(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(250f, 60f);
            rt.localPosition = position;
            rt.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rt.localScale = Vector3.one * 0.01f;
            var label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(go.transform, false);
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            label.font = AssetDatabase.LoadAssetAtPath<Font>($"{HudBuilder.FontsDir}/Fredoka-SemiBold.ttf");
            label.text = "PAINTS & CO.";
            label.fontSize = 40;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        static GameObject BuildBarrier()
        {
            var root = new GameObject("ConstructionBarrier");
            var t = root.transform;
            for (int i = 0; i < 16; i++)
            {
                float x = -7.5f + i;
                Plain(t, $"Board_Top_{i}", PrimitiveType.Cube, new Vector3(1f, 0.3f, 0.1f), new Vector3(x, 1.1f, 0f), i % 2 == 0 ? "BarrierRed" : "BarrierWhite");
                Plain(t, $"Board_Low_{i}", PrimitiveType.Cube, new Vector3(1f, 0.3f, 0.1f), new Vector3(x, 0.6f, 0f), i % 2 == 0 ? "BarrierWhite" : "BarrierRed");
            }
            for (int i = 0; i <= 4; i++)
                Plain(t, $"Leg_{i}", PrimitiveType.Cube, new Vector3(0.12f, 1.4f, 0.5f), new Vector3(-8f + i * 4f, 0.7f, 0f), "BarrierWhite");
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0f);
            box.size = new Vector3(16.5f, 4f, 0.6f);
            return root;
        }

        // ------------------------------------------------------------------ player

        static GameObject CreatePlayerPrefab(InputActionAsset actions, PaintToolDefinition[] tools, List<UpgradeDefinition> catalogue)
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;

            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = pivot.gameObject.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColour;
            pivot.gameObject.AddComponent<AudioListener>();
            var camData = pivot.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camData.renderPostProcessing = true;
            pivot.gameObject.tag = "MainCamera";

            var viewModels = new GameObject("ViewModels").transform;
            viewModels.SetParent(pivot, false);
            var models = new[]
            {
                BuildBrushModel(viewModels, tools[0]),
                BuildRollerModel(viewModels, tools[1], "Roller", 0.15f, 0.12f, new Vector3(0.3f, -0.34f, 0.5f)),
                BuildRollerModel(viewModels, tools[2], "WideRoller", 0.35f, 0.3f, new Vector3(0.22f, -0.5f, 0.62f)),
            };

            var tank = root.AddComponent<PaintTank>();
            tank.capacity = 40f;

            var mover = root.AddComponent<FirstPersonController>();
            mover.actions = actions;
            mover.cameraPivot = pivot;

            var painter = root.AddComponent<PainterController>();
            painter.actions = actions;
            painter.viewCamera = cam;
            painter.tank = tank;
            painter.mover = mover;
            painter.tools = models;
            painter.startToolIndex = 0;

            var wallet = root.AddComponent<Wallet>();
            var upgrades = root.AddComponent<PlayerUpgrades>();
            upgrades.wallet = wallet;
            upgrades.tank = tank;
            upgrades.mover = mover;
            upgrades.catalogue = catalogue;
            upgrades.startingTools = new[] { 0 };
            painter.upgrades = upgrades;
            var economy = root.AddComponent<PaintEconomy>();
            economy.wallet = wallet;
            economy.upgrades = upgrades;

            FeedbackBuilder.AddToPlayer(root, pivot, painter, tank);

            return SavePrefab(root, $"{PrefabsDir}/Player.prefab");
        }

        static ToolViewModel BuildBrushModel(Transform parent, PaintToolDefinition tool)
        {
            var root = new GameObject("Brush").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0.3f, -0.3f, 0.48f);
            root.localEulerAngles = new Vector3(55f, -12f, 0f);
            Plain(root, "Handle", PrimitiveType.Cylinder, new Vector3(0.035f, 0.2f, 0.035f), new Vector3(0f, 0.2f, 0f), "BrushHandle", shadows: false);
            Plain(root, "Ferrule", PrimitiveType.Cube, new Vector3(0.07f, 0.06f, 0.03f), new Vector3(0f, 0.43f, 0f), "ToolMetal", shadows: false);
            var tip = Plain(root, "Bristles", PrimitiveType.Cube, new Vector3(0.075f, 0.1f, 0.028f), new Vector3(0f, 0.51f, 0f), "ToolTip", shadows: false);
            var vm = root.gameObject.AddComponent<ToolViewModel>();
            vm.tool = tool;
            vm.paintTipRenderers = new Renderer[] { tip.GetComponent<Renderer>() };
            return vm;
        }

        static ToolViewModel BuildRollerModel(Transform parent, PaintToolDefinition tool, string name, float handleHalf, float sleeveHalf, Vector3 position)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localEulerAngles = new Vector3(50f, -10f, 0f);
            Plain(root, "Handle", PrimitiveType.Cylinder, new Vector3(0.032f, handleHalf, 0.032f), new Vector3(0f, handleHalf, 0f), "RollerHandle", shadows: false);
            float top = handleHalf * 2f;
            Plain(root, "Frame", PrimitiveType.Cylinder, new Vector3(0.012f, 0.06f, 0.012f), new Vector3(0f, top + 0.06f, 0f), "ToolMetal", shadows: false);
            Plain(root, "Axle", PrimitiveType.Cube, new Vector3(sleeveHalf * 2f + 0.04f, 0.014f, 0.014f), new Vector3(0f, top + 0.12f, 0f), "ToolMetal", shadows: false);
            var sleeve = Plain(root, "Sleeve", PrimitiveType.Cylinder, new Vector3(0.085f, sleeveHalf, 0.085f), new Vector3(0f, top + 0.12f, 0.0f), "ToolTip", new Vector3(0f, 0f, 90f), shadows: false);
            var vm = root.gameObject.AddComponent<ToolViewModel>();
            vm.tool = tool;
            vm.paintTipRenderers = new Renderer[] { sleeve.GetComponent<Renderer>() };
            root.gameObject.SetActive(false);
            return vm;
        }

        // ------------------------------------------------------------------ scene

        static readonly Color SkyColour = new Color(0.82f, 0.83f, 0.85f);

        static void CreateScene(PaintSettings settings, Props p, GameObject playerPrefab, GameObject hudPrefab, GameObject shopPrefab, InputActionAsset actions)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting and atmosphere: a soft, overcast grey world.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.80f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.42f, 0.42f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyColour;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 170f;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            new GameObject("PaintSystem").AddComponent<PaintSystem>().settings = settings;

            var volume = new GameObject("PostProcessing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = FeedbackBuilder.GetOrCreatePostProfile($"{SettingsDir}/PostProcessing.asset");

            // Ground and background city (not paintable).
            var environment = new GameObject("Environment").transform;
            var ground = Plain(environment, "Ground", PrimitiveType.Plane, new Vector3(40f, 1f, 40f), new Vector3(0f, -0.12f, 40f), "Ground");
            ground.AddComponent<MeshCollider>().sharedMesh = BuiltinMesh(PrimitiveType.Plane);
            var random = new System.Random(7);
            for (int i = 0; i < 36; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * (28f + (float)random.NextDouble() * 45f);
                float z = -30f + (float)random.NextDouble() * 160f;
                float w = 6f + (float)random.NextDouble() * 10f;
                float h = 6f + (float)random.NextDouble() * 28f;
                Plain(environment, $"CityBlock_{i}", PrimitiveType.Cube, new Vector3(w, h, w), new Vector3(x, h * 0.5f - 0.1f, z), "CityBlock");
            }
            Instance(p.barrier, environment, new Vector3(0f, 0f, -0.5f), 0f).name = "Barrier_StreetStart";
            Bounds(environment, "Bound_Left", new Vector3(-16f, 2f, 40f), new Vector3(0.5f, 4f, 84f));
            Bounds(environment, "Bound_Right", new Vector3(11.5f, 2f, 40f), new Vector3(0.5f, 4f, 84f));

            // The area the player paints.
            var areaGo = new GameObject("Area_YourStreet");
            var area = areaGo.AddComponent<PaintArea>();
            area.areaName = "Your Street";
            area.goal = 0.8f;
            var a = areaGo.transform;

            for (int i = 0; i < 4; i++) Instance(p.streetSegment, a, new Vector3(0f, 0f, i * 20f), 0f).name = $"StreetSegment_{i}";
            for (int i = 0; i < 20; i++) Instance(p.fence, a, new Vector3(7.4f, 0.05f, i * 4f), 0f).name = $"Fence_{i}";

            Instance(p.houseA, a, new Vector3(-12f, 0.05f, 10f), 0f);
            Instance(p.houseB, a, new Vector3(-12f, 0.05f, 30f), 0f);
            Instance(p.houseA, a, new Vector3(-12f, 0.05f, 50f), 0f);
            Instance(p.houseB, a, new Vector3(-12f, 0.05f, 70f), 0f);

            Instance(p.carYellow, a, new Vector3(2.6f, 0f, 16f), 180f);
            Instance(p.carBlue, a, new Vector3(-2.6f, 0f, 34f), 0f);
            Instance(p.carYellow, a, new Vector3(-2.6f, 0f, 61f), 0f);
            Instance(p.carBlue, a, new Vector3(2.6f, 0f, 52f), 180f);

            foreach (float z in new[] { 6f, 22f, 41f, 58f, 76f }) Instance(p.tree, a, new Vector3(9.2f, 0.05f, z), z * 13f);
            foreach (float z in new[] { 20f, 40f, 60f }) Instance(p.tree, a, new Vector3(-9.5f, 0.05f, z), z * 7f);

            Instance(p.hydrant, a, new Vector3(4.9f, 0.15f, 9f), 0f);
            Instance(p.hydrant, a, new Vector3(-4.9f, 0.15f, 47f), 0f);
            foreach (float z in new[] { 14f, 44f, 74f }) Instance(p.lamp, a, new Vector3(-6.6f, 0.15f, z), 0f);
            foreach (float z in new[] { 29f, 64f }) Instance(p.lamp, a, new Vector3(6.6f, 0.15f, z), 180f);
            Instance(p.bin, a, new Vector3(6.4f, 0.15f, 20f), 0f);
            Instance(p.bin, a, new Vector3(-6.4f, 0.15f, 66f), 0f);
            Instance(p.bench, a, new Vector3(-6.5f, 0.15f, 25f), 0f);
            Instance(p.bench, a, new Vector3(6.5f, 0.15f, 45f), 180f);

            // Refill buckets sit outside the area so they don't count towards it.
            Instance(p.bucket, null, new Vector3(5.6f, 0.15f, 4f), 0f).name = "PaintBucket_Refill_A";
            Instance(p.bucket, null, new Vector3(-5.6f, 0.15f, 38f), 0f).name = "PaintBucket_Refill_B";
            Instance(p.bucket, null, new Vector3(5.6f, 0.15f, 68f), 0f).name = "PaintBucket_Refill_C";

            // The upgrade shop, parked on the street.
            Instance(p.shopTruck, null, new Vector3(2.75f, 0f, 24f), 0f).name = "PaintsAndCo_Truck";

            // The gate to the next area opens when the street comes alive.
            var gate = Instance(p.barrier, null, new Vector3(0f, 0f, 80.5f), 0f);
            gate.name = "Gate_ToTheVillage";
            area.disableOnComplete = new[] { gate };

            // Player and HUD.
            var player = Instance(playerPrefab, null, new Vector3(1.5f, 0.05f, 3f), 0f);
            var hud = Instance(hudPrefab, null, Vector3.zero, 0f).GetComponent<PaintHUD>();
            hud.area = area;
            hud.painter = player.GetComponent<PainterController>();
            hud.tank = player.GetComponent<PaintTank>();
            hud.wallet = player.GetComponent<Wallet>();
            hud.upgrades = player.GetComponent<PlayerUpgrades>();
            EditorUtility.SetDirty(hud);

            var shop = Instance(shopPrefab, null, Vector3.zero, 0f).GetComponent<ShopUI>();
            shop.upgrades = hud.upgrades;
            shop.wallet = hud.wallet;
            shop.actions = actions;
            EditorUtility.SetDirty(shop);

            var events = new GameObject("EventSystem");
            events.AddComponent<UnityEngine.EventSystems.EventSystem>();
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();

            var save = new GameObject("SaveSystem").AddComponent<SaveSystem>();
            save.painter = hud.painter;
            save.wallet = hud.wallet;
            save.upgrades = hud.upgrades;
            save.tank = hud.tank;
            save.mover = player.GetComponent<FirstPersonController>();
            SaveIdTools.AssignIds(scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static GameObject Instance(GameObject prefab, Transform parent, Vector3 position, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static void Bounds(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.AddComponent<BoxCollider>().size = size;
        }
    }
}
