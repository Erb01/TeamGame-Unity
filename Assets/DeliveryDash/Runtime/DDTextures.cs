using UnityEngine;

namespace DeliveryDash
{
    // Small textures drawn in code once, so challenge blocks are not flat colours:
    // hazard stripes, concrete panels, metal tread plate and glass with a frame.
    // Tile() repeats a texture by the size of the block, so it is not stretched.
    public static class DDTextures
    {
        static Texture2D stripes, concrete, tread, grid;

        public static Texture2D Stripes { get { if (stripes == null) stripes = MakeStripes(); return stripes; } }
        public static Texture2D Concrete { get { if (concrete == null) concrete = MakeConcrete(); return concrete; } }
        public static Texture2D Tread { get { if (tread == null) tread = MakeTread(); return tread; } }
        public static Texture2D Grid { get { if (grid == null) grid = MakeGrid(); return grid; } }

        // Yellow and black diagonal bands, like on real barriers.
        static Texture2D MakeStripes()
        {
            Texture2D t = New("DD hazard stripes", 64);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool yellow = ((x + y) / 16) % 2 == 0;
                    t.SetPixel(x, y, yellow ? new Color(1f, 0.82f, 0.12f) : new Color(0.12f, 0.12f, 0.14f));
                }
            t.Apply();
            return t;
        }

        // Light concrete with noise and a dark seam between panels.
        static Texture2D MakeConcrete()
        {
            Texture2D t = New("DD concrete panel", 64);
            System.Random random = new System.Random(7);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float v = 0.86f + (float)random.NextDouble() * 0.14f;
                    if (x < 2 || y < 2) v = 0.55f;
                    t.SetPixel(x, y, new Color(v, v, v));
                }
            t.Apply();
            return t;
        }

        // Grey metal plate with small raised diamonds.
        static Texture2D MakeTread()
        {
            Texture2D t = New("DD tread plate", 32);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    int cx = x % 16, cy = y % 16;
                    bool diamond = Mathf.Abs(cx - 8) + Mathf.Abs(cy - 8) < 3;
                    float v = diamond ? 1f : 0.72f;
                    t.SetPixel(x, y, new Color(v, v, v));
                }
            t.Apply();
            return t;
        }

        // Bright frame with a lighter middle: used for the lift deck and the glass.
        static Texture2D MakeGrid()
        {
            Texture2D t = New("DD deck grid", 32);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    bool line = x < 2 || y < 2 || x == 16 || y == 16;
                    float v = line ? 0.55f : 1f;
                    t.SetPixel(x, y, new Color(v, v, v));
                }
            t.Apply();
            return t;
        }

        static Texture2D New(string name, int size)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = 4;
            return t;
        }

        // Puts the texture on one block and repeats it every "meters".
        public static void Tile(Renderer r, Texture texture, float meters)
        {
            if (r == null) return;
            Vector3 s = r.transform.lossyScale;
            float across = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetTexture("_MainTex", texture);
            block.SetVector("_MainTex_ST", new Vector4(Mathf.Max(1f, across / meters), Mathf.Max(1f, Mathf.Abs(s.y) / meters), 0f, 0f));
            r.SetPropertyBlock(block);
        }
    }
}
