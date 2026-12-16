using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DeliveryDash
{
    // Path of one run: courier position and turn every 0.1 s. Saved as JSON.
    [System.Serializable]
    public sealed class DDGhostData
    {
        public float step = 0.1f;
        public float time;
        public List<Vector3> points = new List<Vector3>();
        public List<float> yaw = new List<float>();

        // Position at any moment of the run, between two saved points.
        public bool Sample(float t, out Vector3 position, out float turn)
        {
            position = Vector3.zero;
            turn = 0f;
            if (points.Count == 0) return false;
            float index = Mathf.Clamp(t / step, 0f, points.Count - 1);
            int a = Mathf.FloorToInt(index), b = Mathf.Min(a + 1, points.Count - 1);
            float k = index - a;
            position = Vector3.Lerp(points[a], points[b], k);
            turn = Mathf.LerpAngle(yaw[a], yaw[b], k);
            return true;
        }
    }

    // "Race your best": while the courier runs, the path is recorded. A new record is saved to a file,
    // next time the best run is shown as a see-through courier that runs next to the player.
    public sealed class DDGhost : MonoBehaviour
    {
        DDRun run;
        DDGhostData best, current;
        Transform ghost;
        Material material;
        DDState lastState;
        float nextSample;
        Vector3 offset;

        public static string FilePath(string map, DDDifficulty difficulty)
        {
            return Path.Combine(Application.persistentDataPath, "ghost_" + map + "_" + difficulty + ".json");
        }

        public static DDGhostData Load(string path)
        {
            if (!File.Exists(path)) return null;
            DDGhostData data = JsonUtility.FromJson<DDGhostData>(File.ReadAllText(path));
            return data != null && data.points.Count > 1 && data.points.Count == data.yaw.Count ? data : null;
        }

        public void Init(DDRun owner)
        {
            run = owner;
            CharacterController body = run.motor.GetComponent<CharacterController>();
            offset = body != null ? body.center : Vector3.up;
            best = Load(FilePath(run.Map.id, run.Difficulty));
            Build();
            lastState = run.State;
        }

        void Build()
        {
            // Simple see-through figure: body, head and parcel box.
            ghost = new GameObject("DD_Ghost (best run)").transform;
            material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.35f, 0.9f, 1f, 0.35f) };
            Part(PrimitiveType.Capsule, new Vector3(0f, 0f, 0f), new Vector3(0.6f, 0.85f, 0.6f));
            Part(PrimitiveType.Sphere, new Vector3(0f, 0.95f, 0f), Vector3.one * 0.42f);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.25f, -0.38f), new Vector3(0.5f, 0.5f, 0.3f));
            ghost.gameObject.SetActive(false);
        }

        void Part(PrimitiveType type, Vector3 position, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(ghost, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            if (run == null || ghost == null) return;
            DDState state = run.State;

            // New attempt: start a new recording.
            if (state == DDState.Countdown && lastState != DDState.Countdown) current = new DDGhostData();
            if (state == DDState.Running && current == null) current = new DDGhostData();

            // Recording while the run goes.
            if (state == DDState.Running && current != null && run.Elapsed >= nextSample)
            {
                if (current.points.Count == 0) nextSample = 0f;
                current.points.Add(run.motor.transform.position);
                current.yaw.Add(run.motor.transform.eulerAngles.y);
                nextSample = current.points.Count * current.step;
            }

            // Delivered with a new record: this run becomes the ghost.
            if (state == DDState.Delivered && lastState != DDState.Delivered && run.NewRecord && current != null && current.points.Count > 1)
            {
                current.time = run.Elapsed;
                File.WriteAllText(FilePath(run.Map.id, run.Difficulty), JsonUtility.ToJson(current));
                best = current;
            }
            if (state != DDState.Running && state != DDState.Countdown) nextSample = 0f;
            lastState = state;

            // Showing the best run.
            bool show = best != null && DDSettings.Ghost && (state == DDState.Ready || state == DDState.Countdown || state == DDState.Running);
            Vector3 position;
            float turn;
            if (show && best.Sample(state == DDState.Running ? run.Elapsed : 0f, out position, out turn))
            {
                ghost.position = position + offset;
                ghost.rotation = Quaternion.Euler(0f, turn, 0f);
            }
            ghost.gameObject.SetActive(show);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
