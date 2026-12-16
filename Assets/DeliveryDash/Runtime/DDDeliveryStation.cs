using System.Collections.Generic;
using UnityEngine;

namespace DeliveryDash
{
    // The delivery house gets its own look: a rooftop parcel station instead of a plain wall with a door.
    // - parcel lockers with one blinking green door (the customer's locker);
    // - a Kenney awning over the lockers and a big neon "ALMATY EXPRESS" sign above them;
    // - a Kenney shipping container as the parcel store, parasols and planters, a drone landing pad.
    // Everything stands away from the delivery point, so the way to it stays free.
    public sealed class DDDeliveryStation : MonoBehaviour
    {
        static readonly string[] OldParts = { "Customer entrance", "Delivery door", "V10 delivery terminal arch", "V10 delivery terminal pillar" };

        DDRun run;
        Transform root;
        Renderer targetDoor;
        Material doorOn, doorOff;
        readonly List<Object> created = new List<Object>();
        Shader lit;
        Bounds roof;
        Vector3 delivery;

        public void Apply(DDRun owner)
        {
            run = owner;
            if (run == null || run.menuOnly || run.delivery == null) return;
            delivery = run.delivery.position;
            lit = Shader.Find("DeliveryDash/CourierLit");
            if (lit == null) lit = Shader.Find("Standard");

            // The roof under the delivery point.
            bool found = false;
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                Bounds b = c.bounds;
                if (!c.enabled || c.isTrigger || !c.name.StartsWith("Roof ")) continue;
                if (delivery.x < b.min.x || delivery.x > b.max.x || delivery.z < b.min.z || delivery.z > b.max.z) continue;
                roof = b;
                found = true;
            }
            if (!found) return;

            // Where the old entrance wall stood: the lockers go there.
            Vector3 entrance = new Vector3(delivery.x, roof.max.y, Mathf.Min(roof.max.z - 1.5f, delivery.z + 4f));
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (System.Array.IndexOf(OldParts, t.name) < 0) continue;
                if (t.name == "Customer entrance") entrance = new Vector3(t.position.x, roof.max.y, t.position.z);
                t.gameObject.SetActive(false);
            }
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if ((r.name == "Low parkour barrier" || r.name == "Ventilation unit") && roof.Contains(new Vector3(r.bounds.center.x, roof.center.y, r.bounds.center.z)))
                    r.gameObject.SetActive(false);

            root = new GameObject("DD_DeliveryStation").transform;
            float y = roof.max.y;
            Lockers(new Vector3(entrance.x, y, entrance.z));
            Sign(new Vector3(entrance.x, y, entrance.z + 0.9f));

            // Container store on the left side, parasols on the right, drone pad in the back right corner.
            float left = roof.min.x + 1.6f, right = roof.max.x - 1.8f;
            Kit("Industrial", "shipping-container-a", new Vector3(left, y, roof.center.z - 1.5f), new Vector3(2.4f, 2.6f, 6f), 0f, true);
            Kit("Commercial", "detail-parasol-a", new Vector3(right, y, roof.min.z + 3f), new Vector3(1.9f, 2.4f, 1.9f), 0f, false);
            Kit("Commercial", "detail-parasol-b", new Vector3(right, y, roof.min.z + 6f), new Vector3(1.9f, 2.4f, 1.9f), 0f, false);
            Kit("Suburban", "planter", new Vector3(left, y, roof.min.z + 1.2f), new Vector3(1.6f, 0.8f, 1.6f), 0f, true);
            Kit("Suburban", "planter", new Vector3(right, y, roof.center.z + 1f), new Vector3(1.6f, 0.8f, 1.6f), 0f, true);
            Kit("Industrial", "solar-panel-landscape-group", new Vector3(left, y, roof.max.z - 2.2f), new Vector3(2.6f, 1.2f, 3f), 0f, true);
            DronePad(new Vector3(right - 0.6f, y, roof.max.z - 3.2f));
        }

        void Update()
        {
            // The customer's locker blinks green.
            if (targetDoor != null) targetDoor.sharedMaterial = Mathf.Repeat(Time.time * 1.6f, 1f) < 0.5f ? doorOn : doorOff;
        }

        // Parcel lockers: a box with 6 x 3 small doors, the middle one is the customer's.
        void Lockers(Vector3 bottom)
        {
            Material body = Mat(new Color(0.16f, 0.22f, 0.32f), Color.black, DDTextures.Concrete);
            Material frame = Mat(new Color(1f, 0.55f, 0.15f), new Color(0.25f, 0.1f, 0f), null);
            Material door = Mat(new Color(0.72f, 0.78f, 0.84f), Color.black, DDTextures.Tread);
            doorOn = Mat(new Color(0.25f, 1f, 0.5f), new Color(0.2f, 0.9f, 0.4f), null);
            doorOff = door;

            float width = 7f, height = 3f;
            Box("Parcel lockers", bottom + Vector3.up * height * 0.5f, new Vector3(width, height, 1f), body, true);
            Box("Lockers frame", bottom + new Vector3(0f, height + 0.08f, 0f), new Vector3(width + 0.2f, 0.16f, 1.1f), frame, false);
            int cols = 6, rows = 3;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    Vector3 p = bottom + new Vector3(-width * 0.5f + (c + 0.5f) * width / cols, 0.35f + (r + 0.5f) * (height - 0.5f) / rows, -0.52f);
                    Renderer d = Box("Locker door", p, new Vector3(width / cols - 0.12f, (height - 0.5f) / rows - 0.1f, 0.06f), door, false);
                    if (c == 2 && r == 1) targetDoor = d;
                }
            Kit("Commercial", "detail-awning-wide", bottom + new Vector3(0f, height - 0.2f, -0.9f), new Vector3(width + 0.4f, 0.9f, 1.4f), 180f, false);
        }

        // Big neon sign on two posts above the lockers.
        void Sign(Vector3 bottom)
        {
            Material post = Mat(new Color(0.2f, 0.24f, 0.3f), Color.black, DDTextures.Tread);
            Material board = Mat(new Color(0.06f, 0.09f, 0.16f), Color.black, null);
            Material neon = Mat(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.45f, 0.1f), null);
            for (int side = -1; side <= 1; side += 2)
                Box("Sign post", bottom + new Vector3(side * 3.2f, 3.2f, 0f), new Vector3(0.25f, 6.4f, 0.25f), post, false);
            Box("Sign board", bottom + new Vector3(0f, 5.6f, 0f), new Vector3(8f, 1.7f, 0.3f), board, false);
            Box("Sign neon top", bottom + new Vector3(0f, 6.5f, -0.1f), new Vector3(8.1f, 0.1f, 0.12f), neon, false);
            Box("Sign neon bottom", bottom + new Vector3(0f, 4.7f, -0.1f), new Vector3(8.1f, 0.1f, 0.12f), neon, false);
            Box("Sign parcel", bottom + new Vector3(-3.2f, 5.6f, -0.25f), new Vector3(0.9f, 0.9f, 0.2f), neon, false);

            GameObject text = new GameObject("Sign text");
            text.transform.SetParent(root, false);
            text.transform.position = bottom + new Vector3(0.5f, 5.6f, -0.2f);
            TextMesh mesh = text.AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (mesh.font != null) text.GetComponent<Renderer>().sharedMaterial = mesh.font.material;
            mesh.text = "ALMATY EXPRESS";
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.fontSize = 64;
            mesh.characterSize = 0.075f;
            mesh.color = new Color(1f, 0.72f, 0.3f);
        }

        // Landing pad with an "H" and a parked delivery drone.
        void DronePad(Vector3 center)
        {
            Material pad = Mat(new Color(0.22f, 0.26f, 0.32f), Color.black, DDTextures.Tread);
            Material mark = Mat(new Color(0.3f, 0.95f, 1f), new Color(0.1f, 0.5f, 0.6f), null);
            Material drone = Mat(new Color(0.9f, 0.92f, 0.95f), Color.black, null);
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Place(disc, "Drone pad", center + Vector3.up * 0.04f, new Vector3(2.8f, 0.04f, 2.8f), pad, false);
            Box("Pad mark", center + new Vector3(-0.45f, 0.09f, 0f), new Vector3(0.18f, 0.02f, 1.2f), mark, false);
            Box("Pad mark", center + new Vector3(0.45f, 0.09f, 0f), new Vector3(0.18f, 0.02f, 1.2f), mark, false);
            Box("Pad mark", center + new Vector3(0f, 0.09f, 0f), new Vector3(0.9f, 0.02f, 0.18f), mark, false);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Place(body, "Parked drone", center + Vector3.up * 0.45f, new Vector3(0.9f, 0.35f, 0.9f), drone, false);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    GameObject rotor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Place(rotor, "Drone rotor", center + new Vector3(x * 0.55f, 0.6f, z * 0.55f), new Vector3(0.5f, 0.015f, 0.5f), mark, false);
                }
        }

        // One Kenney model, stretched to "size", standing on "bottom". It is skipped if it is too close to the delivery point.
        void Kit(string kit, string name, Vector3 bottom, Vector3 size, float yaw, bool solid)
        {
            if (new Vector2(bottom.x - delivery.x, bottom.z - delivery.z).magnitude < 3.5f) return;
            DDKitModel model = DDKenneyCity.Get(kit, name);
            if (model == null) return;
            List<CombineInstance> parts = new List<CombineInstance>();
            Matrix4x4 placement = DDKenneyCity.Fit(model, bottom, size, yaw);
            for (int i = 0; i < model.meshes.Count; i++)
                for (int sub = 0; sub < model.meshes[i].subMeshCount; sub++)
                    parts.Add(new CombineInstance { mesh = model.meshes[i], subMeshIndex = sub, transform = placement * model.local[i] });
            Mesh mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = name };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            created.Add(mesh);

            GameObject go = new GameObject("Kenney " + name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat(Color.white, Color.black, DDKenneyCity.Texture(kit, "colormap"));
            if (solid) go.AddComponent<BoxCollider>();
        }

        Renderer Box(string name, Vector3 center, Vector3 size, Material mat, bool solid)
        {
            return Place(GameObject.CreatePrimitive(PrimitiveType.Cube), name, center, size, mat, solid);
        }

        Renderer Place(GameObject go, string name, Vector3 center, Vector3 size, Material mat, bool solid)
        {
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.position = center;
            go.transform.localScale = size;
            if (!solid) Destroy(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            return r;
        }

        Material Mat(Color color, Color emission, Texture texture)
        {
            Material m = new Material(lit) { color = color };
            if (texture != null) m.mainTexture = texture;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_Ambient")) m.SetFloat("_Ambient", 0.6f);
            created.Add(m);
            return m;
        }

        void OnDestroy()
        {
            foreach (Object o in created) if (o != null) Destroy(o);
            if (root != null) Destroy(root.gameObject);
        }
    }
}
