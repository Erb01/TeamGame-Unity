using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CourierDash.City
{
    public enum CPRunState { Title, Selection, Ready, Running, Delivered, Failed }
    enum CPPage { Main, Settings, Controls, Records, ConfirmReset }

    [DefaultExecutionOrder(-200)]
    public sealed class CPGame : MonoBehaviour
    {
        public CPMotor motor;
        public CPCamera orbit;
        public CPLevel[] levels;
        public GameObject parcel;
        [Tooltip("Optional: your own main menu scene. Empty or missing = the built-in title menu of this scene.")]
        public string mainMenuScene = "";
        [Tooltip("Z of the cross streets: the HUD shows the walk signal near them.")]
        public float[] crossings = { 70, 150, 230 };
        public CPInputFrame Frame { get; private set; }
        public CPRunState State { get; private set; }
        public bool Paused { get; private set; }
        public bool Carrying { get; private set; }
        public bool CanMove { get { return !Paused && (State == CPRunState.Ready || State == CPRunState.Running); } }
        public bool DashAvailable { get { return CPProgress.DashUnlocked; } }
        public int NextCheckpoint { get; private set; }
        public int Falls { get; private set; }
        public int Hits { get; private set; }
        public float Elapsed { get; private set; }
        public float Condition { get; private set; }
        public float Remaining { get { return Level == null ? 0 : Mathf.Max(0, Level.timeLimit - Elapsed); } }
        public CPLevel Level { get { return levels != null && levels.Length > 0 ? levels[Mathf.Clamp(current, 0, levels.Length - 1)] : null; } }

        int current, selected, score, medal, rating, previewed = -1, lastTick = -1;
        CPPage page;
        Vector3 respawn;
        string notice = "", failReason = "";
        float noticeUntil;
        Vector2 lastMouse;

        // ---------- lifecycle ----------
        public const int CanopyLayer = 1; // TransparentFX: tree crowns block the camera, not the courier

        void Awake()
        {
            Physics.IgnoreLayerCollision(2, CanopyLayer, true);
            if (orbit != null)
            {
                CPAudio audio = orbit.GetComponent<CPAudio>();
                if (audio == null) audio = orbit.gameObject.AddComponent<CPAudio>();
                audio.game = this;
            }
        }

        void Start()
        {
            if (levels == null || levels.Length == 0 || motor == null || orbit == null)
            {
                Debug.LogError("Courier Dash Parkour: build or validate the scene first."); enabled = false; return;
            }
            CPSettings.Apply();
            int requested = CPMenuBridge.RequestedRoute;
            CPMenuBridge.RequestedRoute = -1;
            if (requested >= 0) StartRoute(Mathf.Min(requested, CPProgress.Unlocked - 1), false);
            else if (requested == -2) ShowRoutes();
            else ShowTitle();
        }

        void Update()
        {
            Frame = CPInput.Read();
            if (Paused || !(State == CPRunState.Ready || State == CPRunState.Running)) { MenuInput(); return; }
            if (Frame.pause) { SetPaused(true); return; }
            if (Cursor.lockState != CursorLockMode.Locked) { SetPaused(true); return; }
            if (Frame.retry) { StartRoute(current, true); return; }
            if (State == CPRunState.Running)
            {
                Elapsed = Mathf.Min(Level.timeLimit, Elapsed + Time.deltaTime);
                int second = Mathf.CeilToInt(Remaining);
                if (second <= 10 && second != lastTick && second > 0) { lastTick = second; CPAudio.Play(CPSfx.Tick, 0.5f, second <= 3 ? 1.3f : 1f); }
                if (Remaining <= 0) { Fail("The delivery deadline expired."); return; }
            }
            if (Frame.interact)
            {
                if (State == CPRunState.Ready && Near(Level.pickup)) Collect();
                else if (State == CPRunState.Running && Near(Level.delivery))
                {
                    if (CPRules.CanDeliver(true, Carrying, NextCheckpoint, Level.checkpoints.Length, Remaining)) Finish();
                    else Notice("Pass all three checkpoints before delivery.");
                }
                else Notice("Move closer to the parcel or the customer's door.");
            }
        }

        bool Near(Transform point)
        {
            return point != null && Vector3.Distance(motor.transform.position + Vector3.up * 0.6f, point.position + Vector3.up * 0.6f) <= 2.8f;
        }

        // ---------- run flow ----------
        public void StartRoute(int index, bool autoCollect)
        {
            if (index < 0 || index >= levels.Length || index >= CPProgress.Unlocked) return;
            current = index; Paused = false; State = CPRunState.Ready; selected = 0; page = CPPage.Main;
            Time.timeScale = 1; Carrying = false; Elapsed = 0; Falls = Hits = NextCheckpoint = 0;
            score = medal = rating = 0; Condition = 100; lastTick = -1; failReason = "";
            ActivateLevel(current);
            Level.ResetPlatforms();
            if (Level.startGate != null) Level.startGate.SetActive(true);
            if (parcel != null) parcel.SetActive(false);
            respawn = Level.spawn.position;
            motor.gameObject.SetActive(true);
            Physics.SyncTransforms();
            motor.Teleport(respawn, true);
            Capture(true); Frame = new CPInputFrame();
            CPProgress.Select(current);
            if (autoCollect) Collect();
            else Notice("E: collect the parcel. The timer starts when you pick it up.");
        }

        void ActivateLevel(int index)
        {
            for (int i = 0; i < levels.Length; i++) if (levels[i] != null) levels[i].gameObject.SetActive(i == index);
            previewed = index;
        }

        void Collect()
        {
            if (State != CPRunState.Ready) return;
            Carrying = true; State = CPRunState.Running; Elapsed = 0; Condition = 100;
            if (Level.startGate != null) Level.startGate.SetActive(false);
            if (parcel != null) parcel.SetActive(true);
            CPAudio.Play(CPSfx.Pickup, 0.7f, 1f);
            Notice(DashAvailable ? "Go! Fragile parcel: roll (Ctrl / C) on high drops. Q: dash." : "Go! Fragile parcel: roll (Ctrl / C) on high drops. Finish to unlock dash.");
        }

        public void Checkpoint(int index, Vector3 position)
        {
            if (Paused || State != CPRunState.Running || !motor.Grounded || index != NextCheckpoint || index >= Level.checkpoints.Length) return;
            CPCheckpoint cp = Level.checkpoints[index];
            respawn = cp.RespawnFor(position);
            NextCheckpoint++;
            CPAudio.Play(CPSfx.Checkpoint, 0.6f, 1f);
            Notice("Checkpoint " + NextCheckpoint + " / " + Level.checkpoints.Length + "   " + Elapsed.ToString("F1") + " s");
        }

        public void Fall()
        {
            if (!CanMove) return;
            if (State == CPRunState.Running) Falls++;
            motor.Teleport(State == CPRunState.Ready ? Level.spawn.position : respawn, false);
            CPAudio.Play(CPSfx.Fail, 0.35f, 1.4f);
            if (State == CPRunState.Running && Damage(CPRules.FallDamage, "Fell")) return;
            if (State == CPRunState.Ready) Notice("Back at the depot. Collect the parcel with E.");
        }

        public void ObstacleHit() { Hits++; Damage(CPRules.ObstacleDamage, "Hit an obstacle (sprint into low ones to vault)"); }

        public void HitByVehicle(Vector3 carVelocity, string car = "")
        {
            if (!CanMove || motor.Action == CPMoveAction.Down) return;
            Debug.Log("Courier Dash: hit by " + car + " at " + motor.transform.position + ", car speed " + carVelocity.magnitude.ToString("F1") + " m/s");
            Hits++;
            motor.KnockDown(carVelocity);
            CPAudio.Play(CPSfx.CarHit, 1f, 1f);
            if (State == CPRunState.Running) Damage(CPRules.VehicleDamage, "Hit by a car. Cross on the green walk signal");
            else Notice("Hit by a car. Cross on the green walk signal.");
        }

        /// <summary>Called by the motor when the knock-down is over.</summary>
        public void Recovered()
        {
            if (!CanMove) return;
            motor.Teleport(State == CPRunState.Ready ? Level.spawn.position : respawn, false);
        }

        public void PedestrianBump() { Hits++; Damage(CPRules.PedestrianDamage, "Bumped into a pedestrian"); }

        public void Landed(float impact, bool rolled)
        {
            if (State != CPRunState.Running) return;
            if (rolled) { Notice("Clean roll! The parcel is safe."); return; }
            Damage(CPRules.LandingDamage(impact, motor.hardLandingSpeed), "Hard landing (press Ctrl / C just before touchdown)");
        }

        public void Message(string text) { Notice(text); }

        /// <summary>Returns true when the parcel was destroyed and the run failed.</summary>
        bool Damage(float amount, string reason)
        {
            if (State != CPRunState.Running || amount <= 0) return false;
            Condition = Mathf.Max(0, Condition - amount);
            if (Condition <= 0) { Fail("The parcel was destroyed. Fewer hits, softer landings."); return true; }
            Notice(reason + ": parcel -" + Mathf.RoundToInt(amount) + "%  (" + Mathf.RoundToInt(Condition) + "% left)");
            return false;
        }

        void Finish()
        {
            State = CPRunState.Delivered; Carrying = false;
            if (parcel != null) parcel.SetActive(false);
            medal = CPRules.Medal(Elapsed, Level.timeLimit, Level.goldTime, Level.silverTime, Condition);
            score = CPRules.Score(Remaining, Condition);
            rating = CPRules.Rating(Condition, Remaining, Level.timeLimit);
            CPProgress.Complete(Level, current, levels.Length, Elapsed, score, medal, rating);
            CPAudio.Play(CPSfx.Deliver, 0.8f, 1f);
            selected = 0; Overlay();
        }

        void Fail(string reason)
        {
            failReason = reason; State = CPRunState.Failed; Carrying = false; selected = 0;
            if (parcel != null) parcel.SetActive(false);
            CPAudio.Play(CPSfx.Fail, 0.7f, 1f); Overlay();
        }

        void Overlay() { Time.timeScale = 0; Frame = new CPInputFrame(); Capture(false); }

        public void ShowTitle()
        {
            Paused = false; State = CPRunState.Title; Carrying = false; page = CPPage.Main; selected = 0;
            if (motor != null) motor.gameObject.SetActive(false);
            if (parcel != null) parcel.SetActive(false);
            if (orbit != null) orbit.SaveSettings();
            ActivateLevel(CPProgress.LastRoute);
            Overlay();
        }

        public void ShowRoutes()
        {
            Paused = false; State = CPRunState.Selection; Carrying = false; page = CPPage.Main;
            selected = CPProgress.LastRoute;
            if (motor != null) motor.gameObject.SetActive(false);
            if (parcel != null) parcel.SetActive(false);
            if (orbit != null) orbit.SaveSettings();
            ActivateLevel(selected);
            Overlay();
        }

        public void SetPaused(bool value)
        {
            if (State != CPRunState.Ready && State != CPRunState.Running) return;
            Paused = value; selected = 0; page = CPPage.Main; Frame = new CPInputFrame();
            Time.timeScale = value ? 0 : 1; Capture(!value);
            if (!value) SaveAllSettings();
        }

        public void MainMenu()
        {
            SaveAllSettings();
            if (!string.IsNullOrEmpty(mainMenuScene) && mainMenuScene != SceneManager.GetActiveScene().name && Application.CanStreamedLevelBeLoaded(mainMenuScene))
            { Time.timeScale = 1; Capture(false); SceneManager.LoadScene(mainMenuScene); return; }
            ShowTitle();
        }

        public void Quit()
        {
            SaveAllSettings();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SaveAllSettings() { if (orbit != null) orbit.SaveSettings(); CPSettings.Save(); }
        static void Capture(bool yes) { Cursor.lockState = yes ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !yes; }
        void Notice(string message) { notice = message; noticeUntil = Time.unscaledTime + 3f; }
#if !UNITY_EDITOR
        void OnApplicationFocus(bool focused) { if (!focused && CanMove) SetPaused(true); }
#endif
        void OnDestroy() { Time.timeScale = 1; Capture(false); }

        // ---------- menus ----------
        sealed class MenuItem
        {
            public string label, value;
            public Action activate;
            public Action<int> adjust;
            public bool disabled;
        }
        readonly List<MenuItem> menu = new List<MenuItem>();

        MenuItem Add(string label, Action activate)
        {
            MenuItem item = new MenuItem { label = label, activate = activate }; menu.Add(item); return item;
        }
        void AddValue(string label, string value, Action<int> adjust)
        {
            menu.Add(new MenuItem { label = label, value = value, adjust = adjust, activate = () => adjust(1) });
        }
        void AddToggle(string label, bool value, Action<bool> set)
        {
            AddValue(label, value ? "ON" : "OFF", d => set(!value));
        }

        void BuildMenu()
        {
            menu.Clear();
            if (Paused)
            {
                if (page == CPPage.Settings) { SettingsItems(false); return; }
                Add("Resume", () => SetPaused(false));
                Add("Retry route  (R)", () => StartRoute(current, true));
                Add("Settings", OpenSettings);
                Add("Choose district", ShowRoutes);
                Add("Main menu", MainMenu);
                return;
            }
            switch (State)
            {
                case CPRunState.Title:
                    if (page == CPPage.Main)
                    {
                        Add("Play: " + levels[CPProgress.LastRoute].title, () => StartRoute(CPProgress.LastRoute, false));
                        Add("Choose district", ShowRoutes);
                        Add("Settings", OpenSettings);
                        Add("Controls", () => { page = CPPage.Controls; selected = 0; });
                        Add("Records", () => { page = CPPage.Records; selected = 0; });
                        Add("Quit", Quit);
                    }
                    else if (page == CPPage.Settings) SettingsItems(true);
                    else if (page == CPPage.ConfirmReset)
                    {
                        Add("Yes, erase records and unlocks", () => { CPProgress.ResetAll(levels); page = CPPage.Settings; selected = 0; Notice("Progress erased. Settings were kept."); });
                        Add("Cancel", () => { page = CPPage.Settings; selected = 0; });
                    }
                    else Add("Back", Back);
                    break;
                case CPRunState.Selection:
                    for (int i = 0; i < levels.Length; i++)
                    {
                        int index = i; CPLevel route = levels[i]; bool unlocked = i < CPProgress.Unlocked;
                        float best = CPProgress.BestTime(route.routeId);
                        string line = (i + 1) + ". " + route.title + "   " + route.timeLimit + " s\n";
                        line += !unlocked ? "LOCKED: deliver on the previous route" : best < 0 ? "No delivery yet" : "Best " + best.ToString("F2") + " s  /  " + CPRules.MedalName(CPProgress.BestMedal(route.routeId));
                        MenuItem item = Add(line, () => { if (index < CPProgress.Unlocked) StartRoute(index, false); else Notice("Complete the previous route to unlock this district."); });
                        item.disabled = !unlocked;
                    }
                    Add("Back", ShowTitle);
                    break;
                case CPRunState.Delivered:
                case CPRunState.Failed:
                    Add("Retry  (R)", () => StartRoute(current, true));
                    if (State == CPRunState.Delivered && current + 1 < levels.Length) Add("Next district: " + levels[current + 1].title, () => StartRoute(current + 1, false));
                    else Add("Choose district", ShowRoutes);
                    Add("Main menu", MainMenu);
                    break;
            }
        }

        void SettingsItems(bool fromTitle)
        {
            AddValue("Mouse sensitivity", orbit.sensitivity.ToString("F2"), d => orbit.sensitivity = Mathf.Clamp(Mathf.Round((orbit.sensitivity + d * 0.01f) * 100f) / 100f, 0.04f, 0.3f));
            AddToggle("Invert camera Y", orbit.invertY, v => orbit.invertY = v);
            AddValue("Field of view", Mathf.RoundToInt(orbit.baseFov) + "°", d => orbit.baseFov = Mathf.Clamp(orbit.baseFov + d * 5f, 55f, 95f));
            AddToggle("Wider view at speed", orbit.speedFov, v => orbit.speedFov = v);
            AddToggle("Camera dip on landing", orbit.cameraMotion, v => orbit.cameraMotion = v);
            AddValue("Volume", Mathf.RoundToInt(CPSettings.Volume * 100) + "%", d => CPSettings.Volume = Mathf.Round((CPSettings.Volume + d * 0.1f) * 10f) / 10f);
            string quality = QualitySettings.names.Length > 0 ? QualitySettings.names[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, QualitySettings.names.Length - 1)] : "Default";
            AddValue("Graphics quality", quality, d => CPSettings.Quality = QualitySettings.GetQualityLevel() + d);
            AddToggle("Fullscreen", Screen.fullScreen, v => Screen.fullScreen = v);
            AddToggle("Control hints on screen", CPSettings.Hints, v => CPSettings.Hints = v);
            if (fromTitle) Add("Reset progress...", () => { page = CPPage.ConfirmReset; selected = 1; });
            Add("Back", Back);
        }

        void OpenSettings() { page = CPPage.Settings; selected = 0; }

        void Back()
        {
            if (Paused)
            {
                if (page == CPPage.Settings) { SaveAllSettings(); page = CPPage.Main; selected = 2; }
                else SetPaused(false);
                return;
            }
            switch (State)
            {
                case CPRunState.Title:
                    if (page == CPPage.ConfirmReset) { page = CPPage.Settings; selected = 0; }
                    else if (page != CPPage.Main) { int back = page == CPPage.Settings ? 2 : page == CPPage.Controls ? 3 : 4; SaveAllSettings(); page = CPPage.Main; selected = back; }
                    break;
                case CPRunState.Selection: ShowTitle(); selected = 1; break;
                case CPRunState.Delivered:
                case CPRunState.Failed: ShowRoutes(); break;
            }
        }

        void MenuInput()
        {
            if (Frame.pause || Frame.back) { CPAudio.Play(CPSfx.Click, 0.35f, 0.8f); Back(); return; }
            if (Frame.retry && (Paused || State == CPRunState.Delivered || State == CPRunState.Failed)) { StartRoute(current, true); return; }
            BuildMenu();
            int n = menu.Count;
            if (n == 0) return;
            selected = Mathf.Clamp(selected, 0, n - 1);
            if (Frame.menuDown) { selected = (selected + 1) % n; CPAudio.Play(CPSfx.Click, 0.25f, 1.2f); }
            if (Frame.menuUp) { selected = (selected + n - 1) % n; CPAudio.Play(CPSfx.Click, 0.25f, 1.2f); }
            MenuItem item = menu[selected];
            if (item.adjust != null && (Frame.menuLeft || Frame.menuRight)) { item.adjust(Frame.menuRight ? 1 : -1); CPAudio.Play(CPSfx.Click, 0.35f, 1f); }
            else if (Frame.confirm) Activate(item);
            if (State == CPRunState.Selection && !Paused && selected < levels.Length && selected != previewed) ActivateLevel(selected);
        }

        void Activate(MenuItem item)
        {
            CPAudio.Play(CPSfx.Click, 0.4f, 1f);
            Frame = new CPInputFrame();
            if (item.activate != null) item.activate();
        }

        // ---------- GUI ----------
        GUIStyle titleStyle, hugeStyle, subStyle, textStyle, smallStyle, timeStyle, itemStyle, selectedStyle, lockedStyle, arrowStyle, valueStyle, valueSelectedStyle, promptStyle;
        Texture2D white;
        static readonly Color Navy = new Color(0.035f, 0.055f, 0.09f, 0.92f), Orange = new Color(0.94f, 0.545f, 0.21f, 1f);
        static readonly Color Mint = new Color(0.45f, 0.8f, 0.6f, 1f), Red = new Color(0.92f, 0.32f, 0.27f, 1f), Grey = new Color(0.68f, 0.72f, 0.76f, 1f);

        static Texture2D Tex(Color c)
        {
            Texture2D t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t;
        }
        static GUIStyle Button(int size, Texture2D normal, Texture2D hover, Color text, TextAnchor anchor)
        {
            GUIStyle s = new GUIStyle(GUI.skin.button) { fontSize = size, alignment = anchor, wordWrap = true, fontStyle = FontStyle.Bold };
            s.padding = new RectOffset(20, 20, 6, 6);
            s.normal.background = normal; s.hover.background = hover; s.active.background = hover; s.focused.background = normal;
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = text;
            return s;
        }
        static GUIStyle Label(int size, FontStyle style, Color color, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            GUIStyle s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = style, wordWrap = true, alignment = anchor };
            s.normal.textColor = color; return s;
        }

        void Styles()
        {
            if (titleStyle != null) return;
            white = Tex(Color.white);
            Texture2D item = Tex(new Color(0.11f, 0.16f, 0.23f, 0.96f)), itemHover = Tex(new Color(0.17f, 0.25f, 0.34f, 0.98f));
            Texture2D sel = Tex(Orange), selHover = Tex(new Color(1f, 0.62f, 0.3f, 1f));
            hugeStyle = Label(64, FontStyle.Bold, Color.white);
            titleStyle = Label(28, FontStyle.Bold, Color.white);
            subStyle = Label(24, FontStyle.Bold, Orange);
            textStyle = Label(18, FontStyle.Normal, Color.white);
            smallStyle = Label(15, FontStyle.Normal, Grey);
            timeStyle = Label(42, FontStyle.Bold, Color.white, TextAnchor.UpperRight);
            promptStyle = Label(26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            itemStyle = Button(19, item, itemHover, Color.white, TextAnchor.MiddleLeft);
            selectedStyle = Button(19, sel, selHover, new Color(0.06f, 0.09f, 0.14f, 1f), TextAnchor.MiddleLeft);
            lockedStyle = Button(17, item, itemHover, new Color(0.55f, 0.58f, 0.62f, 1f), TextAnchor.MiddleLeft);
            arrowStyle = Button(22, item, itemHover, Color.white, TextAnchor.MiddleCenter); arrowStyle.padding = new RectOffset(0, 0, 0, 0);
            valueStyle = Label(19, FontStyle.Bold, Orange, TextAnchor.MiddleRight);
            valueSelectedStyle = Label(19, FontStyle.Bold, new Color(0.06f, 0.09f, 0.14f, 1f), TextAnchor.MiddleRight);
        }

        void OnGUI()
        {
            if (levels == null || levels.Length == 0 || Level == null) return;
            Styles(); Matrix4x4 old = GUI.matrix;
            float scale = Mathf.Max(0.2f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            BuildMenu();
            if (State == CPRunState.Title) TitleScreen(w, h);
            else if (State == CPRunState.Selection) RoutesScreen(w, h);
            else
            {
                Hud(w, h, scale);
                if (Paused) PausePanel(w, h);
                else if (State == CPRunState.Delivered || State == CPRunState.Failed) ResultPanel(w, h);
            }
            if (Time.unscaledTime < noticeUntil)
            {
                Rect r = new Rect(w / 2 - 400, h - 205, 800, 46); Fill(r, Navy);
                GUI.Label(new Rect(r.x + 16, r.y + 4, r.width - 32, r.height - 8), notice, Label(16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
            }
            if (Event.current.type == EventType.Repaint) lastMouse = Event.current.mousePosition;
            GUI.matrix = old;
        }

        void Fill(Rect r, Color c) { Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old; }

        void Bar(Rect r, float value01, Color color, string label)
        {
            Fill(r, new Color(1, 1, 1, 0.12f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value01), r.height), color);
            GUI.Label(new Rect(r.x + 8, r.y - 1, r.width - 16, r.height + 2), label, Label(13, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft));
        }

        void DrawMenu(Rect area, float rowHeight, float gap)
        {
            Event e = Event.current;
            bool moved = e.type == EventType.Repaint && (e.mousePosition - lastMouse).sqrMagnitude > 0.5f;
            for (int i = 0; i < menu.Count; i++)
            {
                MenuItem item = menu[i];
                Rect r = new Rect(area.x, area.y + i * (rowHeight + gap), area.width, rowHeight);
                if (moved && r.Contains(e.mousePosition) && selected != i) selected = i;
                bool isSelected = i == selected;
                GUIStyle style = item.disabled ? lockedStyle : isSelected ? selectedStyle : itemStyle;
                Rect main = r;
                if (item.adjust != null)
                {
                    main = new Rect(r.x, r.y, r.width - 2 * (rowHeight + 4), r.height);
                    if (GUI.Button(new Rect(r.xMax - 2 * rowHeight - 4, r.y, rowHeight, rowHeight), "<", arrowStyle)) { selected = i; item.adjust(-1); CPAudio.Play(CPSfx.Click, 0.35f, 1f); }
                    if (GUI.Button(new Rect(r.xMax - rowHeight, r.y, rowHeight, rowHeight), ">", arrowStyle)) { selected = i; item.adjust(1); CPAudio.Play(CPSfx.Click, 0.35f, 1f); }
                }
                if (GUI.Button(main, item.label, style)) { selected = i; Activate(item); }
                if (item.value != null)
                    GUI.Label(new Rect(main.x, main.y, main.width - 18, main.height), item.value, isSelected ? valueSelectedStyle : valueStyle);
            }
        }

        void Header(float x, float y)
        {
            GUI.Label(new Rect(x, y, 520, 76), "COURIER DASH", hugeStyle);
            GUI.Label(new Rect(x + 4, y + 74, 520, 34), "ALMATY CITY", subStyle);
        }

        void TitleScreen(float w, float h)
        {
            Fill(new Rect(0, 0, 600, h), new Color(0.03f, 0.05f, 0.08f, 0.82f));
            Fill(new Rect(600, 0, 6, h), Orange);
            float x = 56;
            if (page == CPPage.Settings || page == CPPage.ConfirmReset)
            {
                GUI.Label(new Rect(x, 40, 500, 40), page == CPPage.Settings ? "SETTINGS" : "RESET PROGRESS", titleStyle);
                if (page == CPPage.ConfirmReset)
                {
                    GUI.Label(new Rect(x, 100, 490, 90), "All best times, medals, ratings, unlocked districts and dash will be erased. Settings stay.", textStyle);
                    DrawMenu(new Rect(x, 200, 490, 0), 50, 10);
                }
                else DrawMenu(new Rect(x, 96, 490, 0), 44, 6);
                Footer(x, h);
                return;
            }
            Header(x, 48);
            if (page == CPPage.Main)
            {
                GUI.Label(new Rect(x, 168, 490, 50), "Pick up the parcel at the depot and get it to the customer's door in one piece.", textStyle);
                DrawMenu(new Rect(x, 240, 490, 0), 52, 10);
                NextCard(w, h);
            }
            else if (page == CPPage.Controls)
            {
                string controls =
                    "WASD / arrows     move (relative to camera)\n" +
                    "Mouse                  look around,  wheel: camera distance\n" +
                    "Shift (hold)         sprint, uses stamina\n" +
                    "Space                 jump, tap = low, hold = high\n" +
                    "Ctrl / C              roll: press right before a hard landing\n" +
                    "E                         pick up parcel / deliver at the door\n" +
                    "Q / right mouse   dash (after the first delivery)\n" +
                    "R                         instant retry,   Esc: pause\n\n" +
                    "Cars stop on red and brake for you only if they can.\nCross on the green walk signal. A hit costs 30% parcel.\n" +
                    "Sprint into a low barrier to vault it. Jump at a ledge\n" +
                    "and keep moving forward to climb up. Hits and hard\n" +
                    "landings damage the parcel and the customer notices.\n" +
                    "Gamepad: sticks, LB sprint, A jump, B roll, X interact,\nRB dash, Start pause.";
                GUI.Label(new Rect(x, 172, 520, 440), controls, Label(16, FontStyle.Normal, Color.white));
                DrawMenu(new Rect(x, h - 130, 490, 0), 50, 10);
            }
            else if (page == CPPage.Records)
            {
                float y = 176;
                for (int i = 0; i < levels.Length; i++)
                {
                    CPLevel r = levels[i]; float best = CPProgress.BestTime(r.routeId);
                    GUI.Label(new Rect(x, y, 500, 30), (i + 1) + ". " + r.title.ToUpperInvariant(), Label(20, FontStyle.Bold, i < CPProgress.Unlocked ? Color.white : Grey));
                    string line = i >= CPProgress.Unlocked ? "Locked" : best < 0 ? "No delivery yet" :
                        "Best " + best.ToString("F2") + " s   " + CPRules.MedalName(CPProgress.BestMedal(r.routeId)) + "   score " + CPProgress.BestScore(r.routeId) + "   rating " + CPProgress.BestRating(r.routeId) + "/5";
                    GUI.Label(new Rect(x, y + 30, 520, 26), line, smallStyle);
                    y += 76;
                }
                GUI.Label(new Rect(x, y + 6, 500, 26), "Deliveries completed: " + CPProgress.Deliveries + "     Dash: " + (DashAvailable ? "unlocked" : "locked"), textStyle);
                DrawMenu(new Rect(x, h - 130, 490, 0), 50, 10);
            }
            Footer(x, h);
        }

        void Footer(float x, float h)
        {
            GUI.Label(new Rect(x, h - 52, 520, 26), "Mouse or arrows + Enter.  Left / Right change values.  Esc: back.", smallStyle);
        }

        void NextCard(float w, float h)
        {
            CPLevel r = levels[CPProgress.LastRoute];
            Rect card = new Rect(w - 440, h - 190, 400, 150); Fill(card, Navy);
            Fill(new Rect(card.x, card.y, 6, card.height), Orange);
            GUI.Label(new Rect(card.x + 24, card.y + 14, 360, 22), "NEXT DELIVERY", Label(14, FontStyle.Bold, Orange));
            GUI.Label(new Rect(card.x + 24, card.y + 36, 360, 34), r.title, titleStyle);
            GUI.Label(new Rect(card.x + 24, card.y + 76, 360, 60), r.description + "\nTime limit " + r.timeLimit + " s,  gold " + r.goldTime + " s", smallStyle);
        }

        void RoutesScreen(float w, float h)
        {
            Fill(new Rect(0, 0, 600, h), new Color(0.03f, 0.05f, 0.08f, 0.82f));
            Fill(new Rect(600, 0, 6, h), Orange);
            float x = 56;
            GUI.Label(new Rect(x, 40, 500, 40), "CHOOSE DISTRICT", titleStyle);
            GUI.Label(new Rect(x, 82, 500, 30), "The city behind the menu is the selected district.", smallStyle);
            DrawMenu(new Rect(x, 130, 490, 0), 78, 12);
            if (selected < levels.Length)
            {
                CPLevel r = levels[selected]; bool unlocked = selected < CPProgress.Unlocked;
                Rect card = new Rect(w - 440, h - 230, 400, 190); Fill(card, Navy);
                Fill(new Rect(card.x, card.y, 6, card.height), unlocked ? Orange : Grey);
                GUI.Label(new Rect(card.x + 24, card.y + 14, 360, 34), r.title, titleStyle);
                GUI.Label(new Rect(card.x + 24, card.y + 54, 360, 50), r.description, textStyle);
                GUI.Label(new Rect(card.x + 24, card.y + 112, 360, 70),
                    "Limit " + r.timeLimit + " s   Gold " + r.goldTime + " s   Silver " + r.silverTime + " s\n" +
                    (r.movingPlatforms != null && r.movingPlatforms.Length > 0 ? "Moving platforms: " + r.movingPlatforms.Length : "No moving platforms") +
                    (unlocked ? "" : "\nLocked"), smallStyle);
            }
            Footer(x, h);
        }

        void PausePanel(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.35f));
            bool settings = page == CPPage.Settings;
            float height = settings ? 620 : 420;
            Rect r = new Rect(w / 2 - 300, h / 2 - height / 2, 600, height); Fill(r, Navy);
            Fill(new Rect(r.x, r.y, r.width, 5), Orange);
            GUI.Label(new Rect(r.x + 36, r.y + 22, 520, 40), settings ? "SETTINGS" : "PAUSED", titleStyle);
            if (!settings) GUI.Label(new Rect(r.x + 36, r.y + 62, 520, 24), Level.title + "   " + Remaining.ToString("F1") + " s left   parcel " + Mathf.RoundToInt(Condition) + "%", smallStyle);
            DrawMenu(new Rect(r.x + 36, r.y + 96, 528, 0), settings ? 42 : 50, settings ? 5 : 10);
            GUI.Label(new Rect(r.x + 36, r.yMax - 34, 528, 24), "Timer and platforms are stopped.  Esc: back.", smallStyle);
        }

        void ResultPanel(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.35f));
            Rect r = new Rect(w / 2 - 380, h / 2 - 270, 760, 540); Fill(r, Navy);
            bool success = State == CPRunState.Delivered;
            Color accent = success ? (medal == 3 ? new Color(1f, 0.8f, 0.25f) : medal == 2 ? new Color(0.8f, 0.85f, 0.9f) : new Color(0.8f, 0.55f, 0.35f)) : Red;
            Fill(new Rect(r.x, r.y, r.width, 6), accent);
            GUI.Label(new Rect(r.x + 36, r.y + 24, 690, 44), success ? "DELIVERED  /  " + CPRules.MedalName(medal) : "DELIVERY FAILED", Label(32, FontStyle.Bold, accent));
            if (success)
            {
                string left = "Time\nScore\nParcel condition\nCustomer rating";
                string right = Elapsed.ToString("F2") + " s\n" + score + "\n" + Mathf.RoundToInt(Condition) + "%\n" + rating + " / 5";
                GUI.Label(new Rect(r.x + 36, r.y + 86, 300, 120), left, textStyle);
                GUI.Label(new Rect(r.x + 240, r.y + 86, 200, 120), right, Label(18, FontStyle.Bold, Color.white));
                string extra = "Falls " + Falls + "\nHits " + Hits + "\nBest " + CPProgress.BestTime(Level.routeId).ToString("F2") + " s";
                GUI.Label(new Rect(r.x + 470, r.y + 86, 250, 120), extra, textStyle);
                string tip = current == 0 && CPProgress.Unlocked >= 2 ? "Dash and Rooftop Express are now available.  Q / right mouse: dash."
                    : Condition < 50 ? "Parcel below 50%: gold is impossible. Roll on drops and vault barriers."
                    : Elapsed > Level.goldTime ? "Gold needs " + Level.goldTime + " s. Rooftops are shorter but the jumps are harder." : "Clean and fast. The customer is happy.";
                GUI.Label(new Rect(r.x + 36, r.y + 214, 690, 50), tip, Label(17, FontStyle.Normal, Orange));
            }
            else
            {
                GUI.Label(new Rect(r.x + 36, r.y + 90, 690, 60), failReason, textStyle);
                GUI.Label(new Rect(r.x + 36, r.y + 150, 690, 60), "Checkpoints " + NextCheckpoint + " / " + Level.checkpoints.Length + "    Falls " + Falls + "    Hits " + Hits + "    Parcel " + Mathf.RoundToInt(Condition) + "%", smallStyle);
            }
            DrawMenu(new Rect(r.x + 36, r.y + 290, 688, 0), 52, 12);
            GUI.Label(new Rect(r.x + 36, r.yMax - 34, 688, 24), "R: new attempt with a fresh parcel.  Esc: districts.", smallStyle);
        }

        void WalkSignal(float w)
        {
            if (motor == null || crossings == null || motor.transform.position.y > 1.5f || Paused) return;
            Vector3 p = motor.transform.position;
            bool near = false;
            foreach (float z in crossings) if (Mathf.Abs(p.z - z) < 13f && Mathf.Abs(p.x) < 18f) near = true;
            if (!near) return;
            int cars = CPTrafficLights.State(1);
            bool walk = cars == 2;
            string text = walk ? "WALK" : "WAIT  " + Mathf.CeilToInt(CPTrafficLights.UntilGreen(0)) + " s";
            Rect r = new Rect(w / 2 - 90, 24, 180, 44);
            Fill(r, walk ? new Color(0.15f, 0.55f, 0.3f, 0.92f) : new Color(0.7f, 0.18f, 0.15f, 0.92f));
            GUI.Label(r, text, Label(22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
        }

        void Hud(float w, float h, float scale)
        {
            // Route and progress.
            Fill(new Rect(20, 20, 470, 92), Navy); Fill(new Rect(20, 20, 5, 92), Orange);
            GUI.Label(new Rect(40, 28, 440, 38), Level.title.ToUpperInvariant(), titleStyle);
            GUI.Label(new Rect(40, 72, 440, 28), "CHECKPOINT " + NextCheckpoint + " / " + Level.checkpoints.Length + "     FALLS " + Falls + "     HITS " + Hits, smallStyle);

            // Timer.
            Fill(new Rect(w - 250, 20, 230, 108), Navy);
            bool hurry = State == CPRunState.Running && Remaining <= 10;
            timeStyle.normal.textColor = hurry && Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f ? Red : Color.white;
            GUI.Label(new Rect(w - 240, 24, 200, 54), Remaining.ToString("F2"), timeStyle);
            string pace = Elapsed <= Level.goldTime ? "Gold pace: " + Level.goldTime + " s" : Elapsed <= Level.silverTime ? "Silver pace: " + Level.silverTime + " s" : "Bronze: deliver in time";
            GUI.Label(new Rect(w - 240, 82, 200, 40), State == CPRunState.Ready ? "Timer starts on pickup" : pace, Label(14, FontStyle.Normal, Grey, TextAnchor.UpperRight));

            // Body and parcel state.
            Rect status = new Rect(20, h - 160, 360, 140); Fill(status, Navy);
            Color staminaColor = motor.Exhausted ? Red : motor.Stamina01 < 0.3f ? Orange : Mint;
            Bar(new Rect(36, h - 146, 328, 22), motor.Stamina01, staminaColor, motor.Exhausted ? "STAMINA  exhausted" : "STAMINA");
            float c01 = Condition / 100f;
            Color parcelColor = c01 > 0.7f ? Mint : c01 > 0.45f ? Orange : Red;
            Bar(new Rect(36, h - 116, 328, 22), State == CPRunState.Ready ? 1 : c01, parcelColor, State == CPRunState.Ready ? "PARCEL  waiting at depot" : "PARCEL  " + Mathf.RoundToInt(Condition) + "%");
            string dash = !DashAvailable ? "DASH locked" : motor.DashCooldownLeft > 0 ? "DASH " + motor.DashCooldownLeft.ToString("F1") + " s" : motor.Stamina < motor.dashStamina ? "DASH needs stamina" : "DASH ready  (Q)";
            GUI.Label(new Rect(36, h - 86, 220, 28), dash, Label(15, FontStyle.Bold, Color.white));
            GUI.Label(new Rect(220, h - 92, 144, 36), Mathf.RoundToInt(motor.Speed * 3.6f) + " km/h", Label(24, FontStyle.Bold, Color.white, TextAnchor.UpperRight));
            string act = motor.Action == CPMoveAction.Vault ? "VAULT" : motor.Action == CPMoveAction.Mantle ? "CLIMB" : motor.Action == CPMoveAction.Roll ? "ROLL" : motor.Action == CPMoveAction.Stagger ? "STUMBLE" : "";
            GUI.Label(new Rect(36, h - 58, 328, 28), act, Label(15, FontStyle.Bold, Orange));

            WalkSignal(w);

            if (CPSettings.Hints)
            {
                Rect hint = new Rect(400, h - 72, w - 420, 52); Fill(hint, new Color(0.035f, 0.055f, 0.09f, 0.7f));
                GUI.Label(new Rect(hint.x + 14, hint.y + 6, hint.width - 28, 44),
                    "WASD move   Shift sprint   Space jump (hold = higher)   Ctrl/C roll on landing   E parcel / door\nSprint into barriers to vault   Jump at ledges to climb   Q dash   R retry   Esc pause (hints off in Settings)", Label(13, FontStyle.Normal, Grey));
            }

            string action = State == CPRunState.Ready ? (Near(Level.pickup) ? "[ E ]  COLLECT PARCEL" : "Go to the orange pedestal") :
                NextCheckpoint == Level.checkpoints.Length && Near(Level.delivery) ? "[ E ]  DELIVER" : "";
            if (action.Length > 0 && !Paused) GUI.Label(new Rect(w / 2 - 260, h - 280, 520, 44), action, promptStyle);

            if (State == CPRunState.Running && !Paused)
            {
                Vector3 goal = Level.delivery.position;
                if (NextCheckpoint < Level.checkpoints.Length)
                {
                    CPCheckpoint cp = Level.checkpoints[NextCheckpoint];
                    goal = cp.RespawnFor(motor.transform.position);
                }
                Camera camera = orbit.GetComponent<Camera>();
                Vector3 screen = camera.WorldToScreenPoint(goal + Vector3.up * 1.4f);
                string goalName = NextCheckpoint < Level.checkpoints.Length ? "CP " + (NextCheckpoint + 1) : "DELIVERY";
                if (screen.z > 0)
                {
                    float x = Mathf.Clamp(screen.x / scale - 60, 24, w - 150);
                    float y = Mathf.Clamp((Screen.height - screen.y) / scale, 140, h - 300);
                    Fill(new Rect(x, y, 120, 46), new Color(0.035f, 0.055f, 0.09f, 0.75f));
                    Fill(new Rect(x, y, 120, 3), Orange);
                    GUI.Label(new Rect(x, y + 3, 120, 44), goalName + "\n" + Mathf.CeilToInt(Vector3.Distance(motor.transform.position, goal)) + " m", Label(15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
                }
                else GUI.Label(new Rect(w / 2 - 160, 140, 320, 32), "Turn around: " + goalName, Label(18, FontStyle.Bold, Orange, TextAnchor.MiddleCenter));
            }
        }
    }
}
