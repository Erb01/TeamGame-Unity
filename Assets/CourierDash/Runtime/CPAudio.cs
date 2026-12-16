using UnityEngine;

namespace CourierDash.City
{
    public enum CPSfx { Step, Jump, Land, HardLand, Roll, Vault, Grab, Dash, Hit, Pickup, Checkpoint, Deliver, Fail, Click, Tick, Horn, Bump, CarHit }

    /// <summary>
    /// All sounds are synthesised in code when the scene starts, so the package needs no audio files.
    /// Lives on the main camera next to the AudioListener. CPGame adds it automatically if it is missing.
    /// </summary>
    public sealed class CPAudio : MonoBehaviour
    {
        public CPGame game;
        // Optional adapter for the scene-based first-person campaign. Legacy CPGame still takes priority.
        public float externalSpeed;
        public bool externalRunning, externalPaused;
        [Range(0, 1)] public float effectsVolume = 0.9f, windVolume = 0.45f, cityVolume = 0.22f;

        static CPAudio instance;
        AudioClip[] clips;
        AudioSource[] voices;
        AudioSource wind, city;
        int nextVoice, rate;
        System.Random random = new System.Random(1847);

        void Awake()
        {
            instance = this;
            rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
            rate = Mathf.Clamp(rate, 22050, 48000);
            clips = new AudioClip[System.Enum.GetValues(typeof(CPSfx)).Length];
            clips[(int)CPSfx.Step] = Make("Step", 0.07f, (t, n) => Lp(n, 0.25f) * Env(t, 0.002f, 55f) * 0.8f + Mathf.Sin(t * 2 * Mathf.PI * 95f) * Env(t, 0.002f, 60f) * 0.35f);
            clips[(int)CPSfx.Jump] = Make("Jump", 0.2f, (t, n) => Hp(Lp(n, 0.08f + t * 1.2f)) * Env(t, 0.03f, 14f) * 0.9f);
            clips[(int)CPSfx.Land] = Make("Land", 0.25f, (t, n) => Mathf.Sin(2 * Mathf.PI * (75f - t * 120f) * t) * Env(t, 0.002f, 16f) * 0.8f + Lp(n, 0.2f) * Env(t, 0.002f, 35f) * 0.6f);
            clips[(int)CPSfx.HardLand] = Make("HardLand", 0.45f, (t, n) => Mathf.Sin(2 * Mathf.PI * (60f - t * 60f) * t) * Env(t, 0.002f, 9f) + Lp(n, 0.3f) * Env(t, 0.002f, 18f) * 0.8f);
            clips[(int)CPSfx.Roll] = Make("Roll", 0.5f, (t, n) => Lp(n, 0.12f) * Env(t, 0.02f, 6f) * (0.6f + 0.4f * Mathf.Sin(t * 40f)) * 0.9f);
            clips[(int)CPSfx.Vault] = Make("Vault", 0.3f, (t, n) => (Lp(n, 0.3f) * Env(t, 0.001f, 60f) + Hp(Lp(n, 0.1f)) * Env(t, 0.06f, 12f) * 0.7f) * 0.9f);
            clips[(int)CPSfx.Grab] = Make("Grab", 0.2f, (t, n) => Lp(n, 0.4f) * Env(t, 0.001f, 70f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 140f * t) * Env(t, 0.001f, 40f) * 0.3f);
            clips[(int)CPSfx.Dash] = Make("Dash", 0.35f, (t, n) => Hp(Lp(n, 0.05f + t * 1.6f)) * Env(t, 0.01f, 9f) * 1.1f);
            clips[(int)CPSfx.Hit] = Make("Hit", 0.4f, (t, n) => (Mathf.Sin(2 * Mathf.PI * 320f * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 517f * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 811f * t)) * Env(t, 0.001f, 12f) * 0.35f + Lp(n, 0.25f) * Env(t, 0.001f, 30f) * 0.7f);
            clips[(int)CPSfx.Pickup] = Make("Pickup", 0.32f, (t, n) => Tone(t, t < 0.12f ? 660f : 990f, t < 0.12f ? t : t - 0.12f, 0.005f, 12f) * 0.5f);
            clips[(int)CPSfx.Checkpoint] = Make("Checkpoint", 0.45f, (t, n) => Arp(t, new[] { 523.25f, 659.25f, 783.99f }, 0.09f) * 0.45f);
            clips[(int)CPSfx.Deliver] = Make("Deliver", 1.1f, (t, n) => Arp(t, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f) * 0.45f);
            clips[(int)CPSfx.Fail] = Make("Fail", 0.8f, (t, n) => Arp(t, new[] { 392f, 329.63f, 261.63f }, 0.16f, true) * 0.45f);
            clips[(int)CPSfx.Click] = Make("Click", 0.04f, (t, n) => Mathf.Sin(2 * Mathf.PI * 1250f * t) * Env(t, 0.001f, 120f) * 0.5f);
            clips[(int)CPSfx.Tick] = Make("Tick", 0.08f, (t, n) => Mathf.Sin(2 * Mathf.PI * 1600f * t) * Env(t, 0.001f, 60f) * 0.45f);
            clips[(int)CPSfx.Horn] = Make("Horn", 0.55f, (t, n) => (Square(t, 392f) + Square(t, 494f)) * 0.22f * Env(t, 0.01f, 0.6f) * (t < 0.5f ? 1f : (0.55f - t) * 20f));
            clips[(int)CPSfx.Bump] = Make("Bump", 0.25f, (t, n) => Lp(n, 0.3f) * Env(t, 0.002f, 25f) * 0.7f + Mathf.Sin(2 * Mathf.PI * (220f + 300f * t) * t) * Env(t, 0.02f, 10f) * 0.25f);
            clips[(int)CPSfx.CarHit] = Make("CarHit", 0.7f, (t, n) => Lp(n, 0.35f) * Env(t, 0.001f, 7f) + Mathf.Sin(2 * Mathf.PI * (55f - 30f * t) * t) * Env(t, 0.001f, 5f) * 0.9f
                + (Mathf.Sin(2 * Mathf.PI * 740f * t) + Mathf.Sin(2 * Mathf.PI * 1130f * t)) * Env(t, 0.001f, 9f) * 0.15f);
            EngineClip = Loop("Engine loop", 1f, n => 0f);
            float[] engine = new float[EngineClip.samples];
            for (int i = 0; i < engine.Length; i++)
            {
                float t = i / (float)rate;
                // 48 Hz idle rumble with harmonics; whole cycles in 1 s, so the loop is seamless.
                engine[i] = (Mathf.Sin(2 * Mathf.PI * 48f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 96f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 144f * t) * 0.12f)
                    * (0.8f + 0.2f * Mathf.Sin(2 * Mathf.PI * 8f * t)) * 0.5f + (float)(random.NextDouble() * 2 - 1) * 0.04f;
            }
            EngineClip.SetData(engine, 0);

            voices = new AudioSource[8];
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(false, null);
            wind = Source(true, Loop("Wind loop", 3f, n => Lp(n, 0.035f) * 3.2f));
            city = Source(true, Loop("City loop", 5f, n => Lp(n, 0.012f) * 4f));
            wind.volume = 0; city.volume = cityVolume;
            wind.Play(); city.Play();
        }

        void OnDestroy()
        {
            if (clips != null) foreach (AudioClip clip in clips) if (clip != null) Destroy(clip);
            if (wind != null && wind.clip != null) Destroy(wind.clip);
            if (city != null && city.clip != null) Destroy(city.clip);
            if (instance == this) { if (EngineClip != null) Destroy(EngineClip); EngineClip = null; instance = null; }
        }

        /// <summary>Shared looping engine sound for CPVehicle (3D sources).</summary>
        public static AudioClip EngineClip { get; private set; }

        /// <summary>3D one-shot at a world position (horns, pedestrians).</summary>
        public static void PlayAt(CPSfx sound, Vector3 position, float volume = 1f)
        {
            if (instance == null || instance.clips == null || instance.clips[(int)sound] == null) return;
            AudioSource.PlayClipAtPoint(instance.clips[(int)sound], position, Mathf.Clamp01(volume * instance.effectsVolume));
        }

        public static void Play(CPSfx sound, float volume = 1f, float pitch = 1f)
        {
            if (instance == null || instance.clips == null) return;
            AudioClip clip = instance.clips[(int)sound];
            if (clip == null) return;
            AudioSource source = instance.voices[instance.nextVoice];
            instance.nextVoice = (instance.nextVoice + 1) % instance.voices.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(volume * instance.effectsVolume));
        }

        void Update()
        {
            // Wind grows with speed and with falling; it fades out in menus.
            float target = 0;
            if (game != null && game.CanMove && game.motor != null && game.motor.isActiveAndEnabled)
                target = Mathf.Clamp01((game.motor.Speed - 3f) / 16f) * windVolume;
            else if (game == null && externalRunning && !externalPaused)
                target = Mathf.Clamp01((externalSpeed - 3f) / 16f) * windVolume;
            float k = 1 - Mathf.Exp(-4f * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            wind.volume = Mathf.Lerp(wind.volume, target, k);
            wind.pitch = Mathf.Lerp(wind.pitch, 0.8f + target, k);
            city.volume = Mathf.Lerp(city.volume, (game != null ? game.Paused : externalPaused) ? cityVolume * 0.4f : cityVolume, k);
        }

        AudioSource Source(bool loop, AudioClip clip)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.clip = clip; s.spatialBlend = 0; s.ignoreListenerPause = true;
            return s;
        }

        // ---------- tiny synthesiser ----------
        float lpState, hpState, hpPrev;
        float Lp(float x, float a) { lpState += Mathf.Clamp01(a) * (x - lpState); return lpState; }
        float Hp(float x) { float y = 0.97f * (hpState + x - hpPrev); hpPrev = x; hpState = y; return y; }
        static float Square(float t, float freq) { return Mathf.Sin(2 * Mathf.PI * freq * t) > 0 ? 1f : -1f; }
        static float Env(float t, float attack, float decay) { return (t < attack ? t / attack : 1f) * Mathf.Exp(-(t - Mathf.Min(t, attack)) * decay); }
        static float Tone(float t, float freq, float local, float attack, float decay)
        {
            float wave = Mathf.Sin(2 * Mathf.PI * freq * t) + 0.25f * Mathf.Sin(4 * Mathf.PI * freq * t);
            return wave * Env(local, attack, decay);
        }
        static float Arp(float t, float[] notes, float step, bool soft = false)
        {
            float sum = 0;
            for (int i = 0; i < notes.Length; i++)
            {
                float local = t - i * step; if (local < 0) continue;
                sum += Tone(t, notes[i], local, 0.006f, soft ? 4f : 5.5f) * (i == notes.Length - 1 ? 1f : 0.7f);
            }
            return sum / Mathf.Sqrt(notes.Length);
        }

        AudioClip Make(string name, float seconds, System.Func<float, float, float> sample)
        {
            lpState = hpState = hpPrev = 0;
            int count = Mathf.Max(1, Mathf.RoundToInt(seconds * rate));
            float[] data = new float[count];
            float peak = 0.0001f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(random.NextDouble() * 2 - 1);
                data[i] = sample(t, noise);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float gain = peak > 1f ? 1f / peak : 1f;
            float fade = Mathf.Min(count, rate * 0.005f);
            for (int i = 0; i < count; i++)
            {
                data[i] *= gain;
                if (i > count - fade) data[i] *= (count - i) / fade; // no click at the end
            }
            AudioClip clip = AudioClip.Create("CP " + name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip Loop(string name, float seconds, System.Func<float, float> sample)
        {
            lpState = hpState = hpPrev = 0;
            int count = Mathf.RoundToInt(seconds * rate), overlap = rate / 2;
            float[] raw = new float[count + overlap];
            for (int i = 0; i < raw.Length; i++) raw[i] = sample((float)(random.NextDouble() * 2 - 1));
            // Crossfade the extra tail into the start so the loop has no seam.
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                data[i] = raw[i];
                if (i < overlap) { float a = i / (float)overlap; data[i] = raw[i] * a + raw[count + i] * (1 - a); }
                data[i] = Mathf.Clamp(data[i], -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("CP " + name, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
