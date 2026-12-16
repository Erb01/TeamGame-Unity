using UnityEngine;

namespace DeliveryDash
{
    // Replaces long text signs in the scenes with simple icons, so the route is not full of words.
    public static class DDWorldIcons
    {
        public static void Apply()
        {
            foreach (TextMesh text in Object.FindObjectsOfType<TextMesh>())
            {
                // Obstacle labels are changed by DDObstacle itself.
                if (text.GetComponentInParent<DDObstacle>() != null) continue;
                string value = text.text.ToUpper();

                if (value.Contains("CHECKPOINT"))
                {
                    // "CHECKPOINT 2" becomes just "2".
                    text.text = value.Replace("CHECKPOINT", "").Trim();
                }
                else if (value.Contains("DELIVERY / [E]"))
                {
                    AddIcon(text, "deliver", new Color(1f, 0.6f, 0.2f));
                }
                else if (value.Contains("SAFE SIDE LANE"))
                {
                    AddIcon(text, "lane", new Color(0.3f, 0.95f, 0.6f));
                }
                else if (value.Contains("EXPERT SHORTCUT"))
                {
                    AddIcon(text, "dash", new Color(1f, 0.55f, 0.15f));
                }
                else if (value.Contains("TRY HERE"))
                {
                    AddIcon(text, "shieldok", new Color(0.3f, 0.95f, 0.6f));
                }
                else
                {
                    // District names and big titles: only decoration, so they are hidden.
                    text.gameObject.SetActive(false);
                }
            }
        }

        // Puts an icon sprite where the text was and hides the text.
        static void AddIcon(TextMesh text, string iconName, Color color)
        {
            Texture2D texture = Resources.Load<Texture2D>("DDIcons/" + iconName);
            text.gameObject.SetActive(false);
            if (texture == null) return;

            GameObject icon = new GameObject("Icon " + iconName);
            icon.transform.SetParent(text.transform.parent, false);
            icon.transform.position = text.transform.position;
            icon.transform.rotation = text.transform.rotation;

            SpriteRenderer sprite = icon.AddComponent<SpriteRenderer>();
            // 128 pixels = 2 metres in the world.
            sprite.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 64f);
            sprite.color = color;
            icon.transform.localScale = Vector3.one;
            Vector3 parentScale = icon.transform.lossyScale;
            icon.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, parentScale.x), 1f / Mathf.Max(0.01f, parentScale.y), 1f);
        }
    }
}
