using System.Collections.Generic;
using UnityEngine;

namespace DeliveryDash
{
    // Presentation only: gives every map its own colours, light and fog and hides the old route arrows.
    // All buildings are models from the free Kenney City Kit (CC0, kenney.nl): the route buildings get a model
    // of the same size, and rows of models fill the empty ground next to the route. Plus a second mountain range.
    // No colliders are added or changed, so the route and the obstacles stay the same.
    public sealed class DDMapStyle : MonoBehaviour
    {
        sealed class Theme
        {
            public Color[] facades;
            public Color window, horizon, zenith, fog, sun;
            public float fogDensity, sunIntensity, windowGlow;
        }

        static readonly Theme[] Themes =
        {
            // 0. City Rooftops: warm day over Arbat.
            new Theme
            {
                facades = new[] { Hex(0xE8B07A), Hex(0xF2DEB8), Hex(0xC9714F), Hex(0xEFD27A), Hex(0xB9C7A3), Hex(0xE59C8C) },
                window = Hex(0x5A7FA6), horizon = Hex(0xCFE6F5), zenith = Hex(0x2F79C8), fog = Hex(0xCFE6F5),
                sun = Hex(0xFFF1D6), fogDensity = .0009f, sunIntensity = 1.15f, windowGlow = 0f
            },
            // 1. Industrial Express: rusty factories in a dusty sunset.
            new Theme
            {
                facades = new[] { Hex(0x8C8F93), Hex(0xA5552E), Hex(0x6E7558), Hex(0xB9A68A), Hex(0x5B6470), Hex(0xC77A33) },
                window = Hex(0x2F3A44), horizon = Hex(0xF0A86A), zenith = Hex(0x5B4F7A), fog = Hex(0xC9906A),
                sun = Hex(0xFFB070), fogDensity = .0022f, sunIntensity = 1.0f, windowGlow = 0f
            },
            // 2. Skyline Rush: modern glass towers, cold clear sky.
            new Theme
            {
                facades = new[] { Hex(0x9FC7DE), Hex(0xE9F1F7), Hex(0x4F7FA8), Hex(0x7FD1C8), Hex(0xB8BEC9), Hex(0x2E5D86) },
                window = Hex(0xBFE9FF), horizon = Hex(0xE4F3FF), zenith = Hex(0x1652A8), fog = Hex(0xDCEEFF),
                sun = Hex(0xFFFFFF), fogDensity = .0006f, sunIntensity = 1.3f, windowGlow = .25f
            },
            // 3. Night Delivery: dark blocks with neon windows.
            new Theme
            {
                facades = new[] { Hex(0x2A2F4F), Hex(0x3B2A55), Hex(0x1F3A4D), Hex(0x452F3F), Hex(0x2D2D3A), Hex(0x223050) },
                window = Hex(0xFFD36B), horizon = Hex(0x2A1F4A), zenith = Hex(0x05081A), fog = Hex(0x2B2350),
                sun = Hex(0x8FA6FF), fogDensity = .0018f, sunIntensity = .45f, windowGlow = .9f
            }
        };

        static readonly Color[] NightNeon = { Hex(0xFF4FD8), Hex(0x3FF2FF), Hex(0xFFD36B), Hex(0x8CFF6B) };

        public void Apply(DDRun run)
        {
            Theme theme = Themes[Mathf.Clamp(run.mapIndex, 0, Themes.Length - 1)];
            System.Random random = new System.Random(1000 + run.mapIndex * 97);
            MaterialPropertyBlock block = new MaterialPropertyBlock();

            ApplyAtmosphere(theme);

            List<Renderer> buildings = new List<Renderer>(), windows = new List<Renderer>();
            foreach (Renderer renderer in FindObjectsOfType<Renderer>())
            {
                string name = renderer.gameObject.name;

                // The orange route arrows are removed: the checkpoint marker shows the way.
                if (name == "Route arrow head" || name == "Route arrow shaft") renderer.gameObject.SetActive(false);
                else if (name == "Almaty residential block" || IsRouteBuilding(name)) buildings.Add(renderer);
                else if (name == "Facade window") windows.Add(renderer);
            }

            // All buildings come from the free Kenney City Kit. Without the kit the old painted boxes stay.
            bool kenney = DDKenneyCity.Get("Commercial", "building-a") != null;
            List<Bounds> replaced = new List<Bounds>();
            if (kenney) ReplaceBuildings(run.mapIndex, random, buildings, windows, replaced);
            else PaintBoxes(run.mapIndex, theme, random, block, buildings, windows);

            AddCity(run.mapIndex, theme, random, kenney, replaced);
            AddMountains(random, block);
        }

        static bool IsRouteBuilding(string name)
        {
            return name == "Building" || (name.StartsWith("Building ") && name.Length > 9 && char.IsDigit(name[9]));
        }

        void PaintBoxes(int map, Theme theme, System.Random random, MaterialPropertyBlock block, List<Renderer> buildings, List<Renderer> windows)
        {
            foreach (Renderer renderer in buildings)
            {
                Color facade = theme.facades[random.Next(theme.facades.Length)];
                facade *= 0.88f + (float)random.NextDouble() * 0.24f;
                facade.a = 1f;
                Paint(renderer, block, facade, Color.black);
            }
            foreach (Renderer renderer in windows)
            {
                bool lit = theme.windowGlow > 0f && random.NextDouble() < 0.6;
                Color window = map == 3 && lit ? NightNeon[random.Next(NightNeon.Length)] : theme.window;
                Paint(renderer, block, window, lit ? window * theme.windowGlow : Color.black);
            }
        }

        // ---------- Kenney City Kit buildings ----------

        List<DDKitModel> fitPool, suburban, commercialLow, commercialTall, skyscrapers, industrial, industrialProps, lowDetail, trees;

        void LoadKit()
        {
            string[] office = DDKenneyCity.Names("building-", 'a', 'n');
            suburban = DDKenneyCity.GetAll("Suburban", DDKenneyCity.Names("building-type-", 'a', 'u'));
            commercialLow = DDKenneyCity.GetAll("Commercial", "building-a", "building-b", "building-c", "building-d", "building-e", "building-h", "building-i", "building-j", "building-k");
            commercialTall = DDKenneyCity.GetAll("Commercial", "building-f", "building-g", "building-l", "building-m", "building-n");
            skyscrapers = DDKenneyCity.GetAll("Commercial", DDKenneyCity.Names("building-skyscraper-", 'a', 'e'));
            industrial = DDKenneyCity.GetAll("Industrial", DDKenneyCity.Names("building-", 'a', 't'));
            industrial.AddRange(DDKenneyCity.GetAll("Industrial", "chimney-large", "chimney-medium", "water-tower", "detail-tank-large"));
            industrialProps = DDKenneyCity.GetAll("Industrial", "shipping-container-a", "shipping-container-b", "shipping-container-c", "detail-tank", "detail-tank-large");
            lowDetail = DDKenneyCity.GetAll("Commercial", DDKenneyCity.Names("low-detail-building-", 'a', 'm'));
            trees = DDKenneyCity.GetAll("Suburban", "tree-large", "tree-small");
            List<DDKitModel> offices = DDKenneyCity.GetAll("Commercial", office);
            fitPool = new List<DDKitModel>();
            fitPool.AddRange(offices);
            fitPool.AddRange(skyscrapers);
            fitPool.AddRange(DDKenneyCity.GetAll("Industrial", "building-a", "building-b", "building-g", "building-k", "building-m", "building-p", "building-r", "building-s", "building-t"));
        }

        // Which kits fit the route buildings of each map. Route roofs are flat, so houses with
        // pitched roofs (Suburban) are used only in the background.
        static bool FitsMap(DDKitModel model, int map)
        {
            if (map == 1) return model.kit == "Industrial" || model.name == "building-c" || model.name == "building-e";
            return model.kit == "Commercial";
        }

        // Every box building (route buildings and residential blocks) gets a Kenney model of the same size.
        // Only the look of the old box is hidden, its collider stays, so the route does not change.
        void ReplaceBuildings(int map, System.Random random, List<Renderer> buildings, List<Renderer> windows, List<Bounds> replaced)
        {
            LoadKit();
            foreach (Renderer renderer in buildings)
            {
                Bounds b = renderer.bounds;
                float yaw;
                DDKitModel model = Closest(map, b.size, random, out yaw);
                if (model == null) continue;
                AddModel(model, DDKenneyCity.Fit(model, new Vector3(b.center.x, b.min.y, b.center.z), b.size, yaw), Variation(model.kit, random), Tint(map));
                renderer.enabled = false;
                replaced.Add(b);
            }

            // The old window boxes on these walls are not needed any more.
            foreach (Renderer window in windows)
            {
                bool hide = false;
                foreach (Bounds b in replaced)
                {
                    Bounds near = b;
                    near.Expand(1.5f);
                    if (near.Contains(window.bounds.center)) { hide = true; break; }
                }
                if (hide) window.enabled = false;
            }
        }

        // The model that has to be stretched the least to fill the box. One of the three best is taken,
        // so neighbour buildings are different.
        DDKitModel Closest(int map, Vector3 size, System.Random random, out float yaw)
        {
            List<DDKitModel> models = new List<DDKitModel>();
            List<float> scores = new List<float>();
            List<bool> turnedList = new List<bool>();
            foreach (DDKitModel m in fitPool)
            {
                if (!FitsMap(m, map)) continue;
                for (int t = 0; t < 2; t++)
                {
                    bool turned = t == 1;
                    float sx = (turned ? size.z : size.x) / m.bounds.size.x;
                    float sy = size.y / m.bounds.size.y;
                    float sz = (turned ? size.x : size.z) / m.bounds.size.z;
                    models.Add(m);
                    scores.Add(Mathf.Abs(Mathf.Log(sx / sy)) + Mathf.Abs(Mathf.Log(sz / sy)));
                    turnedList.Add(turned);
                }
            }
            yaw = 0f;
            if (models.Count == 0) return null;

            int[] order = new int[models.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            System.Array.Sort(order, (a, c) => scores[a].CompareTo(scores[c]));
            int pick = order[random.Next(Mathf.Min(3, order.Length))];
            yaw = (turnedList[pick] ? 90f : 0f) + (random.NextDouble() < 0.5 ? 180f : 0f);
            return models[pick];
        }

        static string Variation(string kit, System.Random random)
        {
            int count = kit == "Commercial" ? 3 : 4;
            int v = random.Next(count);
            return v == 0 ? "colormap" : "variation-" + (char)('a' + v - 1);
        }

        static Color Tint(int map)
        {
            // Night: the same models, darker and a bit blue.
            return map == 3 ? new Color(0.42f, 0.45f, 0.62f) : Color.white;
        }

        // ---------- City blocks next to the route ----------

        // All parts of the new blocks are collected by colour and merged into a few big meshes,
        // so hundreds of houses cost only a few draw calls.
        readonly Dictionary<string, List<CombineInstance>> parts = new Dictionary<string, List<CombineInstance>>();
        readonly Dictionary<string, Color[]> partColors = new Dictionary<string, Color[]>();
        readonly Dictionary<string, Texture2D> partTextures = new Dictionary<string, Texture2D>();
        readonly List<Material> cityMaterials = new List<Material>();
        Mesh cubeMesh;

        void AddCity(int map, Theme theme, System.Random random, bool kenney, List<Bounds> replaced)
        {
            cubeMesh = PrimitiveMesh(PrimitiveType.Cube);

            // Bounds of everything the courier can stand on or touch.
            List<Bounds> route = new List<Bounds>(), roofs = new List<Bounds>();
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!c.enabled || !OnRoute(c.transform)) continue;
                route.Add(c.bounds);
                if (c.name.StartsWith("Roof ")) roofs.Add(c.bounds);
            }

            // Big backdrop pieces that must not be covered: old blocks, hill, tower, cranes, mountains.
            List<Bounds> keepFree = new List<Bounds>();
            float groundY = 0f;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.gameObject.name == "City street far below") { groundY = r.bounds.max.y; continue; }
                if (r.enabled && r.bounds.size.y > 8f && !OnRoute(r.transform)) keepFree.Add(r.bounds);
            }
            keepFree.AddRange(replaced);

            // Main menu has no route: the depot square is used instead and the city goes all around it.
            bool menu = roofs.Count == 0;
            if (menu)
            {
                GameObject square = GameObject.Find("Depot square");
                Renderer squareRenderer = square != null ? square.GetComponent<Renderer>() : null;
                if (squareRenderer == null) { BuildParts("DD_CityBlocks"); return; }
                Bounds sb = squareRenderer.bounds;
                route.Add(sb);
                roofs.Add(new Bounds(new Vector3(sb.center.x, groundY + 14f, sb.center.z), new Vector3(sb.size.x, 0.1f, sb.size.z)));
            }

            float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (Bounds b in roofs) { zMin = Mathf.Min(zMin, b.min.z); zMax = Mathf.Max(zMax, b.max.z); }
            if (menu) { zMin -= 160f; zMax += 260f; }


            // Ground big enough that the edge of the world is never seen.
            Color asphalt = map == 3 ? new Color(0.07f, 0.07f, 0.1f) : new Color(0.17f, 0.18f, 0.2f);
            AddPart(cubeMesh, new Vector3(0f, groundY - 0.6f, (zMin + zMax) * 0.5f), Quaternion.identity,
                new Vector3(1600f, 1f, zMax - zMin + 1600f), Color.Lerp(asphalt, theme.fog, 0.12f), Color.black);

            // Rows of Kenney buildings on both sides. Distance is counted from the side of the route.
            float[] rowStart = { 14f, 36f, 60f, 86f, 124f };
            float[] rowWidth = { 14f, 16f, 18f, 20f, 26f };
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < rowStart.Length; row++)
                {
                    if (kenney)
                    {
                        float z = zMin - 70f + (float)random.NextDouble() * 6f;
                        while (z < zMax + 70f)
                            z += House(map, random, route, roofs, keepFree, groundY, side, row, rowStart[row], rowWidth[row], z) + 1.5f + (float)random.NextDouble() * 3f;
                    }

                    // Pavement along the street between two rows, trees on the first one in the old city.
                    if (row < rowStart.Length - 1)
                        Sidewalks(route, roofs, groundY, side, rowStart[row] + rowWidth[row] + 1f, zMin - 70f, zMax + 70f);
                    if (kenney && row == 0 && map == 0)
                        Trees(route, roofs, keepFree, groundY, side, rowStart[0] - 4f, zMin - 70f, zMax + 70f, random);
                }

            BuildParts("DD_CityBlocks");
        }

        static bool OnRoute(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (n == "Authored main route" || n == "Reusable obstacles and charges" || n.StartsWith("Building ")) return true;
                if (p.GetComponent<DDObstacle>() != null || p.GetComponent<DDCheckpoint>() != null || p.GetComponent<DDPickup>() != null) return true;
            }
            return false;
        }

        // Left and right side of the route and its highest roof between z0 and z1 (with a margin).
        // Before the start and after the delivery the nearest roofs are used.
        static void RouteAt(List<Bounds> route, List<Bounds> roofs, float z0, float z1, out float left, out float right, out float top)
        {
            float first = float.MaxValue, last = float.MinValue;
            foreach (Bounds b in roofs) { first = Mathf.Min(first, b.center.z); last = Mathf.Max(last, b.center.z); }
            float mid = Mathf.Clamp((z0 + z1) * 0.5f, first, last);
            z0 = Mathf.Min(z0, mid); z1 = Mathf.Max(z1, mid);

            left = float.MaxValue; right = float.MinValue; top = float.MinValue;
            foreach (Bounds b in route)
            {
                if (b.max.z < z0 - 16f || b.min.z > z1 + 16f) continue;
                left = Mathf.Min(left, b.min.x); right = Mathf.Max(right, b.max.x);
            }
            foreach (Bounds b in roofs)
                if (b.max.z >= z0 - 24f && b.min.z <= z1 + 24f) top = Mathf.Max(top, b.max.y);
        }

        // One Kenney building in a row. Returns how much space it took along the street.
        float House(int map, System.Random random, List<Bounds> route, List<Bounds> roofs, List<Bounds> keepFree, float groundY,
            int side, int row, float start, float maxWidth, float z0)
        {
            float left, right, roofTop;
            RouteAt(route, roofs, z0, z0 + 14f, out left, out right, out roofTop);

            // Near buildings always stay clearly below the roofs, so nobody tries to jump on them.
            float maxHeight = row == 0 ? roofTop - 3f - groundY : 1000f;
            float scale;
            DDKitModel model = PickDecor(map, row, maxHeight, maxWidth, random, out scale);
            if (model == null) return 6f;

            // Kenney fronts look along +z: the building is turned so its front looks at the route.
            float yaw = side < 0 ? 90f : 270f;
            Vector2 foot = DDKenneyCity.Footprint(model, scale, yaw);
            float edge = side < 0 ? left : right;
            Vector3 bottom = new Vector3(edge + side * (start + foot.x * 0.5f), groundY, z0 + foot.y * 0.5f);
            float height = model.Height * scale;
            Bounds house = new Bounds(bottom + Vector3.up * height * 0.5f, new Vector3(foot.x + 2f, height, foot.y + 2f));
            foreach (Bounds b in keepFree) if (house.Intersects(b)) return foot.y;
            foreach (Bounds b in route) if (house.Intersects(b)) return foot.y;

            AddModel(model, DDKenneyCity.Place(model, bottom, Vector3.one * scale, yaw), Variation(model.kit, random), Tint(map));

            if (map == 3 && row <= 2 && random.NextDouble() < 0.45)
            {
                // Night: neon line along the roof edge.
                Color neon = NightNeon[random.Next(NightNeon.Length)];
                Vector3 up = bottom + Vector3.up * (height + 0.15f);
                float w = foot.x * 0.92f, d = foot.y * 0.92f;
                AddPart(cubeMesh, up + new Vector3(0f, 0f, d * 0.5f), Quaternion.identity, new Vector3(w, 0.3f, 0.25f), neon, neon);
                AddPart(cubeMesh, up - new Vector3(0f, 0f, d * 0.5f), Quaternion.identity, new Vector3(w, 0.3f, 0.25f), neon, neon);
                AddPart(cubeMesh, up + new Vector3(w * 0.5f, 0f, 0f), Quaternion.identity, new Vector3(0.25f, 0.3f, d), neon, neon);
                AddPart(cubeMesh, up - new Vector3(w * 0.5f, 0f, 0f), Quaternion.identity, new Vector3(0.25f, 0.3f, d), neon, neon);
            }
            return foot.y;
        }

        // Which buildings stand in which row: low ones near the route, towers far away.
        DDKitModel PickDecor(int map, int row, float maxHeight, float maxWidth, System.Random random, out float scale)
        {
            List<DDKitModel> pool;
            scale = 8f;
            if (row >= 3) { pool = lowDetail; scale = map == 2 ? 18f : 13f; }
            else if (map == 1) { pool = row == 0 ? industrialProps : industrial; scale = row == 0 ? 7f : 8f; }
            else if (map == 2) { pool = row == 0 ? commercialLow : (row == 1 ? commercialTall : skyscrapers); scale = 8.5f; }
            else if (map == 3) { pool = row == 0 ? commercialLow : (row == 1 ? commercialTall : skyscrapers); scale = 8f; }
            else { pool = row <= 1 ? suburban : commercialLow; scale = row <= 1 ? 8.5f : 8f; }
            scale *= 0.92f + (float)random.NextDouble() * 0.16f;
            if (pool == null || pool.Count == 0) return null;

            for (int tries = 0; tries < 8; tries++)
            {
                DDKitModel m = pool[random.Next(pool.Count)];
                Vector2 foot = DDKenneyCity.Footprint(m, scale, 90f);
                if (m.Height * scale <= maxHeight && foot.x <= maxWidth + 4f) return m;
            }
            return null;
        }

        void Trees(List<Bounds> route, List<Bounds> roofs, List<Bounds> keepFree, float groundY, int side, float start, float zFrom, float zTo, System.Random random)
        {
            if (trees == null || trees.Count == 0) return;
            for (float z = zFrom; z < zTo; z += 9f + (float)random.NextDouble() * 6f)
            {
                float left, right, top;
                RouteAt(route, roofs, z, z + 2f, out left, out right, out top);
                Vector3 bottom = new Vector3((side < 0 ? left : right) + side * start, groundY, z);
                bool free = true;
                foreach (Bounds b in route) if (b.Contains(new Vector3(bottom.x, b.center.y, bottom.z))) free = false;
                if (!free) continue;
                DDKitModel tree = trees[random.Next(trees.Count)];
                AddModel(tree, DDKenneyCity.Place(tree, bottom, Vector3.one * (7f + (float)random.NextDouble() * 2f), (float)random.NextDouble() * 360f), "colormap", Color.white);
            }
        }

        void AddModel(DDKitModel model, Matrix4x4 placement, string variation, Color tint)
        {
            string key = "k" + model.kit + variation + ColorUtility.ToHtmlStringRGB(tint);
            List<CombineInstance> list;
            if (!parts.TryGetValue(key, out list))
            {
                list = new List<CombineInstance>();
                parts[key] = list;
                partColors[key] = new[] { tint, tint.r < 1f ? new Color(0.015f, 0.015f, 0.03f) : Color.black };
                partTextures[key] = DDKenneyCity.Texture(model.kit, variation);
            }
            for (int i = 0; i < model.meshes.Count; i++)
                for (int sub = 0; sub < model.meshes[i].subMeshCount; sub++)
                    list.Add(new CombineInstance { mesh = model.meshes[i], subMeshIndex = sub, transform = placement * model.local[i] });
        }

        void Sidewalks(List<Bounds> route, List<Bounds> roofs, float groundY, int side, float start, float zFrom, float zTo)
        {
            for (float z = zFrom; z < zTo; z += 40f)
            {
                float left, right, top;
                RouteAt(route, roofs, z, z + 40f, out left, out right, out top);
                float x = (side < 0 ? left : right) + side * (start + 1.5f);
                AddPart(cubeMesh, new Vector3(x, groundY + 0.08f, z + 20f), Quaternion.identity, new Vector3(3f, 0.16f, 40.2f), new Color(0.56f, 0.55f, 0.52f), Color.black);
            }
        }

        void AddPart(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color color, Color emission)
        {
            // Colours are rounded a little, so similar colours share one material.
            string key = (mesh == cubeMesh ? "c" : "y") + ColorUtility.ToHtmlStringRGB(Round(color)) + ColorUtility.ToHtmlStringRGB(Round(emission));
            List<CombineInstance> list;
            if (!parts.TryGetValue(key, out list))
            {
                list = new List<CombineInstance>();
                parts[key] = list;
                partColors[key] = new[] { Round(color), Round(emission) };
            }
            list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, rotation, scale) });
        }

        static Color Round(Color c)
        {
            return new Color(Mathf.Round(c.r * 24f) / 24f, Mathf.Round(c.g * 24f) / 24f, Mathf.Round(c.b * 24f) / 24f, 1f);
        }

        void BuildParts(string name)
        {
            Shader shader = Shader.Find("DeliveryDash/CourierLit");
            if (shader == null) shader = Shader.Find("Standard");
            Transform root = new GameObject(name).transform;
            foreach (KeyValuePair<string, List<CombineInstance>> pair in parts)
            {
                Material material = new Material(shader);
                material.color = partColors[pair.Key][0];
                Texture2D texture;
                if (partTextures.TryGetValue(pair.Key, out texture) && texture != null) material.mainTexture = texture;
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", partColors[pair.Key][1]);
                cityMaterials.Add(material);

                // One mesh can hold about 65 000 vertices with 16-bit indices, 32-bit is used to be safe.
                Mesh mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = name + " " + pair.Key };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                GameObject go = new GameObject(pair.Key);
                go.layer = 2;
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            parts.Clear();
            partTextures.Clear();
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            return mesh;
        }

        // Second, lower mountain range behind the first one, so the mountains are not one flat row.
        void AddMountains(System.Random random, MaterialPropertyBlock block)
        {
            List<Renderer> peaks = new List<Renderer>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.gameObject.name == "Alatau mountain peak") peaks.Add(r);
            foreach (Renderer peak in peaks)
            {
                for (int i = 0; i < 2; i++)
                {
                    Transform copy = Instantiate(peak.gameObject, peak.transform.parent).transform;
                    copy.name = "Alatau back peak";
                    Vector3 scale = peak.transform.localScale;
                    copy.localScale = new Vector3(scale.x * (0.8f + (float)random.NextDouble() * 0.6f), scale.y * (0.6f + (float)random.NextDouble() * 0.5f), scale.z);
                    copy.position = peak.transform.position + new Vector3((i == 0 ? -1f : 1f) * (25f + (float)random.NextDouble() * 20f), 0f, 70f + (float)random.NextDouble() * 90f);
                    copy.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 90f, 0f);
                    Renderer r = copy.GetComponent<Renderer>();
                    Paint(r, block, new Color(0.48f, 0.53f, 0.62f), Color.black);
                }
            }
        }

        // Extra shapes on the background houses: towers, chimneys, antennas, pitched roofs, neon.
        // They have no colliders, so the route is not changed.
        void OnDestroy()
        {
            foreach (Material m in cityMaterials) if (m != null) Destroy(m);
        }

        static void ApplyAtmosphere(Theme theme)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = theme.fog;
            RenderSettings.fogDensity = theme.fogDensity;

            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Horizon"))
            {
                sky.SetColor("_Horizon", theme.horizon);
                sky.SetColor("_Zenith", theme.zenith);
            }

            foreach (Light light in FindObjectsOfType<Light>())
            {
                if (light.type != LightType.Directional) continue;
                light.color = theme.sun;
                light.intensity = theme.sunIntensity;
            }
        }

        static void Paint(Renderer renderer, MaterialPropertyBlock block, Color color, Color emission)
        {
            renderer.GetPropertyBlock(block);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            block.SetColor("_EmissionColor", emission);
            renderer.SetPropertyBlock(block);
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }
    }
}
