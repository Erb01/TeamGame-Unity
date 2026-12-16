using System.Collections.Generic;
using UnityEngine;

namespace DeliveryDash
{
    // One model of Kenney City Kit: its meshes, where they lie inside the model and the size of the model.
    public sealed class DDKitModel
    {
        public string kit, name;
        public Bounds bounds;
        public readonly List<Mesh> meshes = new List<Mesh>();
        public readonly List<Matrix4x4> local = new List<Matrix4x4>();

        public float Height { get { return bounds.size.y; } }
    }

    // Loads the free Kenney City Kit models (CC0, kenney.nl) from
    // Assets/ThirdParty/Kenney City Kit/Resources/KenneyCity/<kit>/<name>.fbx.
    public static class DDKenneyCity
    {
        static readonly Dictionary<string, DDKitModel> cache = new Dictionary<string, DDKitModel>();

        public static DDKitModel Get(string kit, string name)
        {
            string key = kit + "/" + name;
            DDKitModel model;
            if (cache.TryGetValue(key, out model)) return model;

            GameObject prefab = Resources.Load<GameObject>("KenneyCity/" + key);
            if (prefab == null) { cache[key] = null; return null; }

            model = new DDKitModel { kit = kit, name = name };
            bool first = true;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                model.meshes.Add(filter.sharedMesh);
                model.local.Add(matrix);

                // Size of the model: corners of every mesh moved into the model space.
                Bounds b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = matrix.MultiplyPoint3x4(corner);
                    if (first) { model.bounds = new Bounds(p, Vector3.zero); first = false; }
                    else model.bounds.Encapsulate(p);
                }
            }
            if (first) model = null;
            cache[key] = model;
            return model;
        }

        public static List<DDKitModel> GetAll(string kit, params string[] names)
        {
            List<DDKitModel> list = new List<DDKitModel>();
            foreach (string name in names)
            {
                DDKitModel model = Get(kit, name);
                if (model != null) list.Add(model);
            }
            return list;
        }

        public static string[] Names(string prefix, char from, char to)
        {
            List<string> names = new List<string>();
            for (char c = from; c <= to; c++) names.Add(prefix + c);
            return names.ToArray();
        }

        public static Texture2D Texture(string kit, string variation)
        {
            return Resources.Load<Texture2D>("KenneyCity/" + kit + "/Textures/" + variation);
        }

        // Puts the model with its bottom centre at "bottom", turned by yaw, stretched to "size" (world axes).
        public static Matrix4x4 Fit(DDKitModel model, Vector3 bottom, Vector3 size, float yaw)
        {
            bool turned = Turned(yaw);
            Vector3 scale = new Vector3(
                (turned ? size.z : size.x) / model.bounds.size.x,
                size.y / model.bounds.size.y,
                (turned ? size.x : size.z) / model.bounds.size.z);
            return Place(model, bottom, scale, yaw);
        }

        public static Matrix4x4 Place(DDKitModel model, Vector3 bottom, Vector3 scale, float yaw)
        {
            Vector3 pivot = new Vector3(model.bounds.center.x, model.bounds.min.y, model.bounds.center.z);
            return Matrix4x4.TRS(bottom, Quaternion.Euler(0f, yaw, 0f), scale) * Matrix4x4.Translate(-pivot);
        }

        // Size on the ground (world x and z) of the model scaled by s and turned by yaw.
        public static Vector2 Footprint(DDKitModel model, float s, float yaw)
        {
            return Turned(yaw) ? new Vector2(model.bounds.size.z * s, model.bounds.size.x * s) : new Vector2(model.bounds.size.x * s, model.bounds.size.z * s);
        }

        public static bool Turned(float yaw)
        {
            return Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;
        }
    }
}
