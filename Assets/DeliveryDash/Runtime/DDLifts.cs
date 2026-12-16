using System.Collections.Generic;
using UnityEngine;

namespace DeliveryDash
{
    // Cyan platforms become a lift over a shaft:
    // - the roof and the house under the platform are cut away, the lift shaft is 26 m long;
    // - a glass tube with a low ceiling covers the shaft, so nobody can jump or fly over it;
    // - the moving platform rides from one edge of the shaft to the other (slowest on Hard);
    // - a vanishing platform stays in the middle of a shorter shaft as the only step across;
    // - falling into the shaft sends the courier back to the last checkpoint.
    // Runs before the city is styled, so the Kenney houses are fitted to what is left.
    public sealed class DDLifts : MonoBehaviour
    {
        const float LiftShaft = 26f, StepGap = 5f, CeilingHeight = 3.4f;

        DDRun run;
        Material glass, frame;
        int built;

        public void Apply(DDRun owner)
        {
            run = owner;
            if (run == null || run.menuOnly) return;

            Shader lit = Shader.Find("DeliveryDash/CourierLit");
            if (lit == null) lit = Shader.Find("Standard");
            frame = new Material(lit) { color = new Color(0.30f, 0.36f, 0.44f) };
            frame.mainTexture = DDTextures.Tread;
            Shader transparent = Shader.Find("Sprites/Default");
            glass = new Material(transparent != null ? transparent : lit) { color = new Color(0.55f, 0.92f, 1f, 0.16f) };

            foreach (DDObstacle o in FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
            {
                if (o.kind != DDObstacleKind.MovingPlatform && o.kind != DDObstacleKind.DisappearingPlatform) continue;
                if (Mathf.Abs(o.transform.forward.z) < 0.95f) continue; // only platforms that lie along the route
                Collider deck = o.solid != null ? o.solid : o.GetComponentInChildren<Collider>();
                if (deck != null) Build(o, deck.bounds);
            }
            if (built > 0) Debug.Log("Delivery Dash: " + built + " lift shafts built.");
        }

        void Build(DDObstacle platform, Bounds deck)
        {
            bool lift = platform.kind == DDObstacleKind.MovingPlatform;
            float z0, z1;
            if (lift) { float middle = deck.center.z + 1.5f; z0 = middle - LiftShaft * 0.5f; z1 = middle + LiftShaft * 0.5f; }
            else { z0 = deck.min.z - StepGap; z1 = deck.max.z + StepGap; }
            float x0 = deck.min.x - 0.3f, x1 = deck.max.x + 0.3f, top = deck.max.y;

            // Short leftovers of a roof (under 2 m) are cut away too.
            List<GameObject> pieces = Pieces(platform, x0, x1, z0 - 30f, z1 + 30f, top);
            for (int pass = 0; pass < 3; pass++)
                foreach (GameObject p in pieces)
                {
                    Bounds b = Box(p);
                    if (b.max.z <= z0 || b.min.z >= z1) continue;
                    if (b.min.z < z0 && z0 - b.min.z < 2f) z0 = b.min.z;
                    if (b.max.z > z1 && b.max.z - z1 < 2f) z1 = b.max.z;
                }

            Bounds shaft = new Bounds();
            shaft.SetMinMax(new Vector3(x0, top - 80f, z0), new Vector3(x1, top + 3f, z1));
            if (Blocked(platform, shaft)) { Debug.Log("Delivery Dash: no lift shaft at " + platform.name + ", a checkpoint is there."); return; }

            foreach (GameObject p in pieces) DDCut.CutOut(p, shaft);
            DDCut.HideInside(shaft, platform.transform);

            Glass(shaft, top);
            DDFallZone.Create("Lift shaft fall", new Vector3(shaft.center.x, top - 12f, shaft.center.z),
                new Vector3(x1 - x0, 16f, z1 - z0), run, "Fell down the lift shaft: wait for the platform", 12f);

            // Deck gets a metal grid look.
            foreach (Renderer r in platform.GetComponentsInChildren<Renderer>())
                if (r.name == "Platform surface") DDTextures.Tile(r, DDTextures.Grid, 1.5f);

            if (lift)
            {
                // The lift rides from the near edge of the shaft to the far edge and back.
                float start = z0 + 0.3f + deck.extents.z, end = z1 - 0.3f - deck.extents.z;
                Vector3 offset = platform.transform.position - deck.center;
                Vector3 begin = new Vector3(deck.center.x, deck.center.y, start) + offset;
                Vector3 travel = Quaternion.Inverse(platform.transform.rotation) * (Vector3.forward * (end - start));
                float speed = run.Difficulty == DDDifficulty.Easy ? 3.5f : run.Difficulty == DDDifficulty.Normal ? 3f : 2f;
                platform.SetPath(begin, new[] { Vector3.zero, travel }, speed, 1.2f);
            }
            built++;
        }

        // Roofs, houses and route pieces that stand in the shaft area.
        List<GameObject> Pieces(DDObstacle platform, float x0, float x1, float z0, float z1, float top)
        {
            List<GameObject> list = new List<GameObject>();
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || !c.enabled || c.GetComponentInParent<DDObstacle>() != null) continue;
                if (c.GetComponentInParent<DDCheckpoint>() != null || c.GetComponentInParent<DDPickup>() != null) continue;
                Bounds b = c.bounds;
                if (b.max.x <= x0 || b.min.x >= x1 || b.max.z <= z0 || b.min.z >= z1) continue;
                if (b.max.y < 1f || b.max.y > top + 3f) continue; // street below and tall towers stay
                list.Add(c.gameObject);
            }
            return list;
        }

        static Bounds Box(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            return c != null ? c.bounds : go.GetComponent<Renderer>().bounds;
        }

        bool Blocked(DDObstacle platform, Bounds shaft)
        {
            Bounds flat = shaft;
            flat.Expand(new Vector3(0f, 200f, 0f));
            if (flat.Contains(run.spawn.position) || flat.Contains(run.pickup.position) || flat.Contains(run.delivery.position)) return true;
            foreach (Transform t in run.checkpoints) if (t != null && flat.Contains(t.position)) return true;
            foreach (DDCheckpoint gate in FindObjectsByType<DDCheckpoint>(FindObjectsSortMode.None)) if (flat.Contains(gate.transform.position)) return true;
            foreach (DDObstacle other in FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
                if (other != platform && flat.Contains(other.transform.position)) return true;
            return false;
        }

        // Glass tube over the shaft: low ceiling and side walls, metal ribs and four corner columns.
        void Glass(Bounds shaft, float top)
        {
            Transform root = new GameObject("Lift glass tube").transform;
            root.SetParent(transform, true);
            float x0 = shaft.min.x, x1 = shaft.max.x, z0 = shaft.min.z, z1 = shaft.max.z;
            float ceiling = top + CeilingHeight, cx = shaft.center.x, cz = shaft.center.z, length = z1 - z0, width = x1 - x0;

            // Invisible limits: nothing goes over the ceiling or around the sides.
            Limit(root, new Vector3(cx, ceiling + 10f, cz), new Vector3(width + 1.2f, 20f, length));
            for (int side = -1; side <= 1; side += 2)
                Limit(root, new Vector3(side < 0 ? x0 - 0.2f : x1 + 0.2f, top - 15f, cz), new Vector3(0.4f, 60f + CeilingHeight, length));

            // What the player sees: glass panels and a frame.
            Part(root, "Glass roof", new Vector3(cx, ceiling + 0.05f, cz), new Vector3(width, 0.1f, length), glass);
            for (int side = -1; side <= 1; side += 2)
                Part(root, "Glass side", new Vector3(side < 0 ? x0 : x1, top + CeilingHeight * 0.5f, cz), new Vector3(0.08f, CeilingHeight, length), glass);
            int ribs = Mathf.Max(2, Mathf.RoundToInt(length / 4f));
            for (int i = 0; i <= ribs; i++)
            {
                float z = z0 + length * i / ribs;
                Part(root, "Tube rib", new Vector3(cx, ceiling + 0.15f, z), new Vector3(width + 0.3f, 0.3f, 0.3f), frame);
                for (int side = -1; side <= 1; side += 2)
                    Part(root, "Tube rib", new Vector3(side < 0 ? x0 : x1, top + CeilingHeight * 0.5f, z), new Vector3(0.3f, CeilingHeight + 0.3f, 0.3f), frame);
            }
            // Corner columns down to the street: the shaft looks like a lift tower.
            float ground = 0f;
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Vector3 corner = new Vector3(a < 0 ? x0 : x1, 0f, b < 0 ? z0 : z1);
                    float h = ceiling - ground;
                    Part(root, "Lift column", new Vector3(corner.x, ground + h * 0.5f, corner.z), new Vector3(0.5f, h, 0.5f), frame);
                }
        }

        static void Limit(Transform parent, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject("Lift limit");
            go.layer = 2; // camera rays ignore it, the courier still collides with it
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Part(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = 2;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void OnDestroy()
        {
            if (glass != null) Destroy(glass);
            if (frame != null) Destroy(frame);
        }
    }

    // Cuts a box-shaped hole out of a roof or a house: the old block is switched off,
    // the parts in front of and behind the hole are made again as new blocks with the same look.
    public static class DDCut
    {
        public static void CutOut(GameObject piece, Bounds hole)
        {
            // Make collider bounds match the current Transform (needed right after objects are created or scaled).
            Physics.SyncTransforms();
            Collider col = piece.GetComponent<Collider>();
            Renderer ren = piece.GetComponent<Renderer>();
            Bounds b = col != null ? col.bounds : ren.bounds;
            if (b.max.x <= hole.min.x || b.min.x >= hole.max.x || b.max.z <= hole.min.z || b.min.z >= hole.max.z) return;
            if (b.max.y <= hole.min.y || b.min.y >= hole.max.y) return;

            Transform t = piece.transform;
            bool square = Mathf.Abs(t.forward.z) > 0.99f || Mathf.Abs(t.forward.x) > 0.99f;
            if (col != null) col.enabled = false;
            if (ren != null) ren.enabled = false;
            string name = piece.name;
            piece.name = "Cut away " + name;
            if (!square) return;

            // Up to four parts around the hole: in front, behind, left and right.
            Remake(piece, name, b, b.min.z, hole.min.z, b.min.x, b.max.x);
            Remake(piece, name, b, hole.max.z, b.max.z, b.min.x, b.max.x);
            float za = Mathf.Max(b.min.z, hole.min.z), zb = Mathf.Min(b.max.z, hole.max.z);
            Remake(piece, name, b, za, zb, b.min.x, hole.min.x);
            Remake(piece, name, b, za, zb, hole.max.x, b.max.x);
        }

        static void Remake(GameObject from, string name, Bounds b, float z0, float z1, float x0, float x1)
        {
            if (z1 - z0 < 0.3f || x1 - x0 < 0.3f) return;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = from.layer;
            go.transform.SetParent(from.transform.parent, true);
            go.transform.position = new Vector3((x0 + x1) * 0.5f, b.center.y, (z0 + z1) * 0.5f);
            go.transform.localScale = Vector3.one;
            Vector3 lossy = go.transform.lossyScale;
            go.transform.localScale = new Vector3((x1 - x0) / lossy.x, b.size.y / lossy.y, (z1 - z0) / lossy.z);
            Renderer old = from.GetComponent<Renderer>();
            Renderer r = go.GetComponent<Renderer>();
            if (old != null) { r.sharedMaterials = old.sharedMaterials; r.shadowCastingMode = old.shadowCastingMode; }
            else r.enabled = false;
            if (from.GetComponent<Collider>() == null) Object.Destroy(go.GetComponent<Collider>());
        }

        // Small things (vents, rails, edge lines, windows) inside the hole are hidden.
        public static void HideInside(Bounds hole, Transform keep)
        {
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || (keep != null && r.transform.IsChildOf(keep))) continue;
                if (r.GetComponentInParent<DDCheckpoint>() != null || r.GetComponentInParent<DDPickup>() != null) continue;
                Bounds b = r.bounds;
                if (b.size.x > 60f || b.size.z > 60f || b.max.y < 1f) continue;
                if (!hole.Contains(b.center))
                {
                    // Thin lines along the roof edge that cross the hole are cut like the roof.
                    bool line = r.GetComponent<MeshFilter>() != null && b.size.y < 0.4f && (b.size.x < 0.6f || b.size.z < 0.6f);
                    if (line && b.max.z > hole.min.z && b.min.z < hole.max.z && b.max.x > hole.min.x && b.min.x < hole.max.x && b.center.y < hole.max.y)
                        CutOut(r.gameObject, hole);
                    continue;
                }
                r.enabled = false;
                Collider c = r.GetComponent<Collider>();
                if (c != null) c.enabled = false;
            }
        }
    }

    // Trigger box: the courier who falls into it goes back to the last checkpoint.
    public sealed class DDFallZone : MonoBehaviour
    {
        DDRun run;
        string reason;
        float damage;

        public static DDFallZone Create(string name, Vector3 center, Vector3 size, DDRun run, string reason, float damage)
        {
            GameObject go = new GameObject(name);
            go.layer = 2;
            go.transform.position = center;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            DDFallZone zone = go.AddComponent<DDFallZone>();
            zone.run = run;
            zone.reason = reason;
            zone.damage = damage;
            return zone;
        }

        void OnTriggerEnter(Collider other)
        {
            if (run != null && other.GetComponent<DDMotor>() != null && run.State == DDState.Running)
                run.RequestRespawn(reason, damage);
        }
    }
}
