using System.Collections.Generic;
using UnityEngine;
using CourierDash.City;

namespace DeliveryDash
{
    // Fills the empty roofs of the route with challenges and prepares the course:
    // - every free roof gets one challenge (laser, cannons, maze, sliding wall, spinner, laser grid, drone);
    // - the maze walls are too high to jump, the only way is the zigzag through the gaps;
    // - props on a challenge roof (vents, low barriers) are removed, so they do not overlap the challenge;
    // - each map uses its own mix of challenges, so the maps play differently;
    // - wind zones lose their side rails, so the wind can really push the courier off;
    // - conveyors get steps (between the side guards), so the player climbs against the belt;
    // - the sliding gate covers the whole roof and throws the courier back when it hits;
    // - on Normal and Hard the last row of a maze has three exits, behind one of them the floor is missing.
    // (Cyan platforms over a shaft are made by DDLifts.)
    // Hazards hurt the parcel on the first touch (Safe Landing only protects landings).
    public sealed class DDHazardDirector : MonoBehaviour
    {
        enum Challenge { Laser, Cannons, Maze, SlidingWall, Spinner, LaserGrid, Drone }

        // Challenge mix for every map: index = DDRun.mapIndex.
        static readonly Challenge[][] MapMix =
        {
            new[] { Challenge.Maze, Challenge.Laser, Challenge.Drone, Challenge.Cannons, Challenge.Spinner, Challenge.SlidingWall },
            new[] { Challenge.Cannons, Challenge.SlidingWall, Challenge.Maze, Challenge.Drone, Challenge.LaserGrid },
            new[] { Challenge.Spinner, Challenge.Laser, Challenge.Drone, Challenge.LaserGrid, Challenge.Cannons, Challenge.Maze },
            new[] { Challenge.LaserGrid, Challenge.Drone, Challenge.Spinner, Challenge.Laser, Challenge.Maze, Challenge.Cannons, Challenge.SlidingWall }
        };

        sealed class Hazard
        {
            public Challenge type;
            public Transform root, part;
            public Vector3 origin, axis;
            public float floorY, width, length, period, offset, speed, size, travel;
            public bool upper;
            // Drone: 0 patrol, 1 aiming, 2 attack, 3 back to patrol.
            public int state;
            public float timer;
            public Vector3 target;
        }

        DDRun run;
        readonly List<Hazard> hazards = new List<Hazard>();
        Material matLaser, matMetal, matBall, matStripe, matWarn, matWall, matPit;

        // Maze walls: visible height is above the double jump, the invisible top stops Air Boost too.
        const float MazeHeight = 4.8f, MazeBlockHeight = 16f, GateHeight = 4.8f;
        Transform container;
        BoxCollider currentRoof;
        bool built;
        float difficultySpeed = 1f;

        public void Initialize(DDRun owner)
        {
            run = owner;
            if (run == null || run.menuOnly || built) return;
            built = true;

            Shader shader = Shader.Find("DeliveryDash/CourierLit");
            if (shader == null) shader = Shader.Find("Standard");
            matLaser = MakeMat(shader, new Color(1f, 0.12f, 0.22f), new Color(1f, 0.15f, 0.25f));
            matMetal = MakeMat(shader, new Color(0.18f, 0.21f, 0.27f), new Color(0.03f, 0.04f, 0.06f));
            matBall = MakeMat(shader, new Color(1f, 0.45f, 0.08f), new Color(0.6f, 0.2f, 0.02f));
            matStripe = MakeMat(shader, new Color(1f, 0.78f, 0.1f), new Color(0.25f, 0.18f, 0f));
            matWarn = MakeMat(shader, new Color(0.9f, 0.15f, 0.1f), new Color(0.35f, 0.03f, 0.02f));
            matWall = MakeMat(shader, new Color(0.42f, 0.52f, 0.66f), new Color(0.02f, 0.03f, 0.05f));
            matPit = MakeMat(shader, new Color(0.01f, 0.01f, 0.02f), Color.black);
            if (matPit.HasProperty("_Ambient")) matPit.SetFloat("_Ambient", 0f);

            container = new GameObject("DD_CourseChallenges").transform;
            difficultySpeed = run.Difficulty == DDDifficulty.Easy ? 0.8f : run.Difficulty == DDDifficulty.Normal ? 1f : 1.3f;

            RemoveWindRails();
            AddConveyorSteps();
            PlaceChallenges();
        }

        static Material MakeMat(Shader shader, Color col, Color emission)
        {
            Material m = new Material(shader);
            m.color = col;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_Ambient")) m.SetFloat("_Ambient", 0.6f);
            m.enableInstancing = true;
            return m;
        }

        // ---------- Course preparation ----------

        void RemoveWindRails()
        {
            int removed = 0;
            foreach (DDObstacle wind in FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
            {
                if (wind.kind != DDObstacleKind.Wind || wind.zone == null) continue;
                Bounds area = wind.zone.bounds;
                area.Expand(new Vector3(6f, 4f, 2f));
                foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
                {
                    string n = c.gameObject.name;
                    bool rail = n.Contains("rail") || n.Contains("guard") || n.Contains("Rail") || n.Contains("Guard");
                    if (!rail || !area.Intersects(c.bounds)) continue;
                    c.gameObject.SetActive(false);
                    removed++;
                }
            }
            if (removed > 0) Debug.Log("Delivery Dash: removed " + removed + " side rails inside wind zones.");
        }

        void AddConveyorSteps()
        {
            foreach (DDObstacle belt in FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
            {
                if (belt.kind != DDObstacleKind.Conveyor) continue;
                Collider deck = belt.solid != null ? belt.solid : belt.GetComponentInChildren<Collider>();
                if (deck == null) continue;
                // Steps are children of the conveyor, so standing on them still uses the belt speed.
                // Equal low steps along the belt: the player hops step to step while the belt pushes back.
                // Steps stop 0.8 m before the side guards, so they do not go into them.
                float length = deck.bounds.size.z;
                float stepWidth = deck.bounds.size.x - 1.6f;
                for (int i = 0; i < 4; i++)
                {
                    float along = -length * 0.3f + i * length * 0.2f;
                    Vector3 world = deck.bounds.center + belt.transform.forward * along + Vector3.up * (deck.bounds.extents.y + 0.23f);
                    Transform step = CreateBlock("Conveyor step " + (i + 1), belt.transform, world,
                        new Vector3(stepWidth, 0.45f, 0.8f), i % 2 == 0 ? matStripe : matMetal, true);
                    step.rotation = belt.transform.rotation;
                    DDTextures.Tile(step.GetComponent<Renderer>(), i % 2 == 0 ? DDTextures.Stripes : DDTextures.Tread, 1.2f);
                }
                // The moving belt lines are shorter, so their ends do not stick out of the steps.
                if (belt.stripes != null)
                    foreach (Transform line in belt.stripes)
                        if (line != null) line.localScale = new Vector3(line.localScale.x * (stepWidth - 0.4f) / Mathf.Max(0.1f, deck.bounds.size.x), line.localScale.y, line.localScale.z);
                belt.beltSpeed *= 1.35f;
            }
        }

        // ---------- Challenges on free roofs ----------

        void PlaceChallenges()
        {
            List<BoxCollider> roofs = new List<BoxCollider>();
            foreach (BoxCollider floor in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
                if (!floor.isTrigger && floor.enabled && floor.name.StartsWith("Roof ")
                    && floor.name.Contains("safe landing") && floor.bounds.size.x >= 7f && floor.bounds.size.z >= 7f)
                    roofs.Add(floor);
            roofs.Sort((a, b) => a.bounds.center.z.CompareTo(b.bounds.center.z));

            DDObstacle[] authored = FindObjectsByType<DDObstacle>(FindObjectsSortMode.None);
            DDPickup[] pickups = FindObjectsByType<DDPickup>(FindObjectsSortMode.None);
            Challenge[] mix = MapMix[Mathf.Clamp(run.mapIndex, 0, MapMix.Length - 1)];
            int placed = 0;

            for (int i = 1; i < roofs.Count - 1; i++)
            {
                Bounds roof = roofs[i].bounds;
                Bounds busy = roof;
                busy.Expand(new Vector3(-1f, 6f, -1f));
                if (!IsFree(busy, authored, pickups)) continue;

                Vector3 floor = new Vector3(roof.center.x, roof.max.y, roof.center.z);
                Challenge type = mix[placed % mix.Length];
                ClearRoofProps(roof);
                currentRoof = roofs[i];
                Build(type, roof, floor, placed);
                placed++;
            }
            Debug.Log("Delivery Dash: " + placed + " roof challenges placed on " + roofs.Count + " roofs.");
        }

        // Vents and low barriers stood inside the challenges (a cannon inside a vent, a barrier inside the maze).
        static readonly string[] RoofProps = { "Ventilation unit", "Vent grille", "Low parkour barrier", "V10 hurdle reflector" };

        void ClearRoofProps(Bounds roof)
        {
            Bounds area = roof;
            area.Expand(new Vector3(-0.5f, 8f, -0.5f));
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (System.Array.IndexOf(RoofProps, r.gameObject.name) < 0) continue;
                if (area.Contains(r.bounds.center)) r.gameObject.SetActive(false);
            }
        }

        bool IsFree(Bounds roof, DDObstacle[] authored, DDPickup[] pickups)
        {
            if (roof.Contains(run.spawn.position) || roof.Contains(run.pickup.position) || roof.Contains(run.delivery.position)) return false;
            foreach (Transform checkpoint in run.checkpoints)
                if (checkpoint != null && roof.Contains(checkpoint.position)) return false;
            foreach (DDCheckpoint gate in FindObjectsByType<DDCheckpoint>(FindObjectsSortMode.None))
            {
                Collider area = gate.GetComponent<Collider>();
                if (area != null && roof.Intersects(area.bounds)) return false;
            }
            foreach (DDObstacle obstacle in authored)
                if (roof.Contains(obstacle.transform.position)) return false;
            foreach (DDPickup pickup in pickups)
                if (roof.Contains(pickup.transform.position)) return false;
            return true;
        }

        void Build(Challenge type, Bounds roof, Vector3 floor, int index)
        {
            float width = roof.size.x;
            float length = roof.size.z;
            float period = (type == Challenge.Cannons ? 2.6f : 3.6f) / difficultySpeed;
            Hazard h = new Hazard { type = type, floorY = floor.y, width = width, length = length, period = period, offset = index * 0.73f };
            h.root = new GameObject(type + " challenge").transform;
            h.root.SetParent(container);
            h.root.position = floor;
            h.origin = floor;

            if (type == Challenge.Laser)
            {
                h.axis = Vector3.forward;
                h.upper = run.Difficulty != DDDifficulty.Easy;
                h.part = CreateVisual(PrimitiveType.Cube, "Laser beam", h.root, Vector3.up * 1.0f, new Vector3(width, 0.14f, 0.14f), matLaser);
                if (h.upper) CreateVisual(PrimitiveType.Cube, "Laser beam upper", h.part, new Vector3(0f, 1.35f / 0.14f, 0f), Vector3.one, matLaser);
                for (int side = -1; side <= 1; side += 2)
                    CreateVisual(PrimitiveType.Cube, "Laser pylon", h.root, new Vector3(side * width * 0.5f, 1.1f, 0f), new Vector3(0.3f, 2.2f, 0.3f), matMetal);
            }
            else if (type == Challenge.Cannons)
            {
                // Two cannons on opposite edges, shooting in turn.
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 muzzle = new Vector3(side * (width * 0.5f - 0.6f), 0.9f, (side < 0 ? -1f : 1f) * length * 0.2f);
                    CreateVisual(PrimitiveType.Cube, "Cannon base", h.root, muzzle + new Vector3(side * 0.3f, -0.5f, 0f), new Vector3(1f, 0.8f, 1.2f), matMetal);
                    Transform barrel = CreateVisual(PrimitiveType.Cylinder, "Cannon barrel", h.root, muzzle, new Vector3(0.6f, 0.6f, 0.6f), matMetal);
                    barrel.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                h.part = CreateVisual(PrimitiveType.Sphere, "Cannon ball A", h.root, Vector3.zero, Vector3.one * 0.9f, matBall);
                CreateVisual(PrimitiveType.Sphere, "Cannon ball B", h.root, Vector3.zero, Vector3.one * 0.9f, matBall);
                h.speed = 12f * difficultySpeed;
                h.period = Mathf.Max(h.period, width / h.speed + 0.5f);
            }
            else if (type == Challenge.Maze)
            {
                // Rows of tall walls, the gap changes side every row: the courier runs a zigzag.
                int rows = run.Difficulty == DDDifficulty.Hard ? 5 : run.Difficulty == DDDifficulty.Normal ? 4 : 3;
                float span = length * 0.62f;
                float gap = 2.6f;
                bool trap = run.Difficulty != DDDifficulty.Easy;
                for (int r = 0; r < rows; r++)
                {
                    float z = -span * 0.5f + r * span / (rows - 1);
                    if (trap && r == rows - 1)
                    {
                        MazeExits(h.root, floor, z, width, gap, (run.mapIndex + index) % 3);
                        continue;
                    }
                    float gapX = (r % 2 == 0 ? -1f : 1f) * width * 0.28f;
                    float leftWidth = width * 0.5f + gapX - gap * 0.5f;
                    float rightWidth = width * 0.5f - gapX - gap * 0.5f;
                    MazeWall(h.root, floor + new Vector3(-width * 0.5f + leftWidth * 0.5f, 0f, z), leftWidth, -1f);
                    MazeWall(h.root, floor + new Vector3(width * 0.5f - rightWidth * 0.5f, 0f, z), rightWidth, 1f);
                }
            }
            else if (type == Challenge.SlidingWall)
            {
                // Sliding gate as wide as the whole roof and too high to jump. It slides out to the side
                // along an overhead rail and comes back. A hit throws the courier back.
                h.size = width + 0.4f;
                h.travel = width + 1.2f;
                h.period = 5.2f / difficultySpeed;
                h.part = CreateBlock("Sliding gate", h.root, floor + Vector3.up * GateHeight * 0.5f, new Vector3(h.size, GateHeight, 0.6f), matBall, true);
                DDTextures.Tile(h.part.GetComponent<Renderer>(), DDTextures.Concrete, 2f);
                for (int band = 0; band < 2; band++)
                {
                    Transform stripe = CreateVisual(PrimitiveType.Cube, "Gate stripe", h.part, new Vector3(0f, band == 0 ? -0.3f : 0.38f, 0f), new Vector3(1.002f, 0.08f, 1.04f), matStripe);
                    DDTextures.Tile(stripe.GetComponent<Renderer>(), DDTextures.Stripes, 1f);
                }
                GameObject limit = new GameObject("Gate limit");
                limit.layer = 2;
                limit.transform.SetParent(h.part, false);
                limit.AddComponent<BoxCollider>().center = new Vector3(0f, (MazeBlockHeight * 0.5f) / GateHeight, 0f);
                limit.GetComponent<BoxCollider>().size = new Vector3(1f, MazeBlockHeight / GateHeight, 1f);

                // Overhead rail from the left roof edge to the place where the gate waits when open.
                float railLength = width + h.travel + 1.2f;
                Transform rail = CreateVisual(PrimitiveType.Cube, "Gate rail", h.root, new Vector3(-width * 0.5f - 0.6f + railLength * 0.5f, GateHeight + 0.35f, 0f), new Vector3(railLength, 0.35f, 0.5f), matMetal);
                DDTextures.Tile(rail.GetComponent<Renderer>(), DDTextures.Tread, 1f);
                for (int side = -1; side <= 1; side += 2)
                    for (int face = -1; face <= 1; face += 2)
                        CreateVisual(PrimitiveType.Cube, "Gate post", h.root, new Vector3(side * (width * 0.5f + 0.6f), (GateHeight + 0.5f) * 0.5f - 0.5f, face * 0.6f), new Vector3(0.3f, GateHeight + 1.5f, 0.3f), matMetal);
            }
            else if (type == Challenge.Spinner)
            {
                h.size = Mathf.Min(width, length) * 0.46f;
                h.part = new GameObject("Spinner hub").transform;
                h.part.SetParent(h.root, false);
                h.part.localPosition = Vector3.up * 0.55f;
                CreateVisual(PrimitiveType.Cylinder, "Spinner post", h.root, Vector3.up * 0.4f, new Vector3(0.7f, 0.4f, 0.7f), matMetal);
                CreateVisual(PrimitiveType.Cube, "Spinner bar", h.part, Vector3.zero, new Vector3(h.size * 2f, 0.35f, 0.35f), matWarn);
                if (run.Difficulty == DDDifficulty.Hard)
                    CreateVisual(PrimitiveType.Cube, "Spinner bar 2", h.part, Vector3.zero, new Vector3(0.35f, 0.35f, h.size * 2f), matWarn);
                h.speed = 110f * difficultySpeed;
            }
            else if (type == Challenge.LaserGrid)
            {
                // Three laser walls that blink in turn: wait for a gap, then run.
                h.part = new GameObject("Laser grid").transform;
                h.part.SetParent(h.root, false);
                for (int g = 0; g < 3; g++)
                {
                    float z = (g - 1) * length * 0.3f;
                    Transform wall = CreateVisual(PrimitiveType.Cube, "Laser wall " + g, h.part, new Vector3(0f, 1.25f, z), new Vector3(width, 2.5f, 0.08f), matLaser);
                    for (int side = -1; side <= 1; side += 2)
                        CreateVisual(PrimitiveType.Cube, "Laser post", h.root, new Vector3(side * width * 0.5f, 1.3f, z), new Vector3(0.25f, 2.6f, 0.25f), matMetal);
                    wall.gameObject.SetActive(false);
                }
            }
            else if (type == Challenge.Drone)
            {
                // Security drone: flies a figure eight over the roof, turns red and attacks the courier.
                h.size = Mathf.Min(width, length) * 0.36f;
                h.speed = 10f * difficultySpeed;
                h.part = new GameObject("Security drone").transform;
                h.part.SetParent(h.root, false);
                h.part.localPosition = Vector3.up * 2.4f;
                CreateVisual(PrimitiveType.Sphere, "Drone body", h.part, Vector3.zero, new Vector3(1.3f, 0.55f, 1.3f), matMetal);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        CreateVisual(PrimitiveType.Cube, "Drone arm", h.part, new Vector3(x * 0.45f, 0.05f, z * 0.45f), new Vector3(0.7f, 0.08f, 0.1f), matMetal).localRotation = Quaternion.Euler(0f, x * z * 45f, 0f);
                        CreateVisual(PrimitiveType.Cylinder, "Drone rotor", h.part, new Vector3(x * 0.8f, 0.18f, z * 0.8f), new Vector3(0.75f, 0.02f, 0.75f), matStripe);
                    }
                CreateVisual(PrimitiveType.Sphere, "Drone eye", h.part, new Vector3(0f, -0.05f, 0.55f), Vector3.one * 0.38f, matLaser);
            }
            // Metal parts get a tread plate texture, red bars get hazard stripes.
            foreach (Renderer r in h.root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == matMetal && r.name != "Gate rail" && r.name != "Trap pit") DDTextures.Tile(r, DDTextures.Tread, 0.8f);
                else if (r.sharedMaterial == matWarn) DDTextures.Tile(r, DDTextures.Stripes, 1f);
            }
            hazards.Add(h);
        }

        void MazeWall(Transform parent, Vector3 bottom, float wallWidth, float side)
        {
            if (wallWidth < 0.4f) return;
            Transform wall = CreateBlock("Maze wall", parent, bottom + Vector3.up * MazeHeight * 0.5f, new Vector3(wallWidth, MazeHeight, 0.5f), matWall, true);
            DDTextures.Tile(wall.GetComponent<Renderer>(), DDTextures.Concrete, 1.6f);
            Transform top = CreateBlock("Maze wall top", parent, bottom + Vector3.up * (MazeHeight - 0.15f), new Vector3(wallWidth + 0.02f, 0.3f, 0.52f), matStripe, false);
            DDTextures.Tile(top.GetComponent<Renderer>(), DDTextures.Stripes, 1f);

            // Invisible part above the wall and over the roof edge: no jumping over, no walking around.
            GameObject block = new GameObject("Maze wall limit");
            block.transform.SetParent(parent, true);
            block.transform.position = bottom + new Vector3(side * 0.75f, MazeBlockHeight * 0.5f, 0f);
            block.AddComponent<BoxCollider>().size = new Vector3(wallWidth + 1.5f, MazeBlockHeight, 0.5f);
        }

        // Last maze row with three exits. Behind the trap exit the roof is cut away: a fall back to the checkpoint.
        void MazeExits(Transform parent, Vector3 floor, float z, float width, float gap, int trap)
        {
            float[] exits = { -width * 0.3f, 0f, width * 0.3f };
            float left = -width * 0.5f;
            for (int e = 0; e <= 3; e++)
            {
                float right = e < 3 ? exits[e] - gap * 0.5f : width * 0.5f;
                float wallWidth = right - left;
                float side = e == 0 ? -1f : e == 3 ? 1f : 0f;
                if (side == 0f)
                {
                    if (wallWidth >= 0.4f)
                    {
                        Transform inner = CreateBlock("Maze wall", parent, floor + new Vector3((left + right) * 0.5f, MazeHeight * 0.5f, z), new Vector3(wallWidth, MazeHeight, 0.5f), matWall, true);
                        DDTextures.Tile(inner.GetComponent<Renderer>(), DDTextures.Concrete, 1.6f);
                        Transform top = CreateBlock("Maze wall top", parent, floor + new Vector3((left + right) * 0.5f, MazeHeight - 0.15f, z), new Vector3(wallWidth + 0.02f, 0.3f, 0.52f), matStripe, false);
                        DDTextures.Tile(top.GetComponent<Renderer>(), DDTextures.Stripes, 1f);
                        GameObject block = new GameObject("Maze wall limit");
                        block.transform.SetParent(parent, true);
                        block.transform.position = floor + new Vector3((left + right) * 0.5f, MazeBlockHeight * 0.5f, z);
                        block.AddComponent<BoxCollider>().size = new Vector3(wallWidth, MazeBlockHeight, 0.5f);
                    }
                }
                else MazeWall(parent, floor + new Vector3((left + right) * 0.5f, 0f, z), wallWidth, side);
                if (e < 3) left = exits[e] + gap * 0.5f;
            }

            if (currentRoof == null) return;
            Bounds roof = currentRoof.bounds;
            Bounds pit = new Bounds();
            float x = floor.x + exits[trap];
            pit.SetMinMax(new Vector3(x - gap * 0.5f - 0.3f, roof.min.y - 30f, floor.z + z + 0.25f),
                new Vector3(x + gap * 0.5f + 0.3f, roof.max.y + 0.5f, roof.max.z - 0.8f));
            foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || !c.enabled || c.transform.IsChildOf(parent)) continue;
                Bounds b = c.bounds;
                if (b.max.y > roof.max.y + 0.5f || b.max.y < roof.min.y - 30f) continue;
                if (b.max.x <= pit.min.x || b.min.x >= pit.max.x || b.max.z <= pit.min.z || b.min.z >= pit.max.z) continue;
                DDCut.CutOut(c.gameObject, pit);
            }
            DDCut.HideInside(pit, parent);

            // Dark pit (the outer wall of the house stays), and a fall zone inside it.
            Transform hole = CreateVisual(PrimitiveType.Cube, "Trap pit", parent, Vector3.zero, Vector3.one, matMetal);
            hole.position = new Vector3(pit.center.x, roof.max.y - 2.5f, pit.center.z);
            hole.localScale = new Vector3(pit.size.x - 0.05f, 5f, pit.size.z - 0.05f);
            hole.GetComponent<Renderer>().sharedMaterial = matPit;
            DDFallZone.Create("Maze trap fall", new Vector3(pit.center.x, roof.max.y - 3.5f, pit.center.z),
                new Vector3(pit.size.x, 4f, pit.size.z), run, "Maze trap: this exit had no floor", 15f);
        }

        // ---------- Runtime ----------

        public void ResetHazards()
        {
            foreach (Hazard h in hazards) { h.state = 0; h.timer = 0f; Animate(h, 0f, false); }
        }

        void Update()
        {
            if (run == null || run.menuOnly || run.Paused || run.State != DDState.Running || run.motor == null) return;
            float clock = run.ObstacleClock;
            for (int i = 0; i < hazards.Count; i++) Animate(hazards[i], clock, true);
        }

        void Animate(Hazard h, float clock, bool checkHits)
        {
            Vector3 feet = run.motor.transform.position;
            Vector3 body = feet + Vector3.up * 0.95f;
            float phase = DDRules.Cycle(clock, h.period, h.offset);

            if (h.type == Challenge.Laser)
            {
                float z = Mathf.Sin(phase * Mathf.PI * 2f) * h.length * 0.38f;
                h.part.position = h.origin + Vector3.up * 1.0f + Vector3.forward * z;
                if (!checkHits) return;
                Vector3 local = body - h.part.position;
                if (Mathf.Abs(local.x) <= h.width * 0.5f && Mathf.Abs(local.z) <= 0.4f)
                {
                    float heightAboveFloor = feet.y - h.floorY;
                    bool hitLow = heightAboveFloor < 1.15f;
                    bool hitHigh = h.upper && heightAboveFloor > 1.2f && heightAboveFloor < 2.5f;
                    if (hitLow || hitHigh) run.Damage(22f, "Laser hit: jump over the lower beam, stay under the upper one");
                }
            }
            else if (h.type == Challenge.Cannons)
            {
                for (int b = 0; b < 2; b++)
                {
                    Transform ball = h.root.GetChild(h.root.childCount - 2 + b);
                    float side = b == 0 ? -1f : 1f;
                    float since = Mathf.Repeat(clock + h.offset + b * h.period * 0.5f, h.period);
                    float travelled = since * h.speed;
                    bool flying = travelled <= h.width;
                    ball.gameObject.SetActive(flying);
                    if (!flying) continue;
                    Vector3 start = h.origin + new Vector3(side * (h.width * 0.5f - 0.6f), 0.9f, side * h.length * 0.2f);
                    ball.position = start + Vector3.right * (-side) * travelled;
                    if (checkHits && Vector3.Distance(ball.position, body) < 1.0f)
                        run.Damage(18f, "Cannon ball hit: jump over it or wait");
                }
            }
            else if (h.type == Challenge.SlidingWall)
            {
                // Closed 45% of the cycle, opens, stays open 35%, closes again.
                float open = phase < 0.45f ? 0f : phase < 0.55f ? (phase - 0.45f) / 0.1f : phase < 0.9f ? 1f : 1f - (phase - 0.9f) / 0.1f;
                h.part.position = h.origin + new Vector3(Mathf.SmoothStep(0f, h.travel, open), GateHeight * 0.5f, 0f);
                if (!checkHits) return;
                Vector3 local = body - h.part.position;
                if (Mathf.Abs(local.x) < h.size * 0.5f + 0.35f && Mathf.Abs(local.z) < 0.3f + 0.5f && feet.y - h.floorY < GateHeight + 0.3f)
                {
                    Vector3 back = local.z < 0f ? Vector3.back : Vector3.forward;
                    run.motor.Knockback(back, 13f);
                    run.Damage(15f, "Sliding gate threw you back: run through when it is open");
                }
            }
            else if (h.type == Challenge.Spinner)
            {
                float angle = clock * h.speed + h.offset * 90f;
                h.part.localRotation = Quaternion.Euler(0f, angle, 0f);
                if (!checkHits || feet.y - h.floorY > 0.95f) return;
                Vector3 flat = new Vector3(body.x - h.origin.x, 0f, body.z - h.origin.z);
                if (flat.magnitude > h.size + 0.3f) return;
                bool second = run.Difficulty == DDDifficulty.Hard;
                if (DistanceToBar(flat, angle) < 0.55f || (second && DistanceToBar(flat, angle + 90f) < 0.55f))
                    run.Damage(20f, "Spinning bar: jump over it");
            }
            else if (h.type == Challenge.Drone)
            {
                AnimateDrone(h, clock, feet, body, checkHits);
            }
            else if (h.type == Challenge.LaserGrid)
            {
                for (int g = 0; g < 3; g++)
                {
                    Transform wall = h.part.GetChild(g);
                    float wallPhase = DDRules.Cycle(clock, h.period, h.offset + g * h.period / 3f);
                    bool on = wallPhase < 0.5f;
                    wall.gameObject.SetActive(on);
                    if (!checkHits || !on) continue;
                    Vector3 local = body - wall.position;
                    if (Mathf.Abs(local.x) <= h.width * 0.5f && Mathf.Abs(local.z) <= 0.35f && feet.y - h.floorY < 2.5f)
                        run.Damage(22f, "Laser wall: wait until it switches off");
                }
            }
        }

        void AnimateDrone(Hazard h, float clock, Vector3 feet, Vector3 body, bool checkHits)
        {
            float dt = checkHits ? Time.deltaTime : 0f;
            float t = clock * 0.8f + h.offset;
            Vector3 patrol = h.origin + new Vector3(Mathf.Sin(t) * h.size, 2.4f + Mathf.Sin(clock * 3f) * 0.12f, Mathf.Sin(t * 2f) * h.size * 0.6f);
            Transform eye = h.part.GetChild(h.part.childCount - 1);
            h.timer -= dt;

            if (!checkHits)
            {
                h.part.position = patrol;
                eye.gameObject.SetActive(true);
                return;
            }

            bool onRoof = Mathf.Abs(feet.x - h.origin.x) < h.width * 0.5f + 1f && Mathf.Abs(feet.z - h.origin.z) < h.length * 0.5f + 1f
                && feet.y > h.floorY - 1f && feet.y < h.floorY + 4f;

            if (h.state == 0)
            {
                h.part.position = Vector3.MoveTowards(h.part.position, patrol, h.speed * 0.5f * dt);
                if (onRoof && h.timer <= 0f) { h.state = 1; h.timer = 0.7f / difficultySpeed; }
            }
            else if (h.state == 1)
            {
                // Aiming: the drone stops and the red eye blinks. Then it flies to where the courier was.
                h.target = body;
                if (h.timer <= 0f) h.state = 2;
            }
            else if (h.state == 2)
            {
                h.part.position = Vector3.MoveTowards(h.part.position, h.target, h.speed * dt);
                if (Vector3.Distance(h.part.position, h.target) < 0.1f) { h.state = 3; }
            }
            else
            {
                h.part.position = Vector3.MoveTowards(h.part.position, patrol, h.speed * 0.6f * dt);
                if (Vector3.Distance(h.part.position, patrol) < 0.2f) { h.state = 0; h.timer = 1.2f; }
            }

            eye.gameObject.SetActive(h.state != 1 || Mathf.Repeat(Time.time * 8f, 1f) < 0.5f);
            Vector3 look = (h.state == 2 ? h.target : body) - h.part.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) h.part.rotation = Quaternion.Slerp(h.part.rotation, Quaternion.LookRotation(look), 8f * dt);

            if (h.state == 2 && Vector3.Distance(h.part.position, body) < 0.9f)
            {
                run.Damage(20f, "Security drone: move sideways when its light blinks");
                h.state = 3;
            }
        }

        static float DistanceToBar(Vector3 flat, float angle)
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.right;
            float along = Vector3.Dot(flat, dir);
            return (flat - dir * along).magnitude;
        }

        // ---------- Helpers ----------

        Transform CreateVisual(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) { col.enabled = false; Destroy(col); }
            go.layer = 2;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            Transform tf = go.transform;
            tf.SetParent(parent, false);
            tf.localPosition = localPos;
            tf.localScale = localScale;
            return tf;
        }

        Transform CreateBlock(string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = 0;
            Collider col = go.GetComponent<Collider>();
            if (col != null) col.enabled = solid;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Transform tf = go.transform;
            tf.SetParent(parent, true);
            tf.position = worldPos;
            tf.localScale = Vector3.one;
            tf.localScale = new Vector3(size.x / tf.lossyScale.x, size.y / tf.lossyScale.y, size.z / tf.lossyScale.z);
            return tf;
        }

        void OnDestroy()
        {
            foreach (Material m in new[] { matLaser, matMetal, matBall, matStripe, matWarn, matWall, matPit }) if (m != null) Destroy(m);
            if (container != null) Destroy(container.gameObject);
        }
    }
}
