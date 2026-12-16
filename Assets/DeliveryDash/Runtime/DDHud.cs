using System;
using System.Collections.Generic;
using UnityEngine;
using CourierDash.City;

namespace DeliveryDash
{
    // Menu and HUD drawn with OnGUI. Buttons are icons, the name of a button
    // appears only under the selected one (tooltip), so the screen stays clean.
    public sealed class DDHud : MonoBehaviour
    {
        public DDRun run;
        public Camera view;

        enum Page { None, Title, Maps, Upgrades, Courier, Settings, Controls, Pause, Results, Briefing }
        enum Kind { Tile, Card, Toggle, Slider, Choice }

        sealed class Item
        {
            public Kind kind;
            public string icon, tip;
            public Color color = Color.white;
            public Action click;
            public Action<int> change;
            public Func<bool> isOn;
            public Func<float> fill;
            public Func<string> value;
            public bool big;
        }

        readonly List<Item> items = new List<Item>();
        bool settings, controls, upgrades, characters;
        DDCharacterPreview characterPreview;
        int selected, clickedFrame = -1;

        // Controls page: index of the action that waits for a new key, -1 when nothing waits.
        int waiting = -1;
        public static bool Rebinding { get; private set; }
        DDState previous;
        Page page;
        Vector2 lastPointer;

        // Colours of the whole interface.
        static readonly Color Panel = new Color(0.04f, 0.07f, 0.11f, 0.86f);
        static readonly Color PanelLight = new Color(0.10f, 0.16f, 0.23f, 0.92f);
        static readonly Color Orange = new Color(1.00f, 0.55f, 0.16f, 1f);
        static readonly Color Cyan = new Color(0.25f, 0.88f, 0.95f, 1f);
        static readonly Color Mint = new Color(0.30f, 0.95f, 0.58f, 1f);
        static readonly Color Danger = new Color(1.00f, 0.25f, 0.30f, 1f);
        static readonly Color Grey = new Color(0.62f, 0.68f, 0.75f, 1f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.25f);
        static readonly Color[] MedalColors = { new Color(0.55f, 0.60f, 0.66f), new Color(0.80f, 0.50f, 0.25f), new Color(0.82f, 0.86f, 0.92f), new Color(1f, 0.80f, 0.20f) };
        static readonly Color[] DifficultyColors = { new Color(0.30f, 0.95f, 0.58f), new Color(1.00f, 0.70f, 0.20f), new Color(1.00f, 0.30f, 0.30f) };
        static readonly Color[] MapColors = { new Color(1f, 0.62f, 0.30f), new Color(0.85f, 0.42f, 0.18f), new Color(0.35f, 0.75f, 1f), new Color(0.75f, 0.40f, 1f) };

        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        Texture2D shade;

        // Smooth dark gradient from left to right, made once.
        Texture2D Shade()
        {
            if (shade != null) return shade;
            shade = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
                shade.SetPixel(x, 0, new Color(0.01f, 0.02f, 0.05f, Mathf.Lerp(0.80f, 0.35f, x / 255f)));
            shade.Apply();
            return shade;
        }
        GUIStyle textStyle;

        // ---------------- Update: build buttons and read keyboard / gamepad ----------------

        void Update()
        {
            if (run == null || run.campaign == null) return;
            if (previous != run.State) { CloseSubPages(); previous = run.State; }
            page = CurrentPage();
            if (page != Page.Controls) waiting = -1;
            BuildItems();
            Rebinding = waiting >= 0;
            if (Rebinding) { CatchKey(); return; }

            bool showCourier = page == Page.Courier || page == Page.Title;
            if (showCourier && characterPreview == null) characterPreview = gameObject.AddComponent<DDCharacterPreview>();
            if (characterPreview != null) characterPreview.Show(showCourier);
            OrbitMenuCamera();

            if (items.Count == 0) return;
            bool vertical = page == Page.Settings;
            selected = Mathf.Clamp(selected, 0, items.Count - 1);
            Item item = items[selected];

            if (run.Frame.menuDown || (!vertical && run.Frame.menuRight)) selected = (selected + 1) % items.Count;
            else if (run.Frame.menuUp || (!vertical && run.Frame.menuLeft)) selected = (selected + items.Count - 1) % items.Count;
            else if (vertical && run.Frame.menuLeft && item.change != null) item.change(-1);
            else if (vertical && run.Frame.menuRight && item.change != null) item.change(1);

            if (run.Frame.confirm) Press(items[selected]);
            if (run.Frame.back)
            {
                if (page == Page.Maps) run.SetMenu(false);
                else if (page != Page.Title) CloseSubPages();
            }
        }

        void CloseSubPages() { settings = controls = upgrades = characters = false; selected = 0; }

        Page CurrentPage()
        {
            if (run.Briefing) return Page.Briefing;
            bool menuVisible = run.menuOnly || run.Paused || run.State == DDState.Delivered || run.State == DDState.Failed;
            if (!menuVisible) return Page.None;
            if (characters) return Page.Courier;
            if (settings) return Page.Settings;
            if (upgrades) return Page.Upgrades;
            if (controls) return Page.Controls;
            if (run.menuOnly) return run.State == DDState.Maps ? Page.Maps : Page.Title;
            if (run.Paused) return Page.Pause;
            return Page.Results;
        }

        // The city slowly turns behind the main menu.
        bool orbitReady;
        Vector3 orbitPivot;
        void OrbitMenuCamera()
        {
            if (!run.menuOnly || view == null) return;
            if (!orbitReady)
            {
                orbitReady = true;
                orbitPivot = view.transform.position + view.transform.forward * 45f;
                orbitPivot.y = view.transform.position.y - 10f;
            }
            view.transform.RotateAround(orbitPivot, Vector3.up, 4f * Time.unscaledDeltaTime);
        }

        Item Tile(string icon, string tip, Action click)
        {
            Item item = new Item { kind = Kind.Tile, icon = icon, tip = tip, click = click };
            items.Add(item);
            return item;
        }

        void Toggle(string icon, string tip, Func<bool> isOn, Action flip)
        {
            items.Add(new Item { kind = Kind.Toggle, icon = icon, tip = tip, isOn = isOn, click = flip, change = d => flip() });
        }

        void Slider(string icon, string tip, Func<float> fill, Func<string> value, Action<int> change)
        {
            items.Add(new Item { kind = Kind.Slider, icon = icon, tip = tip, fill = fill, value = value, change = change, click = () => change(1) });
        }

        void Choice(string icon, string tip, Func<string> value, Action<int> change)
        {
            items.Add(new Item { kind = Kind.Choice, icon = icon, tip = tip, value = value, change = change, click = () => change(1) });
        }

        void BackTile(Action action) { Tile("back", "Back", action); }

        void BuildItems()
        {
            items.Clear();
            switch (page)
            {
                case Page.Title:
                    Item play = Tile("play", "Play / " + run.campaign.maps[0].title, () => run.LoadMap(0));
                    play.big = true; play.color = Orange;
                    Tile("difficulty", DDSettings.Difficulty.ToString(), () => CycleDifficulty(1));
                    Tile("map", "Maps", () => run.SetMenu(true));
                    Tile("upgrade", "Upgrades", () => { upgrades = true; selected = 0; });
                    Tile("courier", "Courier", () => { characters = true; selected = DDSettings.Character; });
                    Tile("settings", "Settings", () => { settings = true; selected = 0; });
                    Tile("controls", "Controls", () => { controls = true; selected = 0; });
                    Tile("quit", "Quit", Quit).color = Danger;
                    break;

                case Page.Maps:
                    for (int i = 0; i < run.campaign.maps.Length; i++)
                    {
                        int index = i;
                        items.Add(new Item { kind = Kind.Card, tip = run.campaign.maps[i].title, click = () => run.LoadMap(index) });
                    }
                    Tile("difficulty", DDSettings.Difficulty.ToString(), () => CycleDifficulty(1));
                    BackTile(() => run.SetMenu(false));
                    break;

                case Page.Upgrades:
                    for (int i = 0; i < 4; i++)
                    {
                        DDUpgradeType type = (DDUpgradeType)i;
                        items.Add(new Item { kind = Kind.Card, icon = UpgradeIcon(type), tip = ShortUpgradeName(type), click = () => Buy(type) });
                    }
                    BackTile(() => { upgrades = false; selected = 0; });
                    break;

                case Page.Courier:
                    for (int i = 0; i < DDCharacters.Count; i++)
                    {
                        int index = i;
                        items.Add(new Item { kind = Kind.Card, icon = "courier", tip = DDCharacters.Names[i], click = () => DDSettings.Character = index });
                    }
                    BackTile(() => { characters = false; selected = 0; });
                    break;

                case Page.Settings:
                    Choice("camera", "Camera", () => DDSettings.ThirdPerson ? "3rd person" : "1st person", d => DDSettings.ThirdPerson = !DDSettings.ThirdPerson);
                    Slider("distance", "Camera distance", () => Mathf.InverseLerp(2.5f, 8f, DDSettings.CameraDistance), () => DDSettings.CameraDistance.ToString("F1") + " m", d => DDSettings.CameraDistance += d * 0.4f);
                    Slider("mouse", "Mouse sensitivity", () => Mathf.InverseLerp(0.02f, 0.6f, DDSettings.Sensitivity), () => DDSettings.Sensitivity.ToString("F2"), d => DDSettings.Sensitivity += d * 0.01f);
                    Slider("smooth", "Mouse smoothing", () => DDSettings.MouseSmoothing, () => Mathf.RoundToInt(DDSettings.MouseSmoothing * 100f) + "%", d => DDSettings.MouseSmoothing += d * 0.05f);
                    Toggle("invert", "Invert Y", () => DDSettings.Invert, () => DDSettings.Invert = !DDSettings.Invert);
                    Slider("fov", "Field of view", () => Mathf.InverseLerp(65f, 110f, DDSettings.Fov), () => DDSettings.Fov.ToString("F0"), d => DDSettings.Fov += d * 5f);
                    Slider("volume", "Volume", () => DDSettings.Volume, () => Mathf.RoundToInt(DDSettings.Volume * 100f) + "%", d => DDSettings.Volume += d * 0.05f);
                    Choice("quality", "Graphics", () => DDSettings.QualityName, DDSettings.ChangeQuality);
                    Choice("resolution", "Resolution", () => DDSettings.ResolutionName, d => DDSettings.ResolutionIndex += d);
                    Toggle("fullscreen", "Fullscreen", () => DDSettings.Fullscreen, () => DDSettings.Fullscreen = !DDSettings.Fullscreen);
                    Toggle("fx", "Screen effects", () => DDSettings.Effects, () => DDSettings.Effects = !DDSettings.Effects);
                    Toggle("bob", "Camera bob", () => DDSettings.Bob, () => DDSettings.Bob = !DDSettings.Bob);
                    Toggle("beacon", "Goal beacon", () => DDSettings.HighVisuals, () => DDSettings.HighVisuals = !DDSettings.HighVisuals);
                    Toggle("info", "Briefing at start", () => DDSettings.Briefing, () => DDSettings.Briefing = !DDSettings.Briefing);
                    Toggle("courier", "Ghost of best run", () => DDSettings.Ghost, () => DDSettings.Ghost = !DDSettings.Ghost);
                    BackTile(() => { settings = false; selected = 0; });
                    break;

                case Page.Controls:
                    // Seven actions whose key can be changed, then Reset and Back.
                    for (int i = 0; i < 7; i++)
                    {
                        int action = i;
                        Tile(BindIcons[i], "Change key", () => waiting = action);
                    }
                    Tile("retry", "Reset keys", CPBindings.ResetAll);
                    BackTile(() => { controls = false; selected = 0; });
                    break;

                case Page.Briefing:
                    Item start = Tile("play", "Start", run.CloseBriefing);
                    start.big = true; start.color = Orange;
                    Tile("eye", DDSettings.Briefing ? "Show at every start: on" : "Show at every start: off", () => DDSettings.Briefing = !DDSettings.Briefing);
                    break;

                case Page.Pause:
                    Tile("play", "Resume", () => run.Pause(false)).color = Orange;
                    Tile("retry", "Retry", () => run.ResetRun(true));
                    Tile("camera", DDSettings.ThirdPerson ? "3rd person" : "1st person", () => run.motor.view.ToggleMode());
                    Tile("courier", "Courier", () => { characters = true; selected = DDSettings.Character; });
                    Tile("settings", "Settings", () => { settings = true; selected = 0; });
                    Tile("controls", "Controls", () => { controls = true; selected = 0; });
                    Tile("map", "Maps", () => run.ToMenu(true));
                    Tile("home", "Main menu", () => run.ToMenu(false));
                    break;

                case Page.Results:
                    Tile("retry", "Retry", () => run.ResetRun(true)).color = run.State == DDState.Failed ? Orange : Color.white;
                    bool lastMap = run.mapIndex >= run.campaign.maps.Length - 1;
                    if (lastMap) Tile("map", "Maps", () => run.ToMenu(true));
                    else Tile("next", "Next map", () => run.LoadMap(run.mapIndex + 1)).color = run.State == DDState.Delivered ? Orange : Color.white;
                    Tile("upgrade", "Upgrades", () => { upgrades = true; selected = 0; });
                    Tile("home", "Main menu", () => run.ToMenu(false));
                    break;
            }
        }

        void Buy(DDUpgradeType type)
        {
            if (DDProgression.TryBuyUpgrade(type))
            {
                CPAudio.Play(CPSfx.Checkpoint, 0.55f);
                if (!run.menuOnly) run.RefillAll();
            }
            else CPAudio.Play(CPSfx.Fail, 0.35f);
        }

        static string UpgradeIcon(DDUpgradeType type)
        {
            if (type == DDUpgradeType.SpeedBoots) return "boots";
            if (type == DDUpgradeType.DashCapacitor) return "dashcap";
            if (type == DDUpgradeType.ParcelArmor) return "armor";
            return "aero";
        }

        // "Turbo Boots (+6% speed / lv)" -> "Turbo Boots"
        static string ShortUpgradeName(DDUpgradeType type)
        {
            string name = DDProgression.UpgradeName(type);
            int bracket = name.IndexOf(" (");
            return bracket > 0 ? name.Substring(0, bracket) : name;
        }

        static string UpgradeEffect(DDUpgradeType type)
        {
            if (type == DDUpgradeType.SpeedBoots) return "+6% speed";
            if (type == DDUpgradeType.DashCapacitor) return "faster dash";
            if (type == DDUpgradeType.ParcelArmor) return "-12% damage";
            return "+8% boost";
        }

        static void CycleDifficulty(int delta) { DDSettings.Difficulty = (DDDifficulty)(((int)DDSettings.Difficulty + delta + 3) % 3); }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Press(Item item) { CPAudio.Play(CPSfx.Click, 0.35f); if (item.click != null) item.click(); }

        // ---------------- Small drawing helpers ----------------

        Texture2D IconTexture(string name)
        {
            Texture2D texture;
            if (!icons.TryGetValue(name, out texture))
            {
                texture = Resources.Load<Texture2D>("DDIcons/" + name);
                icons[name] = texture;
            }
            return texture;
        }

        void Icon(Rect rect, string name, Color color)
        {
            Texture2D texture = IconTexture(name);
            if (texture != null) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true, 0f, color, 0f, 0f);
        }

        void Box(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
        }

        void Outline(Rect rect, Color color, float width, float radius)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, width, radius);
        }

        void Text(Rect rect, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            if (textStyle == null) textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, clipping = TextClipping.Overflow };
            textStyle.fontSize = size;
            textStyle.alignment = anchor;
            textStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            textStyle.normal.textColor = color;
            GUI.Label(rect, text, textStyle);
        }

        float TextWidth(string text, int size)
        {
            if (textStyle == null) textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, clipping = TextClipping.Overflow };
            textStyle.fontSize = size;
            textStyle.fontStyle = FontStyle.Bold;
            return textStyle.CalcSize(new GUIContent(text)).x;
        }

        // A keyboard key: small rounded frame with a letter.
        void Key(Rect rect, string key)
        {
            Box(rect, new Color(1f, 1f, 1f, 0.12f), 5f);
            Outline(rect, new Color(1f, 1f, 1f, 0.55f), 1.5f, 5f);
            Text(rect, key, Mathf.RoundToInt(Mathf.Min(rect.height * 0.55f, 16f)), Color.white, TextAnchor.MiddleCenter, true);
        }

        float KeyWidth(string key, float height) { return Mathf.Max(height, TextWidth(key, Mathf.RoundToInt(Mathf.Min(height * 0.55f, 16f))) + 14f); }

        void Pips(float x, float y, int count, int filled, float size, float gap, Color on)
        {
            for (int i = 0; i < count; i++)
                Box(new Rect(x + i * (size + gap), y, size, size), i < filled ? on : Dim, size / 2f);
        }

        // Handles mouse hover and click for one menu item. Returns true if it is highlighted.
        bool Interact(int index, Rect rect, Vector2 pointer)
        {
            bool hover = rect.Contains(pointer);
            if (hover && (pointer - lastPointer).sqrMagnitude > 0.5f) selected = index;
            if (Event.current.type == EventType.Repaint && hover && run.Frame.menuClick && clickedFrame != Time.frameCount)
            {
                clickedFrame = Time.frameCount;
                selected = index;
                Item item = items[index];
                if (item.change != null && item.kind != Kind.Toggle) item.change(pointer.x < rect.xMax - 150f ? -1 : 1);
                else Press(item);
            }
            return index == selected;
        }

        // ---------------- OnGUI ----------------

        void OnGUI()
        {
            if (run == null || run.campaign == null) return;
            Matrix4x4 saved = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0f) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            Vector2 pointer = new Vector2(run.Frame.pointer.x / scale, (Screen.height - run.Frame.pointer.y) / scale);

            if (!run.menuOnly) DrawHud(w, h, scale);
            if (page != Page.None) DrawPage(w, h, pointer);

            if (Event.current.type == EventType.Repaint) lastPointer = pointer;
            GUI.matrix = saved;
        }

        // ---------------- Menu pages ----------------

        void DrawPage(float w, float h, Vector2 pointer)
        {
            // Dark gradient: stronger on the left where the buttons are.
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Shade(), ScaleMode.StretchToFill, true);

            switch (page)
            {
                case Page.Title: DrawTitle(w, h, pointer); break;
                case Page.Maps: DrawMaps(w, h, pointer); break;
                case Page.Upgrades: DrawUpgrades(w, h, pointer); break;
                case Page.Courier: DrawCourier(w, h, pointer); break;
                case Page.Settings: DrawSettings(w, h, pointer); break;
                case Page.Controls: DrawControls(w, h, pointer); break;
                case Page.Pause: DrawPause(w, h, pointer); break;
                case Page.Results: DrawResults(w, h, pointer); break;
                case Page.Briefing: DrawBriefing(w, h, pointer); break;
            }
        }

        // Square button with an icon. Name of the button is shown only as a tooltip.
        void DrawTile(int index, Rect rect, Vector2 pointer)
        {
            Item item = items[index];
            bool active = Interact(index, rect, pointer);
            Rect r = active ? new Rect(rect.x, rect.y - 4f, rect.width, rect.height) : rect;
            bool filled = item.big;
            Box(r, filled ? Orange : active ? PanelLight : Panel, 14f);
            if (active) Outline(r, filled ? Color.white : item.color == Color.white ? Cyan : item.color, 2.5f, 14f);
            float iconSize = r.width * 0.46f;
            Color iconColor = filled ? Color.white : item.color;
            Icon(new Rect(r.center.x - iconSize / 2f, r.center.y - iconSize / 2f, iconSize, iconSize), item.icon, iconColor);

            if (item.icon == "difficulty")
            {
                int level = (int)DDSettings.Difficulty;
                Pips(r.center.x - 23f, r.yMax - 18f, 3, level + 1, 10f, 8f, DifficultyColors[level]);
            }
            if (item.icon == "eye")
                Box(new Rect(r.center.x - 5f, r.yMax - 16f, 10f, 10f), DDSettings.Briefing ? Mint : Dim, 5f);
            if (item.icon == "upgrade" && CanBuyAnything())
                Box(new Rect(r.xMax - 18f, r.y + 8f, 10f, 10f), Orange, 5f);
            if (active) Tooltip(r, item.tip);
        }

        void Tooltip(Rect under, string tip)
        {
            float width = TextWidth(tip, 16) + 24f;
            Rect box = new Rect(under.center.x - width / 2f, under.yMax + 12f, width, 30f);
            Box(box, new Color(0f, 0f, 0f, 0.7f), 8f);
            Text(box, tip, 16, Color.white, TextAnchor.MiddleCenter, true);
        }

        void DrawTileRow(int from, int to, float x, float y, float size, float gap, Vector2 pointer)
        {
            for (int i = from; i < to; i++)
            {
                float s = items[i].big ? size * 1.3f : size;
                DrawTile(i, new Rect(x, y - (s - size), s, s), pointer);
                x += s + gap;
            }
        }

        float RowWidth(int from, int to, float size, float gap)
        {
            float width = 0f;
            for (int i = from; i < to; i++) width += (items[i].big ? size * 1.3f : size) + gap;
            return width - gap;
        }

        bool CanBuyAnything()
        {
            for (int i = 0; i < 4; i++)
            {
                DDUpgradeType type = (DDUpgradeType)i;
                if (DDProgression.GetLevel(type) < DDProgression.MaxUpgradeLevel && DDProgression.Credits >= DDProgression.GetCost(type)) return true;
            }
            return false;
        }

        void DrawLogo(float x, float y)
        {
            Text(new Rect(x + 3f, y + 3f, 700f, 64f), "DELIVERY DASH", 58, new Color(0f, 0f, 0f, 0.55f), TextAnchor.UpperLeft, true);
            Text(new Rect(x, y, 700f, 64f), "DELIVERY DASH", 58, Color.white, TextAnchor.UpperLeft, true);
            Box(new Rect(x + 3f, y + 72f, 46f, 4f), Orange, 2f);
            Text(new Rect(x + 60f, y + 62f, 300f, 26f), "A L M A T Y", 20, Orange, TextAnchor.MiddleLeft, true);
        }

        // Rank and credits in the top right corner.
        void DrawProfile(float w)
        {
            Rect chip = new Rect(w - 60f - 250f, 48f, 250f, 54f);
            Box(chip, Panel, 12f);
            Icon(new Rect(chip.x + 14f, chip.y + 13f, 28f, 28f), "rank", Orange);
            Text(new Rect(chip.x + 48f, chip.y, 70f, chip.height), DDProgression.Rank.ToString(), 24, Color.white, TextAnchor.MiddleLeft, true);
            Icon(new Rect(chip.x + 120f, chip.y + 13f, 28f, 28f), "credits", new Color(1f, 0.82f, 0.3f));
            Text(new Rect(chip.x + 154f, chip.y, 90f, chip.height), DDProgression.Credits.ToString(), 24, Color.white, TextAnchor.MiddleLeft, true);
            Box(new Rect(chip.x + 12f, chip.yMax - 6f, chip.width - 24f, 3f), Dim, 1.5f);
            Box(new Rect(chip.x + 12f, chip.yMax - 6f, (chip.width - 24f) * DDProgression.XpIntoRank / 250f, 3f), Orange, 1.5f);
        }

        void DrawCourierPreview(Rect rect)
        {
            Box(rect, new Color(0f, 0f, 0f, 0.25f), 18f);
            if (characterPreview != null && characterPreview.Image != null)
                GUI.DrawTexture(rect, characterPreview.Image, ScaleMode.ScaleToFit, true);
            Color jacket = DDCharacters.Jacket(DDSettings.Character);
            Box(new Rect(rect.center.x - 40f, rect.yMax - 8f, 80f, 4f), jacket, 2f);
        }

        void DrawTitle(float w, float h, Vector2 pointer)
        {
            DrawLogo(60f, 48f);
            DrawProfile(w);
            DrawCourierPreview(new Rect(w - 60f - 360f, 130f, 360f, 360f));
            DrawTileRow(0, items.Count, 60f, h - 190f, 92f, 16f, pointer);
        }

        void DrawBackAndTitle(float x, float y, int backIndex, string icon, Vector2 pointer)
        {
            Item back = items[backIndex];
            bool active = Interact(backIndex, new Rect(x, y, 56f, 56f), pointer);
            Box(new Rect(x, y, 56f, 56f), active ? PanelLight : Panel, 12f);
            if (active) Outline(new Rect(x, y, 56f, 56f), Cyan, 2f, 12f);
            Icon(new Rect(x + 14f, y + 14f, 28f, 28f), back.icon, Color.white);
            Icon(new Rect(x + 76f, y + 10f, 36f, 36f), icon, Orange);
        }

        void DrawMaps(float w, float h, Vector2 pointer)
        {
            int count = run.campaign.maps.Length;
            DrawBackAndTitle(60f, 48f, count + 1, "map", pointer);

            // Difficulty selector in the top right corner.
            DrawTile(count, new Rect(w - 60f - 80f, 40f, 80f, 80f), pointer);

            float gap = 20f;
            float cardW = (w - 120f - gap * (count - 1)) / count;
            float cardH = Mathf.Min(360f, h - 300f);
            float top = h / 2f - cardH / 2f + 20f;
            DDDifficulty difficulty = DDSettings.Difficulty;
            for (int i = 0; i < count; i++)
            {
                DDMapInfo map = run.campaign.maps[i];
                Rect card = new Rect(60f + i * (cardW + gap), top, cardW, cardH);
                bool active = Interact(i, card, pointer);
                if (active) card.y -= 8f;
                Color color = MapColors[i % MapColors.Length];
                Box(card, active ? PanelLight : Panel, 16f);
                Color band = Color.Lerp(color, Color.black, 0.15f);
                Box(new Rect(card.x, card.y, card.width, 110f), band, 16f);
                Box(new Rect(card.x, card.y + 90f, card.width, 20f), band, 0f);
                Text(new Rect(card.x + 18f, card.y + 10f, 120f, 90f), (i + 1).ToString(), 64, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleLeft, true);
                if (active) Outline(card, Orange, 3f, 16f);

                Text(new Rect(card.x + 18f, card.y + 122f, card.width - 36f, 30f), map.title, 21, Color.white, TextAnchor.MiddleLeft, true);
                Text(new Rect(card.x + 18f, card.y + 150f, card.width - 36f, 22f), map.district, 14, Grey);

                float best = DDRecords.Time(map.id, difficulty);
                int medal = best < 0 ? 0 : DDRecords.Medal(map.id, difficulty);
                Icon(new Rect(card.x + 18f, card.y + 192f, 30f, 30f), "medal", best < 0 ? Dim : MedalColors[medal]);
                Text(new Rect(card.x + 58f, card.y + 190f, card.width - 70f, 34f), best < 0 ? "-" : best.ToString("F1") + " s", 22, best < 0 ? Grey : Color.white, TextAnchor.MiddleLeft, true);

                DDTargets targets = map.targets[(int)difficulty];
                Icon(new Rect(card.x + 18f, card.y + 238f, 26f, 26f), "timer", MedalColors[3]);
                Text(new Rect(card.x + 58f, card.y + 236f, card.width - 70f, 30f), targets.gold.ToString("F0") + " s", 18, MedalColors[3]);

                if (active)
                {
                    Rect playButton = new Rect(card.xMax - 64f, card.yMax - 64f, 46f, 46f);
                    Box(playButton, Orange, 23f);
                    Icon(new Rect(playButton.x + 13f, playButton.y + 12f, 22f, 22f), "play", Color.white);
                }
            }
        }

        void DrawUpgrades(float w, float h, Vector2 pointer)
        {
            DrawBackAndTitle(60f, 48f, 4, "upgrade", pointer);
            DrawProfile(w);

            float gap = 20f;
            float cardW = Mathf.Min(250f, (w - 120f - gap * 3f) / 4f);
            float cardH = 330f;
            float left = w / 2f - (cardW * 4f + gap * 3f) / 2f;
            float top = h / 2f - cardH / 2f + 20f;
            Color[] colors = { Cyan, Orange, Mint, new Color(0.7f, 0.6f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                DDUpgradeType type = (DDUpgradeType)i;
                int level = DDProgression.GetLevel(type);
                bool max = level >= DDProgression.MaxUpgradeLevel;
                int cost = DDProgression.GetCost(type);
                bool afford = !max && DDProgression.Credits >= cost;

                Rect card = new Rect(left + i * (cardW + gap), top, cardW, cardH);
                bool active = Interact(i, card, pointer);
                if (active) card.y -= 8f;
                Box(card, active ? PanelLight : Panel, 16f);
                if (active) Outline(card, colors[i], 3f, 16f);

                Icon(new Rect(card.center.x - 40f, card.y + 30f, 80f, 80f), items[i].icon, colors[i]);
                Text(new Rect(card.x + 12f, card.y + 128f, card.width - 24f, 28f), items[i].tip, 19, Color.white, TextAnchor.MiddleCenter, true);
                Text(new Rect(card.x + 12f, card.y + 156f, card.width - 24f, 22f), UpgradeEffect(type), 15, Grey, TextAnchor.MiddleCenter);
                Pips(card.center.x - 41f, card.y + 196f, DDProgression.MaxUpgradeLevel, level, 22f, 8f, colors[i]);

                Rect buy = new Rect(card.x + 22f, card.yMax - 72f, card.width - 44f, 48f);
                Box(buy, max ? new Color(1f, 1f, 1f, 0.08f) : afford ? Orange : new Color(1f, 1f, 1f, 0.08f), 12f);
                if (max)
                {
                    Icon(new Rect(buy.center.x - 14f, buy.y + 10f, 28f, 28f), "check", Mint);
                }
                else
                {
                    Icon(new Rect(buy.center.x - 46f, buy.y + 11f, 26f, 26f), "credits", afford ? Color.white : new Color(1f, 0.82f, 0.3f));
                    Text(new Rect(buy.center.x - 14f, buy.y, 80f, buy.height), cost.ToString(), 22, afford ? Color.white : Danger, TextAnchor.MiddleLeft, true);
                }
            }
        }

        void DrawCourier(float w, float h, Vector2 pointer)
        {
            DrawBackAndTitle(60f, 48f, DDCharacters.Count, "courier", pointer);
            DrawCourierPreview(new Rect(w - 60f - 420f, 110f, 420f, 460f));

            float size = 112f, gap = 18f;
            float top = h / 2f - 90f;
            for (int i = 0; i < DDCharacters.Count; i++)
            {
                Rect rect = new Rect(60f + i * (size + gap), top, size, size);
                bool active = Interact(i, rect, pointer);
                bool chosen = DDSettings.Character == i;
                Color jacket = DDCharacters.Jacket(i);
                Box(rect, active ? PanelLight : Panel, 16f);
                Box(new Rect(rect.center.x - 34f, rect.center.y - 34f, 68f, 68f), jacket, 34f);
                Icon(new Rect(rect.center.x - 22f, rect.center.y - 22f, 44f, 44f), "courier", Color.white);
                if (active) Outline(rect, Cyan, 2.5f, 16f);
                if (chosen)
                {
                    Box(new Rect(rect.xMax - 30f, rect.y + 6f, 24f, 24f), Mint, 12f);
                    Icon(new Rect(rect.xMax - 26f, rect.y + 10f, 16f, 16f), "check", Color.black);
                }
            }

            int shown = Mathf.Clamp(selected, 0, DDCharacters.Count - 1);
            float textW = DDCharacters.Count * (size + gap) - gap;
            Text(new Rect(60f, top + size + 24f, textW, 32f), DDCharacters.Names[shown], 24, Color.white, TextAnchor.MiddleLeft, true);
            Text(new Rect(60f, top + size + 58f, textW, 60f), DDCharacters.Descriptions[shown], 15, Grey, TextAnchor.UpperLeft);
        }

        void DrawSettings(float w, float h, Vector2 pointer)
        {
            int back = items.Count - 1;
            DrawBackAndTitle(60f, 48f, back, "settings", pointer);

            float rowH = Mathf.Min(42f, (h - 150f) / back);
            float panelW = Mathf.Min(760f, w - 120f);
            Rect panel = new Rect(w / 2f - panelW / 2f, 118f, panelW, rowH * back + 16f);
            Box(panel, Panel, 16f);

            for (int i = 0; i < back; i++)
            {
                Item item = items[i];
                Rect row = new Rect(panel.x + 8f, panel.y + 8f + i * rowH, panel.width - 16f, rowH - 4f);
                bool active = Interact(i, row, pointer);
                if (active) Box(row, PanelLight, 10f);
                if (active) Box(new Rect(row.x, row.y + 6f, 3f, row.height - 12f), Orange, 1.5f);
                Icon(new Rect(row.x + 16f, row.center.y - 11f, 22f, 22f), item.icon, active ? Orange : Grey);
                Text(new Rect(row.x + 52f, row.y, 300f, row.height), item.tip, 16, active ? Color.white : Grey);

                Rect control = new Rect(row.xMax - 300f, row.y, 284f, row.height);
                if (item.kind == Kind.Toggle)
                {
                    bool on = item.isOn();
                    Rect track = new Rect(control.xMax - 56f, control.center.y - 13f, 52f, 26f);
                    Box(track, on ? Mint : new Color(1f, 1f, 1f, 0.15f), 13f);
                    Box(new Rect(on ? track.xMax - 23f : track.x + 3f, track.y + 3f, 20f, 20f), Color.white, 10f);
                }
                else if (item.kind == Kind.Slider)
                {
                    Rect bar = new Rect(control.x + 10f, control.center.y - 3f, 190f, 6f);
                    float fill = Mathf.Clamp01(item.fill());
                    Box(bar, new Color(1f, 1f, 1f, 0.15f), 3f);
                    Box(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Orange, 3f);
                    Box(new Rect(bar.x + bar.width * fill - 8f, bar.center.y - 8f, 16f, 16f), Color.white, 8f);
                    Text(new Rect(bar.xMax + 14f, control.y, 70f, control.height), item.value(), 15, Color.white, TextAnchor.MiddleRight, true);
                }
                else
                {
                    Icon(new Rect(control.x + 40f, control.center.y - 10f, 20f, 20f), "left", active ? Color.white : Dim);
                    Text(new Rect(control.x + 64f, control.y, 176f, control.height), item.value(), 15, Color.white, TextAnchor.MiddleCenter, true);
                    Icon(new Rect(control.xMax - 24f, control.center.y - 10f, 20f, 20f), "right", active ? Color.white : Dim);
                }
            }
        }

        static readonly string[] BindIcons = { "airjump", "boots", "dash", "boost", "parcel", "camera", "retry" };

        void DrawControls(float w, float h, Vector2 pointer)
        {
            DrawBackAndTitle(60f, 48f, items.Count - 1, "controls", pointer);
            float colW = 420f;
            float left = w / 2f - colW - 20f, right = w / 2f + 20f;
            float top = 140f, step = 52f;
            Box(new Rect(left - 24f, top - 24f, colW * 2f + 88f, step * 6f + 36f), Panel, 16f);

            // Rows with an index can be clicked: the next pressed key becomes the new key of this action.
            ControlRow(left, top + step * 0, "move", new[] { "W", "A", "S", "D" }, "LS", -1, pointer);
            ControlRow(left, top + step * 1, "mouse", new[] { "Mouse" }, "RS", -1, pointer);
            ControlRow(left, top + step * 2, "boots", new[] { Bound(CPAction.Sprint) }, "LB", (int)CPAction.Sprint, pointer);
            ControlRow(left, top + step * 3, "airjump", new[] { Bound(CPAction.Jump), "x2" }, "A", (int)CPAction.Jump, pointer);
            ControlRow(left, top + step * 4, "dash", new[] { Bound(CPAction.Dash), "RMB" }, "RB", (int)CPAction.Dash, pointer);
            ControlRow(left, top + step * 5, "boost", new[] { Bound(CPAction.Boost) }, "Y", (int)CPAction.Boost, pointer);

            ControlRow(right, top + step * 0, "parcel", new[] { Bound(CPAction.Interact) }, "X", (int)CPAction.Interact, pointer);
            ControlRow(right, top + step * 1, "camera", new[] { Bound(CPAction.Camera) }, "R3", (int)CPAction.Camera, pointer);
            ControlRow(right, top + step * 2, "zoom", new[] { "Wheel" }, "", -1, pointer);
            ControlRow(right, top + step * 3, "retry", new[] { Bound(CPAction.Retry) }, "Select", (int)CPAction.Retry, pointer);
            ControlRow(right, top + step * 4, "pause", new[] { "Esc" }, "Start", -1, pointer);
            ControlRow(right, top + step * 5, "safe", new[] { "auto" }, "", -1, pointer);

            DrawTileRow(7, 8, w / 2f - 32f, top + step * 6f + 34f, 64f, 0f, pointer);
            string hint = waiting >= 0 ? "Press a new key   ·   Esc = cancel" : "Click an action to change its key   ·   gamepad works too";
            Text(new Rect(0f, h - 54f, w, 24f), hint, 15, waiting >= 0 ? Orange : Grey, TextAnchor.MiddleCenter);
        }

        string Bound(CPAction action)
        {
            if (waiting == (int)action) return Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f ? "..." : " ";
            return CPBindings.Label(action);
        }

        // Waits for one key on the keyboard and gives it to the chosen action.
        void CatchKey()
        {
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || keyboard.escapeKey.wasPressedThisFrame) { waiting = -1; return; }
            foreach (UnityEngine.InputSystem.Controls.KeyControl key in keyboard.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame || !CPBindings.CanUse(key.keyCode)) continue;
                CPBindings.Set((CPAction)waiting, key.keyCode);
                CPAudio.Play(CPSfx.Checkpoint, 0.45f);
                waiting = -1;
                return;
            }
#else
            waiting = -1;
#endif
        }

        // One line of the controls page: action icon, keyboard keys, gamepad buttons.
        void ControlRow(float x, float y, string icon, string[] keys, string pad, int index, Vector2 pointer)
        {
            bool active = false;
            if (index >= 0)
            {
                Rect row = new Rect(x - 12f, y - 7f, 396f, 48f);
                active = Interact(index, row, pointer) || waiting == index;
                if (active) Box(row, PanelLight, 10f);
            }
            Icon(new Rect(x, y + 4f, 28f, 28f), icon, active ? Color.white : Orange);
            float kx = x + 50f;
            for (int i = 0; i < keys.Length; i++)
            {
                float kw = KeyWidth(keys[i], 34f);
                Rect keyRect = new Rect(kx, y, kw, 34f);
                Key(keyRect, keys[i]);
                if (i == 0 && index >= 0 && waiting == index) Outline(keyRect, Orange, 2f, 5f);
                kx += kw + 6f;
            }
            if (!string.IsNullOrEmpty(pad))
            {
                float pw = KeyWidth(pad, 30f);
                Rect padRect = new Rect(x + 360f - pw, y + 2f, pw, 30f);
                Box(padRect, new Color(1f, 1f, 1f, 0.08f), 15f);
                Outline(padRect, Cyan, 1.5f, 15f);
                Text(padRect, pad, 13, Cyan, TextAnchor.MiddleCenter, true);
            }
        }

        // ---------------- Briefing: what to do on this map, shown before the run ----------------

        static readonly string[] MapTips =
        {
            "First roofs have training signs. Try every move there.",
            "Conveyors push you back: jump from step to step.",
            "Tall towers and wide gaps: keep Boost (F) for the long jumps.",
            "Night: follow the orange marker and the neon edges."
        };

        void DrawBriefing(float w, float h, Vector2 pointer)
        {
            float cx = w / 2f;
            Text(new Rect(0f, 26f, w, 44f), run.Map.title.ToUpper(), 34, Color.white, TextAnchor.MiddleCenter, true);
            int level = (int)run.Difficulty;
            Pips(cx - 23f, 74f, 3, level + 1, 10f, 8f, DifficultyColors[level]);
            Text(new Rect(0f, 88f, w, 24f), MapTips[Mathf.Clamp(run.mapIndex, 0, MapTips.Length - 1)], 16, Grey, TextAnchor.MiddleCenter);

            // Three steps of a delivery.
            float cardW = 300f, cardH = 150f, gap = 24f;
            float x = cx - (cardW * 3f + gap * 2f) / 2f, y = 124f;
            BriefStep(new Rect(x, y, cardW, cardH), 1, "parcel", "Take the parcel", "Stand at the depot", CPBindings.Label(CPAction.Interact));
            BriefStep(new Rect(x + cardW + gap, y, cardW, cardH), 2, "checkpoint", "Pass every checkpoint", "Follow the orange marker", "");
            BriefStep(new Rect(x + (cardW + gap) * 2f, y, cardW, cardH), 3, "deliver", "Deliver before time is up", "At the marked door", CPBindings.Label(CPAction.Interact));

            // Dangers and how to pass them.
            float dy = y + cardH + 22f;
            Rect danger = new Rect(cx - 474f, dy, 948f, 118f);
            Box(danger, Panel, 16f);
            Icon(new Rect(danger.x + 18f, danger.y + 14f, 24f, 24f), "parcel", Danger);
            Text(new Rect(danger.x + 50f, danger.y + 10f, 860f, 32f), "Every hit breaks the parcel. At 0% you go back to the last checkpoint.", 16, Color.white, TextAnchor.MiddleLeft, true);
            string[] names = { "Laser", "Cannon", "Maze", "Spinner", "Crusher", "Drone", "Wind" };
            string[] hints = { "jump it", "wait / jump", "find the gap", "jump it", "wait", "step aside", "hold on" };
            float slot = (danger.width - 36f) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                Rect r = new Rect(danger.x + 18f + i * slot, danger.y + 48f, slot, 60f);
                HazardGlyph(new Rect(r.x + 6f, r.y + 6f, 40f, 40f), i);
                Text(new Rect(r.x + 52f, r.y + 4f, slot - 52f, 22f), names[i], 15, Color.white, TextAnchor.MiddleLeft, true);
                Text(new Rect(r.x + 52f, r.y + 26f, slot - 52f, 22f), hints[i], 13, Grey, TextAnchor.MiddleLeft);
            }

            // Main keys.
            float ky = dy + 118f + 18f;
            Rect keys = new Rect(cx - 474f, ky, 948f, 66f);
            Box(keys, Panel, 16f);
            float kx = keys.x + 20f;
            kx = BriefKey(kx, keys.y + 16f, new[] { "W", "A", "S", "D" }, "move");
            kx = BriefKey(kx, keys.y + 16f, new[] { CPBindings.Label(CPAction.Jump), "x2" }, "airjump");
            kx = BriefKey(kx, keys.y + 16f, new[] { CPBindings.Label(CPAction.Sprint) }, "boots");
            kx = BriefKey(kx, keys.y + 16f, new[] { CPBindings.Label(CPAction.Dash) }, "dash");
            kx = BriefKey(kx, keys.y + 16f, new[] { CPBindings.Label(CPAction.Boost) }, "boost");
            kx = BriefKey(kx, keys.y + 16f, new[] { CPBindings.Label(CPAction.Camera) }, "camera");
            BriefKey(kx, keys.y + 16f, new[] { "Esc" }, "pause");

            float blink = 0.55f + Mathf.PingPong(Time.unscaledTime, 0.45f);
            Text(new Rect(0f, keys.yMax + 12f, w, 22f), "Press " + CPBindings.Label(CPAction.Interact) + ", " + CPBindings.Label(CPAction.Jump) + " or click Start", 15, new Color(1f, 1f, 1f, blink), TextAnchor.MiddleCenter);
            float rowW = RowWidth(0, items.Count, 76f, 14f);
            DrawTileRow(0, items.Count, cx - rowW / 2f, h - 130f, 76f, 14f, pointer);
        }

        void BriefStep(Rect card, int number, string icon, string title, string line, string key)
        {
            Box(card, Panel, 16f);
            Box(new Rect(card.x, card.y, card.width, 4f), Orange, 2f);
            Rect badge = new Rect(card.x + 16f, card.y + 18f, 30f, 30f);
            Box(badge, Orange, 15f);
            Text(badge, number.ToString(), 17, Color.white, TextAnchor.MiddleCenter, true);
            Icon(new Rect(card.center.x - 26f, card.y + 16f, 52f, 52f), icon, Orange);
            if (!string.IsNullOrEmpty(key))
            {
                float kw = KeyWidth(key, 34f);
                Key(new Rect(card.xMax - 18f - kw, card.y + 20f, kw, 34f), key);
            }
            Text(new Rect(card.x, card.y + 78f, card.width, 30f), title, 19, Color.white, TextAnchor.MiddleCenter, true);
            Text(new Rect(card.x, card.y + 108f, card.width, 24f), line, 15, Grey, TextAnchor.MiddleCenter);
        }

        float BriefKey(float x, float y, string[] keys, string icon)
        {
            Icon(new Rect(x, y + 4f, 26f, 26f), icon, Orange);
            x += 32f;
            foreach (string key in keys)
            {
                float kw = KeyWidth(key, 34f);
                Key(new Rect(x, y, kw, 34f), key);
                x += kw + 5f;
            }
            return x + 22f;
        }

        // Small drawing of every danger, in the same colours as in the game.
        void HazardGlyph(Rect r, int kind)
        {
            Box(r, new Color(1f, 1f, 1f, 0.06f), 8f);
            Color laser = new Color(1f, 0.12f, 0.22f), metal = new Color(0.35f, 0.42f, 0.52f), stripe = new Color(1f, 0.78f, 0.1f);
            float cx = r.center.x, cy = r.center.y;
            switch (kind)
            {
                case 0:
                    Box(new Rect(r.x + 5f, cy - 2f, r.width - 10f, 4f), laser, 2f);
                    Box(new Rect(r.x + 4f, r.y + 8f, 4f, r.height - 12f), metal, 1f);
                    Box(new Rect(r.xMax - 8f, r.y + 8f, 4f, r.height - 12f), metal, 1f);
                    break;
                case 1:
                    Box(new Rect(r.x + 4f, cy - 4f, 12f, 10f), metal, 2f);
                    Box(new Rect(cx + 2f, cy - 7f, 14f, 14f), new Color(1f, 0.45f, 0.08f), 7f);
                    break;
                case 2:
                    Box(new Rect(r.x + 5f, r.y + 8f, 20f, 6f), metal, 1f);
                    Box(new Rect(r.x + 15f, cy - 3f, 20f, 6f), metal, 1f);
                    Box(new Rect(r.x + 5f, r.yMax - 14f, 20f, 6f), metal, 1f);
                    Box(new Rect(r.x + 9f, r.y + 7f, 3f, 3f), stripe, 1f);
                    break;
                case 3:
                    Matrix4x4 m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(Time.unscaledTime * 120f, GUI.matrix.MultiplyPoint3x4(new Vector3(cx, cy, 0f)));
                    Box(new Rect(r.x + 5f, cy - 2f, r.width - 10f, 5f), laser, 2f);
                    GUI.matrix = m;
                    Box(new Rect(cx - 3f, cy - 3f, 6f, 6f), metal, 3f);
                    break;
                case 4:
                    Box(new Rect(r.x + 6f + Mathf.PingPong(Time.unscaledTime * 10f, 10f), r.y + 10f, 18f, r.height - 20f), new Color(0.9f, 0.15f, 0.1f), 2f);
                    break;
                case 5:
                    Box(new Rect(cx - 10f, cy - 5f, 20f, 10f), metal, 5f);
                    Box(new Rect(cx - 15f, cy - 9f, 10f, 3f), stripe, 1f);
                    Box(new Rect(cx + 5f, cy - 9f, 10f, 3f), stripe, 1f);
                    Box(new Rect(cx - 2.5f, cy - 1f, 5f, 5f), Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f ? laser : Dim, 2.5f);
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                        Box(new Rect(r.x + 6f + Mathf.Repeat(Time.unscaledTime * 18f + i * 9f, 24f), r.y + 10f + i * 9f, 10f, 2f), Cyan, 1f);
                    break;
            }
        }

        void DrawPause(float w, float h, Vector2 pointer)
        {
            Icon(new Rect(w / 2f - 30f, h / 2f - 190f, 60f, 60f), "pause", new Color(1f, 1f, 1f, 0.8f));
            Text(new Rect(0f, h / 2f - 120f, w, 30f), run.Map.title, 20, Grey, TextAnchor.MiddleCenter, true);
            float rowW = RowWidth(0, items.Count, 84f, 14f);
            DrawTileRow(0, items.Count, w / 2f - rowW / 2f, h / 2f - 20f, 84f, 14f, pointer);
        }

        void DrawResults(float w, float h, Vector2 pointer)
        {
            bool delivered = run.State == DDState.Delivered;
            Rect card = new Rect(w / 2f - 300f, h / 2f - 260f, 600f, 300f);
            Box(card, Panel, 20f);
            Box(new Rect(card.x, card.y, card.width, 5f), delivered ? MedalColors[run.Medal] : Danger, 2f);

            if (delivered)
            {
                Icon(new Rect(card.center.x - 50f, card.y + 26f, 100f, 100f), run.Medal > 0 ? "medal" : "deliver", MedalColors[Mathf.Max(run.Medal, 2)]);
                if (run.NewRecord)
                {
                    Rect badge = new Rect(card.center.x + 50f, card.y + 30f, 40f, 40f);
                    Box(badge, Orange, 20f);
                    Icon(new Rect(badge.x + 9f, badge.y + 9f, 22f, 22f), "rank", Color.white);
                }

                float y = card.y + 150f;
                float colW = card.width / 3f;
                ResultStat(new Rect(card.x, y, colW, 60f), "timer", run.Elapsed.ToString("F2") + " s", Color.white);
                ResultStat(new Rect(card.x + colW, y, colW, 60f), "parcel", Mathf.CeilToInt(run.Integrity) + "%", run.Integrity > 50f ? Cyan : Orange);
                ResultStat(new Rect(card.x + colW * 2f, y, colW, 60f), "credits", "+" + run.LastEarnedCredits, new Color(1f, 0.82f, 0.3f));

                // Clean delivery bonus: lit when it was earned.
                Rect clean = new Rect(card.center.x - 80f, card.yMax - 70f, 160f, 40f);
                bool got = run.CleanBonus > 0;
                Box(clean, got ? new Color(Mint.r, Mint.g, Mint.b, 0.2f) : new Color(1f, 1f, 1f, 0.05f), 12f);
                Icon(new Rect(clean.x + 14f, clean.y + 8f, 24f, 24f), "shieldok", got ? Mint : Dim);
                Text(new Rect(clean.x + 46f, clean.y, 100f, clean.height), got ? "+50" : "95%", 18, got ? Mint : Grey, TextAnchor.MiddleLeft, true);
            }
            else
            {
                bool deadline = run.Failure != null && run.Failure.ToLower().Contains("deadline");
                Icon(new Rect(card.center.x - 50f, card.y + 40f, 100f, 100f), deadline ? "deadline" : "fail", Danger);
                Text(new Rect(card.x + 30f, card.y + 170f, card.width - 60f, 60f), run.Failure, 18, Grey, TextAnchor.MiddleCenter);
            }

            float rowW = RowWidth(0, items.Count, 84f, 14f);
            DrawTileRow(0, items.Count, w / 2f - rowW / 2f, card.yMax + 36f, 84f, 14f, pointer);
        }

        void ResultStat(Rect rect, string icon, string value, Color color)
        {
            Icon(new Rect(rect.center.x - 14f, rect.y, 28f, 28f), icon, color);
            Text(new Rect(rect.x, rect.y + 30f, rect.width, 30f), value, 24, Color.white, TextAnchor.MiddleCenter, true);
        }

        // ---------------- In-game HUD ----------------

        void DrawHud(float w, float h, float scale)
        {
            if (DDSettings.Effects)
            {
                float hitAge = Time.unscaledTime - run.LastHitTime;
                if (hitAge < 0.35f) Box(new Rect(0f, 0f, w, h), new Color(1f, 0.1f, 0.15f, (1f - hitAge / 0.35f) * 0.25f), 0f);
                float dashAge = Time.unscaledTime - run.LastDashTime;
                if (dashAge < 0.22f) Box(new Rect(0f, 0f, w, h), new Color(0.15f, 0.9f, 1f, (1f - dashAge / 0.22f) * 0.08f), 0f);
            }
            if (page != Page.None) return;

            DrawParcel();
            DrawClock(w);
            DrawAbilities(w, h);
            DrawGoal(w, h, scale);
            DrawCrosshair(w, h);
            DrawToast(w);
            DrawCountdown(w, h);
        }

        // Top left: parcel health and checkpoints.
        void DrawParcel()
        {
            Rect chip = new Rect(24f, 22f, 300f, 84f);
            Box(chip, Panel, 14f);
            Color hp = run.Integrity > 50f ? Cyan : run.Integrity > 25f ? Orange : Danger;
            Icon(new Rect(chip.x + 14f, chip.y + 10f, 28f, 28f), "parcel", hp);
            Rect bar = new Rect(chip.x + 54f, chip.y + 20f, 170f, 8f);
            Box(bar, Dim, 4f);
            Box(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(run.Integrity / 100f), bar.height), hp, 4f);
            Text(new Rect(bar.xMax + 10f, chip.y + 8f, 60f, 32f), Mathf.CeilToInt(run.Integrity) + "%", 18, Color.white, TextAnchor.MiddleLeft, true);

            Icon(new Rect(chip.x + 14f, chip.y + 48f, 26f, 26f), "checkpoint", Mint);
            int count = run.checkpoints.Length;
            for (int i = 0; i < count; i++)
            {
                Rect pip = new Rect(chip.x + 54f + i * 30f, chip.y + 55f, 22f, 12f);
                Box(pip, i < run.Reached ? Mint : Dim, 6f);
            }
        }

        // Top right: run time, time left and next medal target.
        void DrawClock(float w)
        {
            Rect chip = new Rect(w - 24f - 250f, 22f, 250f, 84f);
            Box(chip, Panel, 14f);
            Icon(new Rect(chip.x + 14f, chip.y + 12f, 28f, 28f), "timer", Color.white);
            Text(new Rect(chip.x + 50f, chip.y + 4f, chip.width - 64f, 42f), run.Elapsed.ToString("F2"), 32, Color.white, TextAnchor.MiddleRight, true);

            if (run.Targets.deadline > 0f)
            {
                float left = Mathf.Max(0f, run.Targets.deadline - run.Elapsed);
                bool hurry = left < 15f;
                Color c = hurry ? Color.Lerp(Danger, Color.white, Mathf.PingPong(Time.unscaledTime * 3f, 1f) * 0.4f) : Grey;
                Icon(new Rect(chip.x + 14f, chip.y + 50f, 22f, 22f), "deadline", c);
                Text(new Rect(chip.x + 40f, chip.y + 46f, 80f, 30f), left.ToString("F0"), 18, c, TextAnchor.MiddleLeft, true);
            }

            int medal = run.Elapsed <= run.Targets.gold ? 3 : run.Elapsed <= run.Targets.silver ? 2 : run.Elapsed <= run.Targets.bronze ? 1 : 0;
            if (medal > 0)
            {
                float target = medal == 3 ? run.Targets.gold : medal == 2 ? run.Targets.silver : run.Targets.bronze;
                Icon(new Rect(chip.x + 130f, chip.y + 50f, 22f, 22f), "medal", MedalColors[medal]);
                Text(new Rect(chip.x + 156f, chip.y + 46f, 80f, 30f), (target - run.Elapsed).ToString("F0"), 18, MedalColors[medal], TextAnchor.MiddleLeft, true);
            }

            // Split time on the last checkpoint, shown for 3 seconds.
            if (run.HasSplitDelta && Time.unscaledTime - run.LastCheckpointTime < 3f)
            {
                bool faster = run.LastSplitDelta < 0f;
                Rect split = new Rect(chip.xMax - 110f, chip.yMax + 8f, 110f, 30f);
                Box(split, Panel, 10f);
                Icon(new Rect(split.x + 10f, split.y + 6f, 18f, 18f), "checkpoint", faster ? Mint : Danger);
                Text(new Rect(split.x + 32f, split.y, 72f, split.height), (faster ? "" : "+") + run.LastSplitDelta.ToString("F2"), 16, faster ? Mint : Danger, TextAnchor.MiddleRight, true);
            }
        }

        // Bottom centre: ability slots with their keys and charges.
        void DrawAbilities(float w, float h)
        {
            bool airJump = run.motor != null && run.motor.AirJumpReady;
            float size = 64f, gap = 12f;
            float x = w / 2f - (size * 4f + gap * 3f) / 2f;
            float y = h - size - 34f;
            AbilitySlot(new Rect(x, y, size, size), "dash", CPBindings.Label(CPAction.Dash), run.Dash, run.MaxDash, Orange);
            AbilitySlot(new Rect(x + (size + gap), y, size, size), "boost", CPBindings.Label(CPAction.Boost), run.Boost, run.MaxBoost, Cyan);
            AbilitySlot(new Rect(x + (size + gap) * 2f, y, size, size), "safe", "", run.Safe, run.MaxSafe, Mint);
            AbilitySlot(new Rect(x + (size + gap) * 3f, y, size, size), "airjump", CPBindings.Label(CPAction.Jump), airJump ? 1 : 0, 1, Color.white);

            // Prompt for E near the depot or the delivery point.
            bool atPickup = run.State == DDState.Ready && run.Near(run.pickup);
            bool atDelivery = run.State == DDState.Running && run.Near(run.delivery);
            if (atPickup || atDelivery)
            {
                Rect prompt = new Rect(w / 2f - 56f, y - 76f, 112f, 54f);
                Box(prompt, Panel, 14f);
                Outline(prompt, Orange, 2f, 14f);
                Key(new Rect(prompt.x + 12f, prompt.y + 10f, KeyWidth(CPBindings.Label(CPAction.Interact), 34f), 34f), CPBindings.Label(CPAction.Interact));
                Icon(new Rect(prompt.x + 60f, prompt.y + 11f, 32f, 32f), atPickup ? "parcel" : "deliver", Orange);
            }
        }

        void AbilitySlot(Rect rect, string icon, string key, int current, int max, Color color)
        {
            bool ready = current > 0;
            Box(rect, Panel, 14f);
            if (ready) Outline(rect, new Color(color.r, color.g, color.b, 0.6f), 2f, 14f);
            Icon(new Rect(rect.center.x - 18f, rect.center.y - 18f, 36f, 36f), icon, ready ? color : Dim);
            if (!string.IsNullOrEmpty(key))
            {
                float kw = KeyWidth(key, 20f);
                Key(new Rect(rect.center.x - kw / 2f, rect.y - 12f, kw, 20f), key);
            }
            float pip = 8f, gap = 4f;
            float total = max * pip + (max - 1) * gap;
            Pips(rect.center.x - total / 2f, rect.yMax + 6f, max, current, pip, gap, color);
        }

        // Marker on the next goal. When it is off screen an arrow on the edge shows the way.
        void DrawGoal(float w, float h, float scale)
        {
            if (run.Goal == null || view == null || run.motor == null) return;
            Vector3 screen = view.WorldToScreenPoint(run.GoalPoint);
            float x = screen.x / scale, y = (Screen.height - screen.y) / scale;
            bool behind = screen.z <= 0f;
            if (behind) { x = w - x; y = h - y; }

            string icon = run.State == DDState.Ready ? "parcel" : run.Reached < run.checkpoints.Length ? "checkpoint" : "deliver";
            int distance = Mathf.CeilToInt(Vector3.Distance(run.motor.transform.position, run.GoalPoint));
            Rect safe = new Rect(60f, 130f, w - 120f, h - 260f);

            if (!behind && safe.Contains(new Vector2(x, y)))
            {
                Box(new Rect(x - 20f, y - 20f, 40f, 40f), new Color(0f, 0f, 0f, 0.45f), 20f);
                Icon(new Rect(x - 12f, y - 12f, 24f, 24f), icon, Orange);
                Text(new Rect(x - 40f, y + 22f, 80f, 20f), distance + " m", 14, Color.white, TextAnchor.MiddleCenter, true);
                return;
            }

            // Arrow on the edge of the safe area, turned towards the goal.
            Vector2 centre = new Vector2(w / 2f, h / 2f);
            Vector2 dir = new Vector2(x, y) - centre;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            float k = Mathf.Min(safe.width / 2f / Mathf.Max(0.01f, Mathf.Abs(dir.x)), safe.height / 2f / Mathf.Max(0.01f, Mathf.Abs(dir.y)));
            Vector2 edge = centre + dir * Mathf.Min(1f, k);
            float angle = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;

            Box(new Rect(edge.x - 24f, edge.y - 24f, 48f, 48f), new Color(0f, 0f, 0f, 0.45f), 24f);
            Matrix4x4 matrix = GUI.matrix;
            // The pivot is in real screen pixels, so it is multiplied by the HUD scale.
            GUIUtility.RotateAroundPivot(angle, new Vector2(edge.x * scale, edge.y * scale));
            Icon(new Rect(edge.x - 14f, edge.y - 14f, 28f, 28f), "arrow", Orange);
            GUI.matrix = matrix;
            Text(new Rect(edge.x - 40f, edge.y + 24f, 80f, 20f), distance + " m", 14, Color.white, TextAnchor.MiddleCenter, true);
        }

        void DrawCrosshair(float w, float h)
        {
            bool canInteract = (run.State == DDState.Ready && run.Near(run.pickup)) || (run.State == DDState.Running && run.Near(run.delivery));
            Color c = canInteract ? Orange : new Color(1f, 1f, 1f, 0.8f);
            Box(new Rect(w / 2f - 3f, h / 2f - 3f, 6f, 6f), c, 3f);
        }

        // Short message: icon, optional key and a few characters.
        void DrawToast(float w)
        {
            if (run.State != DDState.Ready && run.State != DDState.Running) return;
            float age = run.MessageUntil - Time.unscaledTime;
            if (age <= 0f || string.IsNullOrEmpty(run.MessageIcon)) return;
            float alpha = Mathf.Clamp01(age / 0.4f);

            string text = run.Message ?? "";
            float textW = text.Length > 0 ? TextWidth(text, 20) + 10f : 0f;
            float keyW = string.IsNullOrEmpty(run.MessageKey) ? 0f : KeyWidth(run.MessageKey, 30f) + 10f;
            float width = 20f + 32f + 10f + keyW + textW + 10f;
            Rect chip = new Rect(w / 2f - width / 2f, 30f, width, 52f);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            Box(chip, Panel, 14f);
            Color iconColor = run.MessageIcon == "dashoff" || (run.MessageIcon == "parcel" && text.StartsWith("-")) ? Danger : Orange;
            Icon(new Rect(chip.x + 20f, chip.y + 10f, 32f, 32f), run.MessageIcon, iconColor);
            float x = chip.x + 62f;
            if (keyW > 0f) { Key(new Rect(x, chip.y + 11f, keyW - 10f, 30f), run.MessageKey); x += keyW; }
            if (textW > 0f) Text(new Rect(x, chip.y, textW, chip.height), text, 20, Color.white, TextAnchor.MiddleLeft, true);
            GUI.color = old;
        }

        void DrawCountdown(float w, float h)
        {
            if (run.State != DDState.Countdown) return;
            Rect circle = new Rect(w / 2f - 80f, h / 2f - 80f, 160f, 160f);
            Box(circle, Panel, 80f);
            float part = run.Countdown - Mathf.Floor(run.Countdown);
            Outline(circle, new Color(Orange.r, Orange.g, Orange.b, 0.4f + part * 0.6f), 5f, 80f);
            Text(circle, Mathf.CeilToInt(run.Countdown).ToString(), 88, Color.white, TextAnchor.MiddleCenter, true);
        }
    }
}
