using UnityEngine;
namespace DeliveryDash
{
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DDMountainMesh : MonoBehaviour
    {
        Mesh mesh;
        void OnEnable()
        {
            if (mesh != null) return;
            Vector3 a = new Vector3(-.5f, 0, -.5f), b = new Vector3(.5f, 0, -.5f), c = new Vector3(.5f, 0, .5f), d = new Vector3(-.5f, 0, .5f), top = Vector3.up;
            mesh = new Mesh();
            mesh.name = "Alatau peak";
            mesh.hideFlags = HideFlags.DontSave;
            mesh.vertices = new[] { a, top, b, b, top, c, c, top, d, d, top, a };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.zero, Vector2.up, Vector2.right, Vector2.zero, Vector2.up, Vector2.right, Vector2.zero, Vector2.up, Vector2.right };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        void OnDisable()
        {
            if (mesh != null)
            {
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
                mesh = null;
            }
        }
    }
}
