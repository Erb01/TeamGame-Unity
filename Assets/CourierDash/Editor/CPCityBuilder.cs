using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CourierDash.City.Editor
{
    // ---------- data written by Data/build_city.py ----------
    [Serializable] public sealed class CPCityData { public CPRouteData[] routes; public CPNodeData[] nodes; }
    [Serializable] public sealed class CPRouteData
    {
        public string id, title, description;
        public float limit, gold, silver, doorYaw;
        public float[] spawn, pickup, delivery;
        public CPCheckpointData[] checkpoints;
    }
    [Serializable] public sealed class CPCheckpointData { public float[] center, size, street, roof; }
    [Serializable] public sealed class CPNodeData
    {
        public string name, kind, model, mat, fit, col, role;
        public float[] pos, size, rot, data, uv, align;
        public float yaw;
        public int route, uvswap;
    }

    /// <summary>
    /// Tools > Courier Dash > Build City Scene. Builds Generated/AlmatyCity.unity from Data/city.json:
    /// textured city blocks, Quaternius models (auto-fitted and auto-oriented), traffic, pedestrians,
    /// three delivery routes, the animated courier, camera, sun, sky and mountains.
    /// </summary>
    public static class CPCityBuilder
    {
        public const string Root = "Assets/CourierDash";
        public const string Gen = Root + "/Generated";
        public const string ScenePath = Gen + "/AlmatyCity.unity";
        const int PlayerLayer = 2; // Ignore Raycast: the camera and parkour probes skip the courier, cars and people
        static readonly float[] Crossings = { 70, 150, 230 };

        sealed class MatSpec
        {
            public string texture; public Color color = Color.white; public Vector2 tile = Vector2.one;
            public float smooth = 0.15f, metal; public Color emission = Color.black;
        }
        static readonly Dictionary<string, MatSpec> Specs = new Dictionary<string, MatSpec>
        {
            { "grass", new MatSpec { texture = "grass", tile = new Vector2(3, 3) } },
            { "road4", new MatSpec { texture = "road_4lane", tile = new Vector2(16, 6), smooth = 0.25f } },
            { "zebra", new MatSpec { texture = "zebra", tile = new Vector2(16, 4), smooth = 0.25f } },
            { "paving", new MatSpec { texture = "paving", tile = new Vector2(2, 2) } },
            { "concrete", new MatSpec { texture = "concrete", tile = new Vector2(3, 3) } },
            { "roof", new MatSpec { texture = "roof_bitumen", tile = new Vector2(4, 4), smooth = 0.05f } },
            { "facade_beige", new MatSpec { texture = "facade_panel_beige", tile = new Vector2(6, 6), smooth = 0.2f } },
            { "facade_white", new MatSpec { texture = "facade_panel_white", tile = new Vector2(6, 6), smooth = 0.2f } },
            { "facade_grey", new MatSpec { texture = "facade_panel_grey", tile = new Vector2(6, 6), smooth = 0.2f } },
            { "shop_market", new MatSpec { texture = "shop_market", tile = new Vector2(6, 3.65f), smooth = 0.5f } },
            { "shop_cafe", new MatSpec { texture = "shop_cafe", tile = new Vector2(6, 3.65f), smooth = 0.5f } },
            { "awning", new MatSpec { color = Hex("C8503C") } },
            { "wood", new MatSpec { texture = "wood", tile = new Vector2(2, 2) } },
            { "hazard", new MatSpec { texture = "hazard", tile = new Vector2(1, 1), smooth = 0.3f } },
            { "metal", new MatSpec { color = Hex("6E757C"), smooth = 0.55f, metal = 0.6f } },
            { "grate", new MatSpec { color = Hex("5A6066"), smooth = 0.4f, metal = 0.5f } },
            { "fence", new MatSpec { texture = "fence_construction", tile = new Vector2(2, 2.45f), smooth = 0.35f } },
            { "container_red", new MatSpec { texture = "metal_container_red", tile = new Vector2(2, 2.6f), smooth = 0.3f } },
            { "container_blue", new MatSpec { texture = "metal_container_blue", tile = new Vector2(2, 2.6f), smooth = 0.3f } },
            { "ac", new MatSpec { texture = "ac_unit", tile = new Vector2(1, 0.9f), smooth = 0.3f } },
            { "glass", new MatSpec { color = Hex("4F7590"), smooth = 0.92f, metal = 0.3f } },
            { "white", new MatSpec { color = Hex("EEEEEA") } },
            { "door", new MatSpec { color = Hex("5A3A28"), smooth = 0.3f } },
            { "billboard", new MatSpec { texture = "billboard", tile = new Vector2(8, 2.8f), smooth = 0.3f } },
            { "sand", new MatSpec { color = Hex("C9B48A"), smooth = 0.02f } },
            { "bin", new MatSpec { color = Hex("3D5A40"), smooth = 0.3f } },
            { "crane", new MatSpec { color = Hex("E9A92A"), smooth = 0.35f, metal = 0.3f } },
            { "tower", new MatSpec { color = Hex("E6E6E6"), smooth = 0.4f } },
            { "mountain", new MatSpec { texture = "mountain", tile = Vector2.one, smooth = 0.05f } },
            { "parcel", new MatSpec { color = Hex("D6A050") } },
            { "bag", new MatSpec { color = Hex("F08B36"), smooth = 0.35f } },
            { "marker", new MatSpec { color = Hex("F08B36"), emission = Hex("F08B36") * 2.2f } },
            { "cp", new MatSpec { color = Hex("7CF0B0"), emission = Hex("7CF0B0") * 1.8f } },
            { "signal_red_on", new MatSpec { color = Hex("FF3B30"), emission = Hex("FF3B30") * 3f } },
            { "signal_red_off", new MatSpec { color = Hex("3A1210") } },
            { "signal_green_on", new MatSpec { color = Hex("34E07A"), emission = Hex("34E07A") * 3f } },
            { "signal_green_off", new MatSpec { color = Hex("0F2E1C") } },
            { "dark", new MatSpec { color = Hex("1E2226") } },
            { "pole", new MatSpec { color = Hex("3A4046"), smooth = 0.45f, metal = 0.5f } },
            { "lamp", new MatSpec { color = Hex("FFF1D0"), emission = Hex("FFE2A8") * 1.4f } },
            { "signal_amber_on", new MatSpec { color = Hex("FFB020"), emission = Hex("FFB020") * 3f } },
            { "signal_amber_off", new MatSpec { color = Hex("3A2A08") } },
        };

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, string> ModelPaths = new Dictionary<string, string>();
        static readonly Dictionary<string, AnimatorController> Controllers = new Dictionary<string, AnimatorController>();
        static Mesh meshAsset;
        static Shader lit;
        static bool urp;
        static Quaternion? characterFacing;

        [MenuItem("Tools/Courier Dash/Build City Scene")]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorUtility.DisplayDialog("Courier Dash", "Stop Play Mode first.", "OK"); return; }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Courier Dash", "Rebuild " + ScenePath + " from Data/city.json?\nManual edits in that scene will be lost.", "Rebuild", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try { Build(); }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Courier Dash", "Build failed: " + e.Message + "\nSee Console.", "OK"); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Tools/Courier Dash/Open City Scene")]
        public static void OpenMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) { BuildMenu(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Build()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            urp = pipeline != null;
            if (urp && !pipeline.GetType().Name.Contains("Universal"))
                throw new InvalidOperationException("Use a Built-in or URP (Universal 3D) project. HDRP is not supported.");
            lit = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            if (lit == null) throw new InvalidOperationException("Lit shader not found for the active render pipeline.");

            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/city.json");
            if (json == null) throw new InvalidOperationException("Missing " + Root + "/Data/city.json");
            CPCityData data = JsonUtility.FromJson<CPCityData>(json.text);
            if (data == null || data.nodes == null || data.routes == null || data.routes.Length != 3) throw new InvalidOperationException("city.json must contain nodes and 3 routes.");

            if (CPImportFixer.FixNow(false) > 0) AssetDatabase.Refresh();
            Folder(Gen); Folder(Gen + "/Materials"); Folder(Gen + "/Animators");
            Mats.Clear(); MeshCache.Clear(); Controllers.Clear(); characterFacing = null;
            IndexModels();
            foreach (KeyValuePair<string, MatSpec> s in Specs) Mat(s.Key);
            AssetDatabase.DeleteAsset(Gen + "/CityMeshes.asset");
            meshAsset = null;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CPGame game = new GameObject("Courier Dash").AddComponent<CPGame>();
            game.mainMenuScene = "";
            game.crossings = Crossings;
            Transform city = new GameObject("City").transform;
            Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
            Transform routesRoot = new GameObject("Routes").transform;
            CPLevel[] levels = new CPLevel[data.routes.Length];
            for (int i = 0; i < levels.Length; i++) levels[i] = RouteRoot(data.routes[i], i, routesRoot);

            for (int i = 0; i < data.nodes.Length; i++)
            {
                CPNodeData n = data.nodes[i];
                if (i % 20 == 0) EditorUtility.DisplayProgressBar("Courier Dash", "Building city: " + n.name, i / (float)data.nodes.Length);
                Transform parent = n.route >= 0 && n.route < levels.Length ? levels[n.route].transform : Group(city, groups, n);
                BuildNode(n, parent, game);
            }
            EditorUtility.DisplayProgressBar("Courier Dash", "Courier, routes, lighting", 0.95f);
            for (int i = 0; i < levels.Length; i++) FillRoute(levels[i], data.routes[i], i, game);
            game.levels = levels;
            BuildCourier(game, levels[0].spawn.position);
            BuildCamera(game);
            Lighting();
            for (int i = 0; i < levels.Length; i++) levels[i].gameObject.SetActive(i == 0);

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            Selection.activeGameObject = game.gameObject;
            Debug.Log("Courier Dash: city built with " + data.nodes.Length + " nodes. Run Tools > Courier Dash > Validate, then press Play.");
        }

        // ---------------------------------------------------------------- nodes
        static Transform Group(Transform city, Dictionary<string, Transform> groups, CPNodeData n)
        {
            string g = n.role == "vehicle" ? "Traffic" : n.role == "ped" ? "People" : n.role == "light" ? "Signals" : n.kind == "model" ? "Props" :
                n.mat != null && (n.mat.StartsWith("facade") || n.mat == "roof" || n.mat.StartsWith("shop")) ? "Buildings" :
                n.mat == "road4" || n.mat == "zebra" || n.mat == "paving" || n.mat == "grass" ? "Ground" : "Structures";
            Transform t;
            if (!groups.TryGetValue(g, out t)) { t = new GameObject(g).transform; t.SetParent(city, false); groups[g] = t; }
            return t;
        }

        static void BuildNode(CPNodeData n, Transform parent, CPGame game)
        {
            Vector3 pos = V(n.pos);
            Quaternion rot = n.rot != null && n.rot.Length >= 3 ? Quaternion.Euler(V(n.rot)) : Quaternion.Euler(0, n.yaw, 0);
            string role = n.role ?? "";
            if (role == "light") { Signal(n, parent, pos); return; }
            if (role == "lamp") { Lamp(parent, pos, n.data != null && n.data.Length > 0 ? n.data[0] : -1f); return; }
            if (role == "tlight") { TrafficPole(parent, pos, n.data); return; }
            if (role == "mountains") { Mountains(parent, pos, n.data); return; }
            GameObject go;
            if (n.kind == "model") { go = Model(n, parent, game); if (go == null) return; }
            else if (n.kind == "cyl")
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = n.name; go.transform.SetParent(parent, false);
                Vector3 s = V(n.size);
                go.transform.localScale = new Vector3(s.x, s.y * 0.5f, s.z);
                go.transform.SetPositionAndRotation(pos, rot);
                go.GetComponent<Renderer>().sharedMaterial = Mat(n.mat);
                if (n.col == "none") UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            else
            {
                go = new GameObject(n.name); go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos, rot);
                Vector3 s = V(n.size);
                if (n.mat != "none")
                {
                    MatSpec spec; Specs.TryGetValue(n.mat ?? "", out spec);
                    Vector2 tile = n.uv != null && n.uv.Length >= 2 ? new Vector2(n.uv[0], n.uv[1]) : spec != null ? spec.tile : Vector2.one;
                    go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(s, tile, n.uvswap == 1);
                    MeshRenderer r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(n.mat);
                }
                if (n.col != "none") { BoxCollider c = go.AddComponent<BoxCollider>(); c.size = s; c.center = Vector3.zero; }
            }

            bool dynamicNode = role == "moving" || role == "vehicle" || role == "ped";
            if (role == "obstacle") go.AddComponent<CPObstacle>();
            if (role == "moving")
            {
                CPMovingPlatform p = go.AddComponent<CPMovingPlatform>();
                p.game = game; p.origin = go.transform.localPosition;
                p.travel = n.data != null && n.data.Length >= 3 ? new Vector3(n.data[0], n.data[1], n.data[2]) : Vector3.zero;
                p.period = n.data != null && n.data.Length >= 4 ? n.data[3] : 5f;
                if (n.data != null && n.data.Length >= 5) Cable(go.transform, n.data[4]);
            }
            if (!dynamicNode && n.route < 0) SetStatic(go);
        }

        static void Cable(Transform plate, float topY)
        {
            float length = topY - plate.position.y;
            if (length <= 0.5f) return;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); c.name = "Cable";
                UnityEngine.Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(plate, false);
                c.transform.localPosition = new Vector3(side * 1.2f, length * 0.5f, 0);
                c.transform.localScale = new Vector3(0.05f, length * 0.5f, 0.05f);
                c.GetComponent<Renderer>().sharedMaterial = Mat("metal");
            }
            GameObject trolley = Box("Crane trolley", plate, new Vector3(0, length, 0), new Vector3(1.4f, 0.6f, 1.8f), "crane", false);
            trolley.layer = 0;
        }

        // ---------------------------------------------------------------- models
        static void IndexModels()
        {
            ModelPaths.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelPaths[Path.GetFileNameWithoutExtension(path)] = path;
            }
        }

        static GameObject Model(CPNodeData n, Transform parent, CPGame game)
        {
            string role = n.role ?? "";
            bool vehicle = role == "vehicle" || (n.model != null && ModelPaths.ContainsKey(n.model) && ModelPaths[n.model].Contains("/Vehicles/"));
            bool person = role == "ped";
            float[] align = n.align != null && n.align.Length >= 3 ? n.align : new float[] { 0, -1, 0 };
            GameObject root = Instantiate(n.model, n.name, V(n.size), n.fit ?? "h", vehicle, person, align);
            if (root == null) return null;
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(V(n.pos), Quaternion.Euler(0, n.yaw, 0));
            Bounds local = LocalBounds(root);
            string col = n.col ?? "bounds";

            if (role == "vehicle")
            {
                SetLayer(root, PlayerLayer);
                Rigidbody body = root.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
                BoxCollider solid = root.AddComponent<BoxCollider>(); solid.center = local.center; solid.size = local.size;
                BoxCollider zone = root.AddComponent<BoxCollider>(); zone.isTrigger = true; zone.center = local.center; zone.size = local.size + new Vector3(0.5f, 0.2f, 0.6f);
                CPVehicle v = root.AddComponent<CPVehicle>();
                float[] d = n.data;
                v.game = game; v.start = new Vector3(d[0], 0, d[1]); v.end = new Vector3(d[2], 0, d[3]);
                v.cruise = d[4]; v.startPhase = d[5]; v.axis = (int)d[6]; v.length = local.size.z;
                Vector3 dir = v.end - v.start;
                List<float> lines = new List<float>();
                foreach (float zc in Crossings)
                {
                    if (v.axis == 0) lines.Add(dir.z > 0 ? zc - 10.5f : zc + 10.5f);
                }
                if (v.axis == 1) lines.Add(dir.x > 0 ? -14f : 14f);
                v.stopLines = lines.ToArray();
                return root;
            }
            if (role == "ped")
            {
                SetLayer(root, PlayerLayer);
                Rigidbody body = root.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
                CapsuleCollider c = root.AddComponent<CapsuleCollider>(); c.radius = 0.28f; c.height = 1.75f; c.center = new Vector3(0, 0.875f, 0);
                CPPedestrian p = root.AddComponent<CPPedestrian>();
                float y = n.pos[1];
                p.game = game; p.a = new Vector3(n.data[0], y, n.data[1]); p.b = new Vector3(n.data[2], y, n.data[3]);
                p.speed = n.data[4]; p.startPhase = n.data[5];
                p.animator = root.GetComponentInChildren<Animator>();
                if (p.animator != null) p.animator.runtimeAnimatorController = Controller(n.model, false);
                return root;
            }
            if (col == "bounds") { BoxCollider c = root.AddComponent<BoxCollider>(); c.center = local.center; c.size = local.size; }
            else if (col == "trunk")
            {
                CapsuleCollider c = root.AddComponent<CapsuleCollider>();
                c.radius = n.model != null && n.model.Contains("Tree") ? 0.25f : 0.14f;
                c.height = local.size.y; c.center = new Vector3(0, local.size.y * 0.5f, 0);
                if (n.model != null && n.model.Contains("Tree")) Canopy(root);
            }
            return root;
        }

        /// <summary>Instantiates an FBX under a new root: long axis on Z (fit "l"), front on +Z (headlights / feet),
        /// uniform scale to the fit size, and the anchor point (align) at the root origin.</summary>
        static GameObject Instantiate(string key, string name, Vector3 size, string fit, bool vehicle, bool person, float[] align)
        {
            string path;
            if (key == null || !ModelPaths.TryGetValue(key, out path)) { Debug.LogWarning("Courier Dash: model not found: " + key); return null; }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject root = new GameObject(name);
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(root.transform, false);
            // Keep the rotation stored in the FBX: Y-up Blender exports carry a -90 degree X rotation on the root
            // that makes trees, cones and buildings stand upright. Our own turns are applied on top of it.
            Quaternion native = prefab.transform.localRotation;
            inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = native;
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(c.gameObject);
            foreach (Light l in inst.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l.gameObject);

            Bounds b = WorldBounds(inst);
            bool isCharacter = path.Contains("/Characters/");
            if (isCharacter)
            {
                if (!characterFacing.HasValue) characterFacing = FacingFromFeet(inst);
                inst.transform.localRotation = (characterFacing ?? Quaternion.identity) * native;
            }
            else if (fit == "l" && b.size.x > b.size.z) inst.transform.localRotation = Quaternion.Euler(0, 90, 0) * native;
            if (vehicle)
            {
                Vector3? lights = MaterialCentroid(inst, "Headlight");
                b = WorldBounds(inst);
                if (lights.HasValue && lights.Value.z < b.center.z) inst.transform.localRotation = Quaternion.Euler(0, 180, 0) * inst.transform.localRotation;
                if (!lights.HasValue) Debug.LogWarning("Courier Dash: no headlight material on " + key + ", front direction guessed.");
            }
            b = WorldBounds(inst);
            if (path.Contains("/Nature/") && b.size.y < Mathf.Max(b.size.x, b.size.z))
            {
                // still lying: turn the longest axis up (trees are always taller than wide)
                Quaternion up = b.size.x > b.size.z ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(90, 0, 0);
                inst.transform.localRotation = up * inst.transform.localRotation;
                if ((MaterialCentroid(inst, "Leaves") ?? MaterialCentroid(inst, "Green")) is Vector3 crown && crown.y < WorldBounds(inst).center.y)
                    inst.transform.localRotation = Quaternion.Euler(180, 0, 0) * inst.transform.localRotation;
                Debug.LogWarning("Courier Dash: " + key + " was lying on its side, turned upright.");
                b = WorldBounds(inst);
            }
            float scale;
            if (fit == "l") scale = size.z / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
            else if (fit == "box") scale = Mathf.Min(size.x / b.size.x, Mathf.Min(size.y / b.size.y, size.z / b.size.z));
            else scale = size.y / Mathf.Max(0.001f, b.size.y);
            inst.transform.localScale = inst.transform.localScale * scale;
            b = WorldBounds(inst);
            Vector3 anchor = new Vector3(Pick(b, align[0], 0), Pick(b, align[1], 1), Pick(b, align[2], 2));
            inst.transform.localPosition -= anchor;
            return root;
        }

        static float Pick(Bounds b, float a, int axis) { return a < -0.5f ? b.min[axis] : a > 0.5f ? b.max[axis] : b.center[axis]; }

        static Bounds WorldBounds(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static Bounds LocalBounds(GameObject root)
        {
            Quaternion rot = root.transform.rotation; Vector3 pos = root.transform.position;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds b = WorldBounds(root);
            root.transform.SetPositionAndRotation(pos, rot);
            return b;
        }

        /// <summary>Front of a rigged character as a yaw-only rotation: eyes in front of the head centre,
        /// or, for models without an eye material, from the foot bone toward its end bone (toes).</summary>
        static Quaternion? FacingFromFeet(GameObject inst)
        {
            Vector3 forward = Vector3.zero;
            Vector3? eyes = MaterialCentroid(inst, "Eye");
            Transform head = Find(inst.transform, "Head");
            if (eyes.HasValue) forward = eyes.Value - (head != null ? head.position : WorldBounds(inst).center);
            forward.y = 0;
            if (forward.sqrMagnitude < 1e-8f)
            {
                Transform foot = Find(inst.transform, "Foot.L"), toe = Find(inst.transform, "Foot.L_end");
                if (foot != null && toe != null) forward = toe.position - foot.position;
                forward.y = 0;
            }
            if (forward.sqrMagnitude < 1e-8f) return null;
            float angle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            // snap to 90 degrees: the rigs are axis-aligned, noise must not tilt the character
            angle = Mathf.Round(angle / 90f) * 90f;
            Debug.Log("Courier Dash: characters face " + forward.normalized + ", turning by " + (-angle) + " degrees.");
            return Quaternion.Euler(0, -angle, 0);
        }

        static Vector3? MaterialCentroid(GameObject g, string materialName)
        {
            Vector3 sum = Vector3.zero; int count = 0;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh; Matrix4x4 m;
                SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
                if (smr != null) { mesh = new Mesh(); smr.BakeMesh(mesh); m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one); }
                else { MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; mesh = f.sharedMesh; m = r.transform.localToWorldMatrix; }
                if (!mesh.isReadable) continue;
                Material[] mats = r.sharedMaterials;
                Vector3[] verts = mesh.vertices;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    if (mats[i] == null || mats[i].name.IndexOf(materialName, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (int idx in mesh.GetTriangles(i)) { sum += m.MultiplyPoint3x4(verts[idx]); count++; }
                }
            }
            return count > 0 ? sum / count : (Vector3?)null;
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name || t.name.EndsWith(":" + name)) return t;
            foreach (Transform c in t) { Transform f = Find(c, name); if (f != null) return f; }
            return null;
        }

        // ---------------------------------------------------------------- animators
        static AnimatorController Controller(string key, bool courier)
        {
            string cacheKey = key + (courier ? ":courier" : "");
            AnimatorController cached;
            if (Controllers.TryGetValue(cacheKey, out cached)) return cached;
            string fbx = ModelPaths[key];
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            Func<string, AnimationClip> clip = suffix => clips.FirstOrDefault(c => c.name.EndsWith("_" + suffix));
            string path = Gen + "/Animators/" + key + (courier ? "_Courier" : "") + ".controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
            ctrl.AddParameter("VSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Down", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            BlendTree tree;
            AnimatorState loco = ctrl.CreateBlendTreeInController("Locomotion", out tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            AddChild(tree, clip("Idle"), 0f);
            AddChild(tree, clip("Walk"), 1.5f);
            AddChild(tree, clip("Run"), courier ? 5.5f : 4f);
            if (courier && clip("Run") != null)
            {
                AddChild(tree, clip("Run"), 11f);
                ChildMotion[] children = tree.children; children[children.Length - 1].timeScale = 1.45f; tree.children = children;
            }
            sm.defaultState = loco;
            if (courier)
            {
                AnimatorState air = sm.AddState("Air"); air.motion = clip("RunningJump") ?? clip("Jump");
                AnimatorState down = sm.AddState("Down"); down.motion = clip("Death");
                AnimatorStateTransition toAir = sm.AddAnyStateTransition(air);
                toAir.AddCondition(AnimatorConditionMode.If, 0, "Jump"); toAir.AddCondition(AnimatorConditionMode.IfNot, 0, "Down");
                toAir.hasExitTime = false; toAir.duration = 0.08f; toAir.canTransitionToSelf = true;
                AnimatorStateTransition land = air.AddTransition(loco);
                land.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); land.AddCondition(AnimatorConditionMode.Less, 0.1f, "VSpeed");
                land.hasExitTime = false; land.duration = 0.12f;
                AnimatorStateTransition toDown = sm.AddAnyStateTransition(down);
                toDown.AddCondition(AnimatorConditionMode.If, 0, "Down"); toDown.hasExitTime = false; toDown.duration = 0.1f; toDown.canTransitionToSelf = false;
                AnimatorStateTransition up = down.AddTransition(loco);
                up.AddCondition(AnimatorConditionMode.IfNot, 0, "Down"); up.hasExitTime = false; up.duration = 0.25f;
            }
            EditorUtility.SetDirty(ctrl);
            Controllers[cacheKey] = ctrl;
            return ctrl;
        }
        static void AddChild(BlendTree tree, AnimationClip clip, float threshold) { if (clip != null) tree.AddChild(clip, threshold); }

        // ---------------------------------------------------------------- courier, camera, light
        static void BuildCourier(CPGame game, Vector3 spawn)
        {
            GameObject player = new GameObject("Courier"); player.tag = "Player"; player.layer = PlayerLayer;
            player.transform.position = spawn;
            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 50; cc.skinWidth = 0.04f; cc.minMoveDistance = 0;
            CPMotor motor = player.AddComponent<CPMotor>(); motor.game = game; game.motor = motor;
            Transform visual = new GameObject("Courier model").transform; visual.SetParent(player.transform, false);
            motor.visual = visual;
            GameObject body = Instantiate("Male_Casual", "Character", new Vector3(0.6f, 1.8f, 0.6f), "h", false, true, new float[] { 0, -1, 0 });
            if (body == null) throw new InvalidOperationException("Models/Characters/Male_Casual.fbx is missing.");
            body.transform.SetParent(visual, false);
            Animator animator = body.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = Controller("Male_Casual", true);
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                motor.animator = animator;
            }
            // Thermal delivery bag on the back, parcel sticking out of it while carrying.
            Transform torso = Find(body.transform, "Torso") ?? visual;
            GameObject bag = Box("Thermal bag", visual, new Vector3(0, 1.28f, -0.3f), new Vector3(0.46f, 0.48f, 0.3f), "bag", false);
            Box("Bag stripe", bag.transform, new Vector3(0, 0.05f, -0.152f), new Vector3(0.44f, 0.06f, 0.01f), "white", false);
            GameObject parcel = Box("Carried parcel", bag.transform, new Vector3(0, 0.29f, 0.02f), new Vector3(0.3f, 0.12f, 0.22f), "parcel", false);
            bag.transform.SetParent(torso, true);
            game.parcel = parcel; parcel.SetActive(false);
            SetLayer(player, PlayerLayer);
            player.tag = "Player";
        }

        static void BuildCamera(CPGame game)
        {
            GameObject cameraObject = new GameObject("Main Camera"); cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox; camera.fieldOfView = 70; camera.nearClipPlane = 0.08f; camera.farClipPlane = 2500;
            cameraObject.AddComponent<AudioListener>();
            CPCamera orbit = cameraObject.AddComponent<CPCamera>();
            orbit.game = game; orbit.target = game.motor.transform; game.orbit = orbit; game.motor.orbit = orbit;
            cameraObject.AddComponent<CPAudio>().game = game;
            orbit.Snap(true);
        }

        static void Lighting()
        {
            Light sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42, 155, 0); // afternoon sun from the south-west, over the Alatau
            sun.intensity = 1.25f; sun.color = Hex("FFE9CC"); sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
            Material sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_AtmosphereThickness", 0.85f); sky.SetFloat("_Exposure", 1.15f);
            sky.SetColor("_SkyTint", Hex("8FB4D9")); sky.SetColor("_GroundColor", Hex("5D6670"));
            string skyPath = Gen + "/Materials/Sky.mat"; AssetDatabase.DeleteAsset(skyPath); AssetDatabase.CreateAsset(sky, skyPath);
            RenderSettings.skybox = sky; RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1.1f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex("B9CCDA");
            RenderSettings.fogStartDistance = 160; RenderSettings.fogEndDistance = 1400;
            DynamicGI.UpdateEnvironment();
        }

        // ---------------------------------------------------------------- routes
        static CPLevel RouteRoot(CPRouteData r, int index, Transform parent)
        {
            GameObject root = new GameObject("Route " + (index + 1) + " - " + r.title); root.transform.SetParent(parent, false);
            CPLevel level = root.AddComponent<CPLevel>();
            level.routeId = r.id; level.title = r.title; level.description = r.description;
            level.timeLimit = r.limit; level.goldTime = r.gold; level.silverTime = r.silver;
            return level;
        }

        static void FillRoute(CPLevel level, CPRouteData r, int index, CPGame game)
        {
            Transform t = level.transform;
            level.spawn = Point("Spawn", t, V(r.spawn));
            level.pickup = Point("Parcel pickup", t, V(r.pickup));
            level.delivery = Point("Customer door", t, V(r.delivery));
            // parcel shelf next to the pickup point
            Vector3 shelf = V(r.pickup) + new Vector3(1.4f, 0, 0);
            Box("Parcel shelf", t, shelf + Vector3.up * 0.5f, new Vector3(0.8f, 1.0f, 1.4f), "metal", true);
            Box("Parcel", t, shelf + Vector3.up * 1.14f, new Vector3(0.5f, 0.28f, 0.4f), "parcel", false);
            Box("Pickup marker", t, V(r.pickup) + Vector3.up * 0.02f, new Vector3(1.6f, 0.03f, 1.6f), "marker", false);
            // customer door marker and a tall beacon visible across the city
            Vector3 door = V(r.delivery);
            Box("Delivery pad", t, door + Vector3.up * 0.02f, new Vector3(1.8f, 0.03f, 1.8f), "marker", false);
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder); beacon.name = "Delivery beacon";
            UnityEngine.Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(t, false); beacon.transform.position = door + Vector3.up * 30f; beacon.transform.localScale = new Vector3(0.25f, 30f, 0.25f);
            beacon.GetComponent<Renderer>().sharedMaterial = Mat("marker");
            Label("DELIVERY", t, door + Vector3.up * 3.1f, r.doorYaw, 0.22f, Hex("F08B36"));
            level.checkpoints = new CPCheckpoint[r.checkpoints.Length];
            for (int i = 0; i < r.checkpoints.Length; i++)
            {
                CPCheckpointData c = r.checkpoints[i];
                level.checkpoints[i] = new CPCheckpoint
                {
                    street = Point("CP" + (i + 1) + " street respawn", t, V(c.street)),
                    roof = Point("CP" + (i + 1) + " roof respawn", t, V(c.roof))
                };
                foreach (Transform p in new[] { level.checkpoints[i].street, level.checkpoints[i].roof })
                {
                    GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ring.name = "CP ring";
                    UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
                    ring.transform.SetParent(t, false); ring.transform.position = p.position + Vector3.up * 0.03f; ring.transform.localScale = new Vector3(2.2f, 0.02f, 2.2f);
                    ring.GetComponent<Renderer>().sharedMaterial = Mat("cp");
                    Label("CP " + (i + 1), t, p.position + Vector3.up * 2.6f, 0, 0.18f, Hex("7CF0B0"));
                }
                GameObject gate = new GameObject("CP" + (i + 1) + " trigger"); gate.transform.SetParent(t, false);
                gate.transform.position = V(c.center);
                BoxCollider trigger = gate.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.size = V(c.size);
                Rigidbody body = gate.AddComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false;
                CPCheckpointGate g = gate.AddComponent<CPCheckpointGate>(); g.game = game; g.index = i;
            }
            level.movingPlatforms = new CPMovingPlatform[0];
        }

        static void Label(string text, Transform parent, Vector3 position, float yaw, float size, Color color)
        {
            for (int side = 0; side < 2; side++)
            {
                GameObject g = new GameObject("Label " + text); g.transform.SetParent(parent, false);
                g.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw + side * 180f, 0));
                TextMesh m = g.AddComponent<TextMesh>(); m.text = text; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center;
                m.fontSize = 64; m.characterSize = size * 0.6f; m.color = color; m.fontStyle = FontStyle.Bold;
#if UNITY_2022_2_OR_NEWER
                m.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                m.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
                g.GetComponent<MeshRenderer>().sharedMaterial = m.font.material;
            }
        }

        // ---------------------------------------------------------------- props built in code
        static void Signal(CPNodeData n, Transform parent, Vector3 pos)
        {
            GameObject root = new GameObject("Walk signal"); root.transform.SetParent(parent, false); root.transform.position = pos;
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder); post.name = "Post";
            post.transform.SetParent(root.transform, false); post.transform.localPosition = new Vector3(0, 1.2f, 0); post.transform.localScale = new Vector3(0.1f, 1.2f, 0.1f);
            post.GetComponent<Renderer>().sharedMaterial = Mat("metal");
            Box("Head", root.transform, new Vector3(0, 2.75f, 0), new Vector3(0.32f, 0.7f, 0.24f), "dark", false);
            CPSignal s = root.AddComponent<CPSignal>(); s.axis = -1;
            s.red = Box("Red", root.transform, new Vector3(0, 2.92f, 0), new Vector3(0.24f, 0.24f, 0.28f), "signal_red_off", false).GetComponent<Renderer>();
            s.green = Box("Green", root.transform, new Vector3(0, 2.58f, 0), new Vector3(0.24f, 0.24f, 0.28f), "signal_green_off", false).GetComponent<Renderer>();
            SignalMats(s);
        }

        static void SignalMats(CPSignal s)
        {
            s.redOn = Mat("signal_red_on"); s.redOff = Mat("signal_red_off"); s.greenOn = Mat("signal_green_on"); s.greenOff = Mat("signal_green_off");
            s.amberOn = Mat("signal_amber_on"); s.amberOff = Mat("signal_amber_off");
        }

        /// <summary>Street lamp: pole, arm over the road (armDir -1 = toward -X), warm emissive head.</summary>
        static void Lamp(Transform parent, Vector3 pos, float armDir)
        {
            GameObject root = new GameObject("Street lamp"); root.transform.SetParent(parent, false); root.transform.position = pos;
            Box("Base", root.transform, new Vector3(0, 0.3f, 0), new Vector3(0.32f, 0.6f, 0.32f), "pole", false);
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.name = "Pole";
            UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(root.transform, false); pole.transform.localPosition = new Vector3(0, 3.3f, 0); pole.transform.localScale = new Vector3(0.14f, 3.3f, 0.14f);
            pole.GetComponent<Renderer>().sharedMaterial = Mat("pole");
            Box("Arm", root.transform, new Vector3(armDir * 0.9f, 6.45f, 0), new Vector3(1.9f, 0.09f, 0.09f), "pole", false);
            Box("Lamp housing", root.transform, new Vector3(armDir * 1.75f, 6.38f, 0), new Vector3(0.75f, 0.12f, 0.36f), "pole", false);
            Box("Lamp", root.transform, new Vector3(armDir * 1.75f, 6.31f, 0), new Vector3(0.66f, 0.03f, 0.28f), "lamp", false);
            CapsuleCollider c = root.AddComponent<CapsuleCollider>(); c.radius = 0.16f; c.height = 6.6f; c.center = new Vector3(0, 3.3f, 0);
            SetStatic(root);
        }

        /// <summary>Car signal: pole on the corner, arm over the lanes, head with red / amber / green.
        /// data = [axis (0 avenue, 1 cross street), arm direction x, arm direction z, arm length].</summary>
        static void TrafficPole(Transform parent, Vector3 pos, float[] d)
        {
            int axis = d != null && d.Length > 0 ? (int)d[0] : 0;
            Vector3 arm = d != null && d.Length > 2 ? new Vector3(d[1], 0, d[2]).normalized : Vector3.left;
            float length = d != null && d.Length > 3 ? d[3] : 5f;
            GameObject root = new GameObject("Traffic signal"); root.transform.SetParent(parent, false); root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(arm); // local +Z points along the arm
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.name = "Pole";
            UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(root.transform, false); pole.transform.localPosition = new Vector3(0, 2.75f, 0); pole.transform.localScale = new Vector3(0.18f, 2.75f, 0.18f);
            pole.GetComponent<Renderer>().sharedMaterial = Mat("pole");
            Box("Arm", root.transform, new Vector3(0, 5.35f, length * 0.5f), new Vector3(0.12f, 0.12f, length), "pole", false);
            Transform head = Box("Head", root.transform, new Vector3(0, 4.75f, length - 0.4f), new Vector3(0.42f, 1.15f, 0.34f), "dark", false).transform;
            CPSignal s = root.AddComponent<CPSignal>(); s.axis = axis;
            s.red = Box("Red", head, new Vector3(0, 0.36f, 0), new Vector3(0.28f, 0.28f, 0.4f), "signal_red_off", false).GetComponent<Renderer>();
            s.amber = Box("Amber", head, new Vector3(0, 0f, 0), new Vector3(0.28f, 0.28f, 0.4f), "signal_amber_off", false).GetComponent<Renderer>();
            s.green = Box("Green", head, new Vector3(0, -0.36f, 0), new Vector3(0.28f, 0.28f, 0.4f), "signal_green_off", false).GetComponent<Renderer>();
            SignalMats(s);
            CapsuleCollider c = root.AddComponent<CapsuleCollider>(); c.radius = 0.2f; c.height = 5.5f; c.center = new Vector3(0, 2.75f, 0);
        }

        /// <summary>Tree crown collider on the canopy layer: the camera stops in front of the leaves,
        /// the courier walks through (layer collision ignored in CPGame).</summary>
        static void Canopy(GameObject tree)
        {
            Bounds leaves = new Bounds(); bool any = false;
            foreach (Renderer r in tree.GetComponentsInChildren<Renderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                Material[] mats = r.sharedMaterials; Mesh mesh = f.sharedMesh; Vector3[] v = mesh.vertices;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    if (mats[i] == null || !(mats[i].name.Contains("Leaves") || mats[i].name.Contains("Green"))) continue;
                    foreach (int idx in mesh.GetTriangles(i))
                    {
                        Vector3 p = tree.transform.InverseTransformPoint(r.transform.TransformPoint(v[idx]));
                        if (!any) { leaves = new Bounds(p, Vector3.zero); any = true; } else leaves.Encapsulate(p);
                    }
                }
            }
            if (!any) return;
            GameObject crown = new GameObject("Canopy (camera)"); crown.layer = CPGame.CanopyLayer;
            crown.transform.SetParent(tree.transform, false);
            BoxCollider box = crown.AddComponent<BoxCollider>(); box.center = leaves.center; box.size = leaves.size * 0.9f;
        }

        static void Mountains(Transform parent, Vector3 pos, float[] d)
        {
            float width = d != null && d.Length > 0 ? d[0] : 1400, height = d != null && d.Length > 1 ? d[1] : 400, depth = d != null && d.Length > 2 ? d[2] : 250;
            for (int layer = 0; layer < 2; layer++)
            {
                float h = layer == 0 ? height : height * 0.42f;
                float z0 = layer == 0 ? pos.z : pos.z - depth * 1.3f;
                System.Random rng = new System.Random(layer == 0 ? 91 : 17);
                int cols = 90; float w = width * (layer == 0 ? 1f : 0.85f);
                List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> tri = new List<int>();
                float[] ridge = new float[cols + 1];
                for (int i = 0; i <= cols; i++)
                {
                    float x = i / (float)cols;
                    float peaks = Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 9.3f + layer)), 0.7f) * 0.55f + Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 23.1f + 1.7f)), 1.5f) * 0.25f;
                    ridge[i] = h * (0.35f + peaks + (float)rng.NextDouble() * 0.08f) * Mathf.SmoothStep(0, 1, Mathf.Min(x, 1 - x) * 6f);
                }
                for (int i = 0; i <= cols; i++)
                {
                    float x = pos.x - w / 2 + w * i / cols;
                    float[] ys = { -5, ridge[i] * 0.55f, ridge[i] };
                    float[] zs = { z0 - depth * 0.5f, z0, z0 + depth * 0.5f };
                    for (int k = 0; k < 3; k++)
                    {
                        v.Add(new Vector3(x + (float)(rng.NextDouble() - 0.5) * 6f, ys[k], zs[k]));
                        uv.Add(new Vector2(i / (float)cols, Mathf.Clamp01(ys[k] / (layer == 0 ? height : height * 2.4f))));
                    }
                }
                for (int i = 0; i < cols; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        int a = i * 3 + k, b = a + 1, c = a + 3, e = a + 4;
                        tri.AddRange(new[] { a, b, c, b, e, c });
                    }
                Mesh m = new Mesh { name = "Alatau " + layer };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); FixWinding(m, Vector3.back); m.RecalculateNormals(); m.RecalculateBounds();
                SaveMesh(m);
                GameObject g = new GameObject(layer == 0 ? "Alatau range" : "Foothills"); g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = Mat("mountain");
                SetStatic(g);
            }
        }

        static void FixWinding(Mesh m, Vector3 viewerSide)
        {
            Vector3[] v = m.vertices; int[] t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(n, viewerSide) < 0) { int s = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = s; }
            }
            m.triangles = t;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, string mat, bool collider)
        {
            GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = localPos;
            MatSpec spec; Specs.TryGetValue(mat, out spec);
            g.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, spec != null ? spec.tile : Vector2.one, false);
            g.AddComponent<MeshRenderer>().sharedMaterial = Mat(mat);
            if (collider) g.AddComponent<BoxCollider>();
            g.layer = parent != null ? parent.gameObject.layer : 0;
            return g;
        }

        // ---------------------------------------------------------------- meshes and materials
        /// <summary>Box with UVs in metres / tile size, so textures keep their real scale on every face.
        /// Facades: v counts from the bottom of the box, so windows line up with the floors.</summary>
        static Mesh BoxMesh(Vector3 s, Vector2 tile, bool swap)
        {
            string key = s.x.ToString("F3") + "," + s.y.ToString("F3") + "," + s.z.ToString("F3") + "|" + tile.x + "," + tile.y + "|" + swap;
            Mesh cached;
            if (MeshCache.TryGetValue(key, out cached)) return cached;
            Vector3 h = s * 0.5f;
            List<Vector3> v = new List<Vector3>(); List<Vector3> nrm = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 n in normals)
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
                Vector3 w = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                int start = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float a = (k == 1 || k == 2) ? 1 : -1, b = k >= 2 ? 1 : -1;
                    Vector3 p = Vector3.Scale(n, h) + Vector3.Scale(u * a, h) + Vector3.Scale(w * b, h);
                    v.Add(p); nrm.Add(n);
                    Vector2 coord;
                    if (Mathf.Abs(n.y) > 0.5f) coord = swap ? new Vector2((p.z + h.z) / tile.x, (p.x + h.x) / tile.y) : new Vector2((p.x + h.x) / tile.x, (p.z + h.z) / tile.y);
                    else if (Mathf.Abs(n.x) > 0.5f) coord = new Vector2((p.z + h.z) / tile.x, (p.y + h.y) / tile.y);
                    else coord = new Vector2((p.x + h.x) / tile.x, (p.y + h.y) / tile.y);
                    uv.Add(coord);
                }
                int[] order = { 0, 1, 2, 0, 2, 3 };
                Vector3 cross = Vector3.Cross(v[start + 1] - v[start], v[start + 2] - v[start]);
                if (Vector3.Dot(cross, n) < 0) order = new[] { 0, 2, 1, 0, 3, 2 };
                foreach (int o in order) t.Add(start + o);
            }
            Mesh m = new Mesh { name = "Box " + key };
            m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents();
            SaveMesh(m);
            MeshCache[key] = m;
            return m;
        }

        static void SaveMesh(Mesh m)
        {
            if (meshAsset == null) { meshAsset = m; AssetDatabase.CreateAsset(m, Gen + "/CityMeshes.asset"); }
            else AssetDatabase.AddObjectToAsset(m, meshAsset);
        }

        static Material Mat(string key)
        {
            if (string.IsNullOrEmpty(key)) key = "white";
            Material m;
            if (Mats.TryGetValue(key, out m)) return m;
            MatSpec spec;
            if (!Specs.TryGetValue(key, out spec)) { Debug.LogWarning("Courier Dash: unknown material " + key); spec = new MatSpec(); }
            string path = Gen + "/Materials/" + key + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(lit);
            else m.shader = lit;
            m.name = key; m.color = spec.color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", spec.color);
            if (!string.IsNullOrEmpty(spec.texture))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + spec.texture + ".png");
                if (tex == null) Debug.LogWarning("Courier Dash: missing texture " + spec.texture);
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", spec.smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", spec.smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", spec.metal);
            if (spec.emission.maxColorComponent > 0)
            {
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", spec.emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (created) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            Mats[key] = m;
            return m;
        }

        // ---------------------------------------------------------------- helpers
        static Transform Point(string name, Transform parent, Vector3 position)
        {
            Transform t = new GameObject(name).transform; t.SetParent(parent, false); t.position = position; return t;
        }
        static void SetStatic(GameObject g)
        {
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }
        static void SetLayer(GameObject g, int layer) { foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
        static Vector3 V(float[] a) { return a == null || a.Length < 3 ? Vector3.zero : new Vector3(a[0], a[1], a[2]); }
        static Color Hex(string value) { Color c; ColorUtility.TryParseHtmlString("#" + value, out c); return c; }
        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
        static void AddToBuild()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
