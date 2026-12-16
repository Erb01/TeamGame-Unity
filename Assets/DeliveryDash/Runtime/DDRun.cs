using UnityEngine;
using UnityEngine.SceneManagement;
using CourierDash.City;

namespace DeliveryDash
{
    public enum DDState { Title, Maps, Ready, Countdown, Running, Delivered, Failed }
    [DefaultExecutionOrder(-300)]
    public sealed class DDRun : MonoBehaviour
    {
        public DDCampaign campaign;
        public int mapIndex;
        public bool menuOnly;
        public DDMotor motor;
        public Transform spawn, pickup, delivery;
        public Transform[] checkpoints;
        public GameObject startGate;

        public DDState State { get; private set; }
        public bool Paused { get; private set; }
        public CPInputFrame Frame { get; private set; }
        public float Elapsed { get; private set; }
        public float Integrity { get; private set; }
        public float ObstacleClock { get; private set; }
        public float Countdown { get; private set; }
        public int Falls { get; private set; }
        public int Reached { get; private set; }
        public string SplitMessage { get; private set; }
        public int CleanBonus { get; private set; }
        public bool NewRecord { get; private set; }
        float[] splits;
        string SplitKey(int index) { return "DeliveryDash.v8.Split." + Map.id + "." + Difficulty + "." + index; }
        public int Dash { get; private set; }
        public int Boost { get; private set; }
        public int Safe { get; private set; }
        public int Medal { get; private set; }
        public int LastEarnedCredits { get; private set; }
        public string Failure { get; private set; }
        public bool Carrying { get; private set; }
        public bool RespawnPending { get; private set; }
        public DDDifficulty Difficulty { get; private set; }
        // Short instruction shown when a map is opened. The run waits until it is closed.
        public bool Briefing { get; private set; }

        public float LastHitTime { get; private set; }
        public float LastDashTime { get; private set; }
        public float LastCheckpointTime { get; private set; }

        public int MaxDash { get { return (campaign != null ? campaign.maxDashCharges : 2) + DDProgression.BonusDashCharges; } }
        public int MaxBoost { get { return campaign != null ? campaign.maxBoostCharges : 1; } }
        public int MaxSafe { get { return (campaign != null ? campaign.maxSafeCharges : 1) + DDProgression.BonusSafeCharges; } }

        public DDMapInfo Map { get { return campaign.maps[Mathf.Clamp(mapIndex, 0, campaign.maps.Length - 1)]; } }
        public DDDifficultySettings Profile { get { return campaign.difficulties[(int)Difficulty]; } }
        public DDTargets Targets { get { return Map.targets[(int)Difficulty]; } }
        public bool CanMove { get { return !menuOnly && !Paused && !Briefing && (State == DDState.Ready || State == DDState.Running); } }
        public bool CanLook { get { return CanMove || (!Paused && !Briefing && State == DDState.Countdown); } }
        public string Message { get; private set; }
        public float MessageUntil { get; private set; }
        // Icon name (file in Resources/DDIcons) and optional key shown with the short HUD message.
        public string MessageIcon { get; private set; }
        public string MessageKey { get; private set; }
        // Time difference with the best split on the last checkpoint (minus = faster).
        public float LastSplitDelta { get; private set; }
        public bool HasSplitDelta { get; private set; }
        public Transform Goal { get { return State == DDState.Ready ? pickup : Reached < checkpoints.Length ? checkpoints[Reached] : delivery; } }

        // Where the HUD marker points: the middle of the next checkpoint gate, not its respawn point.
        public Vector3 GoalPoint
        {
            get
            {
                if (State != DDState.Ready && Reached < checkpoints.Length && checkpointGates != null)
                {
                    foreach (DDCheckpoint gate in checkpointGates)
                    {
                        if (gate == null || gate.index != Reached) continue;
                        Collider area = gate.GetComponent<Collider>();
                        if (area != null) return area.bounds.center;
                    }
                }
                return Goal != null ? Goal.position + Vector3.up * 2f : Vector3.zero;
            }
        }

        DDObstacle[] obstacles;
        DDPickup[] pickups;
        DDCheckpoint[] checkpointGates;
        DDHazardDirector hazards;
        float protectedUntil = -100f, respawnDamage;
        string respawnReason;
        int lastCountdown = -1;
        public static bool OpenMapSelection;

        void Awake()
        {
            Time.timeScale = 1f;
            LastHitTime = LastDashTime = LastCheckpointTime = -10f;
            Difficulty = DDSettings.Difficulty;
            obstacles = FindObjectsOfType<DDObstacle>();
            pickups = FindObjectsOfType<DDPickup>();
            checkpointGates = FindObjectsOfType<DDCheckpoint>();
            foreach (var o in obstacles) o.run = this;
            foreach (var p in pickups) p.run = this;
            CPSettings.Apply();
            DDSettings.ApplyScreen();
        }

        void Start()
        {
            if (campaign == null || campaign.maps == null || campaign.maps.Length != 4 || campaign.difficulties.Length != 3)
            { Debug.LogError("Delivery Dash: campaign reference is missing or incomplete."); enabled = false; return; }

            if (menuOnly)
            {
                State = OpenMapSelection ? DDState.Maps : DDState.Title;
                OpenMapSelection = false;
                gameObject.AddComponent<DDMapStyle>().Apply(this);
                DDWorldIcons.Apply();
                Capture(false);
            }
            else
            {
                // Cyan platforms get a lift shaft under them (before the houses are styled).
                gameObject.AddComponent<DDLifts>().Apply(this);

                DDVisualEnhancer enhancer = gameObject.AddComponent<DDVisualEnhancer>();
                enhancer.Apply(this);

                // Own colours and atmosphere for every map, route arrows hidden.
                gameObject.AddComponent<DDMapStyle>().Apply(this);

                hazards = gameObject.AddComponent<DDHazardDirector>();
                hazards.Initialize(this);

                // Long text signs in the scene are replaced by icons.
                DDWorldIcons.Apply();

                // The delivery house gets its own rooftop parcel station.
                gameObject.AddComponent<DDDeliveryStation>().Apply(this);

                ResetRun(false);
                if (DDSettings.Briefing) { Briefing = true; Capture(false); }
                if (motor != null) gameObject.AddComponent<DDGhost>().Init(this);
            }
        }

        public void CloseBriefing()
        {
            if (!Briefing) return;
            Briefing = false;
            Frame = new CPInputFrame();
            Capture(true);
        }

        void Update()
        {
            Frame = CPInput.Read();
            if (menuOnly) { Difficulty = DDSettings.Difficulty; return; }
            // While a new key is being chosen on the Controls page, the run does not react to keys.
            if (DDHud.Rebinding) return;
            if (Briefing)
            {
                if (Frame.interact || Frame.jump || Frame.pause) CloseBriefing();
                return;
            }
            if (Frame.retry) { ResetRun(true); return; }
            if (Frame.pause && (CanLook || Paused)) { Pause(!Paused); return; }
            if (Paused) return;
            if (CanLook && Cursor.lockState != CursorLockMode.Locked) { Pause(true); return; }
            if (RespawnPending)
            {
                if (State == DDState.Running)
                {
                    Elapsed += Time.deltaTime;
                    if (DDRules.Expired(Elapsed, Targets.deadline)) { RespawnPending=false; Fail("Delivery deadline expired"); return; }
                }
                Recover(); return;
            }

            if (State == DDState.Countdown)
            {
                Countdown = Mathf.Max(0f, Countdown - Time.deltaTime);
                int tick = Mathf.CeilToInt(Countdown);
                if (tick != lastCountdown && tick > 0) { lastCountdown = tick; CPAudio.Play(CPSfx.Tick, 0.45f); }
                if (Countdown <= 0f)
                {
                    State = DDState.Running;
                    if (startGate != null) startGate.SetActive(false);
                    Notice("GO!", "checkpoint");
                }
                return;
            }
            if (State == DDState.Running)
            {
                Elapsed += Time.deltaTime;
                ObstacleClock += Time.deltaTime * Profile.obstacleSpeed;
                if (DDRules.Expired(Elapsed, Targets.deadline)) { Fail("Delivery deadline expired"); return; }
            }
            if (Frame.interact)
            {
                if (State == DDState.Ready && Near(pickup)) BeginCountdown();
                else if (State == DDState.Running && Near(delivery))
                {
                    if (DDRules.CanDeliver(true, Carrying, Reached, checkpoints.Length, Integrity, Elapsed, Targets.deadline)) Finish();
                    else Notice(Reached + " / " + checkpoints.Length, "checkpoint");
                }
            }
        }

        public bool Near(Transform point) { return motor != null && point != null && Vector3.Distance(motor.transform.position, point.position) < 3.5f; }

        public void ResetRun(bool autoCollect)
        {
            if (menuOnly) return;
            Time.timeScale = 1f; Paused = false; RespawnPending = false; Failure = ""; Message = "";
            Elapsed = ObstacleClock = 0f; Integrity = 100f; Falls = Reached = 0; Medal = 0; LastEarnedCredits = 0; Carrying = false;
            splits = new float[checkpoints.Length]; SplitMessage = ""; HasSplitDelta = false; CleanBonus = 0; NewRecord = false;
            protectedUntil = -100f; State = DDState.Ready; Frame = new CPInputFrame();
            LastHitTime = LastDashTime = LastCheckpointTime = -10f;
            RefillAll(); ResetWorld();
            if (startGate != null) startGate.SetActive(true);
            Physics.SyncTransforms(); motor.Teleport(spawn.position, spawn.eulerAngles.y); Capture(true);
            if (autoCollect) BeginCountdown(); else Notice("", "parcel", "E");
        }

        void BeginCountdown()
        {
            Carrying = true; State = DDState.Countdown; Countdown = campaign.startCountdown; lastCountdown = -1;
            CPAudio.Play(CPSfx.Pickup, 0.6f);
        }

        void ResetWorld()
        {
            ObstacleClock = 0f;
            foreach (var obstacle in obstacles) if (obstacle != null) obstacle.ResetState();
            foreach (var item in pickups) if (item != null) item.ResetState();
            if (hazards != null) hazards.ResetHazards();
        }

        public void Reach(int index)
        {
            if (!DDRules.CanReachCheckpoint(State==DDState.Running,Paused,motor!=null,index,Reached,checkpoints.Length)) return;
            splits[index] = Elapsed;
            float previous = PlayerPrefs.GetFloat(SplitKey(index), -1f);
            SplitMessage = previous < 0 ? "CP " + (index + 1) + " / " + Elapsed.ToString("F2") + " s"
                : "CP " + (index + 1) + " / " + (Elapsed < previous ? "AHEAD " : "BEHIND +") + (Elapsed - previous).ToString("F2") + " s";
            HasSplitDelta = previous >= 0;
            LastSplitDelta = previous >= 0 ? Elapsed - previous : 0f;
            Reached++; LastCheckpointTime = Time.unscaledTime;
            CPAudio.Play(CPSfx.Checkpoint, 0.55f);
            // Quiet acknowledgement: sound and corner HUD only, never a banner across the route.
        }

        public void RequestRespawn(string reason, float damage)
        {
            if (!CanMove || RespawnPending) return;
            RespawnPending = true; respawnReason = reason; respawnDamage = damage;
        }

        public int RecoveryIndex { get { return DDRules.RecoveryIndex(Reached, checkpoints.Length, Profile.checkpoints); } }

        void Recover()
        {
            RespawnPending = false;
            if (State == DDState.Ready) { motor.Teleport(spawn.position, spawn.eulerAngles.y); return; }
            if (!Profile.checkpoints) { ResetRun(true); Notice("", "retry"); return; }
            Falls++;
            // After a fall or a destroyed parcel the courier starts again with a full parcel (100%).
            Integrity = 100f;
            int recoveryIndex = RecoveryIndex;
            Transform point = recoveryIndex >= 0 ? checkpoints[recoveryIndex] : spawn;
            ResetWorld(); RefillAll(); protectedUntil = Elapsed + campaign.damageProtection;
            Physics.SyncTransforms(); motor.Teleport(point.position, point.eulerAngles.y);
            Notice("", "retry");
        }

        // Safe Landing only protects hard landings (shieldAllowed = true); lasers, balls and walls hit on the first touch.
        public void Damage(float amount, string reason, bool shieldAllowed = false)
        {
            if (State != DDState.Running || Paused || amount <= 0f || Elapsed < protectedUntil) return;
            protectedUntil = Elapsed + campaign.damageProtection;
            if (shieldAllowed && Safe > 0)
            {
                Safe--;
                Notice("", "safe");
                CPAudio.Play(CPSfx.Grab, 0.5f);
                return;
            }
            float finalDamage = amount * Profile.damageMultiplier * DDProgression.DamageTakenMultiplier;
            Integrity = Mathf.Max(0f, Integrity - finalDamage);
            LastHitTime = Time.unscaledTime;
            if (motor != null && motor.view != null) motor.view.Shake(0.75f);
            CPAudio.Play(CPSfx.Hit, 0.6f);
            if (Integrity <= 0f)
            {
                // Parcel destroyed: back to the last checkpoint with a new parcel, the timer keeps running.
                RespawnPending = true;
                respawnReason = "Parcel destroyed: " + reason;
                respawnDamage = 0f;
            }
            else Notice("-" + Mathf.CeilToInt(finalDamage) + "%", "parcel");
        }

        public bool UseDash()
        {
            if (Dash <= 0) { Notice("0", "dashoff"); return false; }
            Dash--; LastDashTime = Time.unscaledTime; return true;
        }

        public bool UseBoost()
        {
            if (Boost <= 0) { Notice("0", "boost"); return false; }
            Boost--; LastDashTime = Time.unscaledTime; return true;
        }

        public void RechargeMobility() { Dash = Mathf.Min(MaxDash, Dash + 1); Boost = MaxBoost; }
        public void RefillAll() { Dash = MaxDash; Boost = MaxBoost; Safe = MaxSafe; }
        public void Refill(int ability)
        {
            if (ability == 0) Dash = MaxDash;
            else if (ability == 1) Boost = MaxBoost;
            else if (ability == 2) Safe = MaxSafe;
            else RefillAll();
        }

        public Vector3 WindAt(Vector3 point)
        {
            Vector3 wind = Vector3.zero;
            if (obstacles == null) return wind;
            for (int i = 0; i < obstacles.Length; i++)
            {
                var o = obstacles[i];
                if (o != null && o.kind == DDObstacleKind.Wind && o.zone != null && o.zone.bounds.Contains(point))
                    wind += o.windForce;
            }
            return Vector3.ClampMagnitude(wind, 22f);
        }

        void Finish()
        {
            State = DDState.Delivered; Carrying = false;
            Medal = DDRules.Medal(Elapsed, Targets.gold, Targets.silver, Targets.bronze);
            NewRecord = DDRules.Better(Elapsed, DDRecords.Time(Map.id, Difficulty));
            if (NewRecord) for (int i = 0; i < splits.Length; i++) PlayerPrefs.SetFloat(SplitKey(i), splits[i]);
            DDRecords.Save(Map.id, Difficulty, Elapsed, Medal, Integrity, Falls);
            LastEarnedCredits = DDProgression.AwardDelivery(Difficulty, Medal, Integrity);
            DDProgression.UnlockAfter(mapIndex);
            CleanBonus = Integrity >= 95f && Falls == 0 ? 50 : 0;
            if (CleanBonus > 0) { DDProgression.Credits += CleanBonus; LastEarnedCredits += CleanBonus; }
            CPAudio.Play(CPSfx.Deliver, 0.7f); Freeze();
        }

        void Fail(string reason) { State = DDState.Failed; Carrying = false; Failure = reason; CPAudio.Play(CPSfx.Fail, 0.6f); Freeze(); }
        void Freeze() { Time.timeScale = 0f; Frame = new CPInputFrame(); Capture(false); }
        public void Pause(bool value) { Paused = value; Time.timeScale = value ? 0f : 1f; Frame = new CPInputFrame(); Capture(!value); DDSettings.Save(); }

        public void LoadMap(int index)
        {
            if (index < 0 || index >= campaign.maps.Length) { ToMenu(true); return; }
            LoadScene(campaign.maps[index].sceneName);
        }

        public void ToMenu(bool selection) { OpenMapSelection = selection; LoadScene(campaign.menuScene); }

        void LoadScene(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            { Notice("Scene missing from build list. Run Tools > Delivery Dash > 1 - Configure campaign scenes."); return; }
            DDSettings.Save(); Time.timeScale = 1f; Capture(false); SceneManager.LoadScene(scene);
        }

        public void SetMenu(bool maps) { State = maps ? DDState.Maps : DDState.Title; }
        public void Notice(string text, string icon = "info", string key = null)
        {
            Message = text; MessageIcon = icon; MessageKey = key;
            MessageUntil = Time.unscaledTime + 2.5f;
        }
        static void Capture(bool value) { Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !value; }
        void OnApplicationFocus(bool focus) { if (!focus && CanLook) Pause(true); }
        void OnApplicationPause(bool pause) { if (pause && CanLook) Pause(true); }
        void OnDestroy() { Time.timeScale = 1f; Capture(false); }
    }
}
