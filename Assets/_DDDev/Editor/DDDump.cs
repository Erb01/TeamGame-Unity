using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DeliveryDash;

// Dev only: writes what is in every map scene (obstacles, roofs, delivery point, objects near them) to text files.
public static class DDDump
{
    public static void Run()
    {
        string dir = "../dd_shots/dump";
        Directory.CreateDirectory(dir);
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            EditorSceneManager.OpenScene(s.path);
            StringBuilder sb = new StringBuilder();
            DDRun run = Object.FindFirstObjectByType<DDRun>();
            if (run != null && run.spawn != null)
                sb.AppendLine("SPAWN " + V(run.spawn.position) + " PICKUP " + V(run.pickup.position) + " DELIVERY " + V(run.delivery.position) + " " + Path(run.delivery));
            foreach (DDObstacle o in Object.FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
            {
                sb.Append("OBST " + o.kind + " " + Path(o.transform) + " pos " + V(o.transform.position) + " fwd " + V(o.transform.forward));
                if (o.solid != null) sb.Append(" solid " + B(o.solid.bounds));
                if (o.kind == DDObstacleKind.MovingPlatform) { sb.Append(" speed " + o.travelSpeed + " wp"); foreach (Vector3 w in o.localWaypoints) sb.Append(" " + V(w)); }
                sb.AppendLine(" period " + o.period);
                foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true)) sb.AppendLine("   R " + r.name + " " + B(r.bounds) + " " + (r.sharedMaterial != null ? r.sharedMaterial.color.ToString() : ""));
            }
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.GetComponentInParent<DDObstacle>() != null) continue;
                Renderer r = c.GetComponent<Renderer>();
                sb.AppendLine("COL " + (c.isTrigger ? "T " : "S ") + Path(c.transform) + " " + B(c.bounds) + (r != null && r.sharedMaterial != null ? " " + r.sharedMaterial.name + " " + r.sharedMaterial.color : ""));
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.GetComponent<Collider>() != null || r.GetComponentInParent<DDObstacle>() != null) continue;
                sb.AppendLine("REN " + Path(r.transform) + " " + B(r.bounds) + (r.sharedMaterial != null ? " " + r.sharedMaterial.name : ""));
            }
            File.WriteAllText(dir + "/" + System.IO.Path.GetFileNameWithoutExtension(s.path) + ".txt", sb.ToString());
        }
        Debug.Log("DD DUMP DONE");
    }

    static string V(Vector3 v) { return "(" + v.x.ToString("F1") + "," + v.y.ToString("F1") + "," + v.z.ToString("F1") + ")"; }
    static string B(Bounds b) { return "c" + V(b.center) + " s" + V(b.size); }
    static string Path(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
}
